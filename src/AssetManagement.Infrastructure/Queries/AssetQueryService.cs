using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Queries
{
    public class AssetQueryService : IAssetQueryService
    {
        private const int DefaultExportMaxRows = 50000;

        private const string SelectColumns = @"
SELECT
    a.[Id],
    a.[AssetTag],
    a.[AssetName],
    a.[CategoryId],
    a.[SerialNumber],
    a.[CurrentCustodianId],
    a.[CurrentStatus],
    a.[AcquisitionCost],
    a.[DepartmentId],
    a.[AssetTypeId],
    a.[AssetSubTypeId],
    a.[Brand],
    a.[Model],
    st.[Name] AS AssetSubTypeName,
    at.[Name] AS AssetTypeName,
    c.[Name] AS CategoryName,
    d.[Name] AS DepartmentName";

        private const string ExportSelectColumns = @"
SELECT
    a.[AssetTag],
    a.[AssetName],
    a.[CurrentStatus],
    c.[Name] AS CategoryName,
    d.[Name] AS DepartmentName,
    a.[CurrentCustodianId],
    a.[AcquisitionCost],
    a.[PurchaseDate],
    a.[SerialNumber]";

        private const string FromClause = @"
FROM [Asset] a
LEFT JOIN [AssetCategory] c ON c.[Id] = a.[CategoryId]
LEFT JOIN [AssetType] at ON at.[Id] = a.[AssetTypeId]
LEFT JOIN [Department] d ON d.[Id] = a.[DepartmentId]
LEFT JOIN [AssetSubType] st ON st.[Id] = a.[AssetSubTypeId]";

        private const string PagedFromClause = @"
FROM paged p
INNER JOIN [Asset] a ON a.[Id] = p.[Id]
LEFT JOIN [AssetCategory] c ON c.[Id] = a.[CategoryId]
LEFT JOIN [AssetType] at ON at.[Id] = a.[AssetTypeId]
LEFT JOIN [Department] d ON d.[Id] = a.[DepartmentId]
LEFT JOIN [AssetSubType] st ON st.[Id] = a.[AssetSubTypeId]";

        /// <summary>Latest assignment date for asset "a". Child rows are reached through the asset, which is already org-scoped.</summary>
        internal const string LastAssignedSql =
            "(SELECT MAX(aas.[AssignedDate]) FROM [AssetAssignment] aas WHERE aas.[AssetId] = a.[Id])";

        /// <summary>Latest activity for asset "a": max of CreatedAt, UpdatedAt and the newest custody event ActionDate.</summary>
        internal const string LastActivitySql =
            "(SELECT MAX(v.[At]) FROM (VALUES (a.[CreatedAt]), (a.[UpdatedAt]), "
            + "((SELECT MAX(ce.[ActionDate]) FROM [AssetCustodyEvent] ce WHERE ce.[AssetId] = a.[Id]))) v([At]))";

        private const string ActivitySelectColumns = @",
    a.[CreatedAt],
    " + LastAssignedSql + @" AS LastAssignedAt,
    " + LastActivitySql + @" AS LastActivityAt";

        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IDepartmentScopeService _departmentScope;

        public AssetQueryService(
            ISqlConnectionFactory connectionFactory,
            IOrganizationScopeService organizationScope,
            IDepartmentScopeService departmentScope)
        {
            _connectionFactory = connectionFactory;
            _organizationScope = organizationScope;
            _departmentScope = departmentScope;
        }

        public AssetListPageVm GetListPage(AssetFilterVm filter, string sort, string direction, int page, int pageSize)
        {
            var scope = ResolveScope(filter);
            var safePageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 100);
            var totalCount = CountInternal(scope, filter);
            var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalCount / safePageSize));
            var safePage = Math.Min(Math.Max(page, 1), totalPages);
            var skip = (safePage - 1) * safePageSize;

            var items = new List<AssetListVm>();
            var whereClause = BuildWhereClause(filter);
            var orderBy = BuildOrderBy(sort, direction);
            // Perf (Assets Index timeout, 2026-10-06): page on narrow keys first (sort carries only
            // Id + sort column), then fetch the wide columns for the page rows. LOOP JOIN keeps the
            // lookup joins as PK seeks. Memory grant for department/category sorts drops from
            // ~15 MB (hash joins + wide sort) to ~1.5 MB, so it no longer queues on
            // RESOURCE_SEMAPHORE when SQL Express is memory-starved.
            var sql = "WITH paged AS (SELECT a.[Id]" + FromClause + whereClause
                + " ORDER BY " + orderBy + " OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY)"
                + SelectColumns
                + (filter != null && filter.IncludeActivityDates ? ActivitySelectColumns : string.Empty)
                + PagedFromClause
                + " ORDER BY " + orderBy + " OPTION (LOOP JOIN)";

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = sql;
                    scope.AddScopeParameters(command);
                    AddFilterParameters(command, filter);
                    SqlQueryHelper.AddParameter(command, "@Skip", skip);
                    SqlQueryHelper.AddParameter(command, "@Take", safePageSize);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var item = MapAssetListItem(reader);
                            if (filter != null && filter.IncludeActivityDates)
                            {
                                item.CreatedAt = SqlQueryHelper.GetDateTimeNullable(reader, "CreatedAt");
                                item.LastAssignedAt = SqlQueryHelper.GetDateTimeNullable(reader, "LastAssignedAt");
                                item.LastActivityAt = SqlQueryHelper.GetDateTimeNullable(reader, "LastActivityAt");
                            }

                            items.Add(item);
                        }
                    }
                }
            }

            return new AssetListPageVm
            {
                Items = items,
                TotalCount = totalCount,
                Search = filter == null ? null : filter.Search,
                Sort = sort,
                Direction = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc",
                Page = safePage,
                PageSize = safePageSize
            };
        }

        public AssetGroupListPageVm GetGroupedListPage(AssetFilterVm filter, string sort, string direction, int page, int pageSize)
        {
            var groupBy = AssetListGroupBy.Normalize(filter == null ? null : filter.GroupBy);
            if (AssetListGroupBy.IsProduct(groupBy))
            {
                return GetProductGroupedListPage(filter, sort, direction, page, pageSize);
            }

            return GetSimpleDimensionGroupedListPage(filter, sort, direction, page, pageSize, groupBy);
        }

        private AssetGroupListPageVm GetProductGroupedListPage(AssetFilterVm filter, string sort, string direction, int page, int pageSize)
        {
            var scope = ResolveScope(filter);
            var safePageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 100);
            var whereClause = BuildWhereClause(filter);
            var orderBy = BuildGroupedOrderBy(sort, direction);

            // Perf (Assets Index timeout, 2026-10-06): aggregate the narrow Asset rows first
            // (served in key order by IX_Asset_Org_Active_ProductGroup -> stream aggregate, no hash),
            // then join display names only onto the grouped rows. The previous shape joined four
            // lookup tables before GROUP BY and carried MAX(nvarchar) names through hash/sort,
            // asking for a memory grant larger than SQL Express's small query pool, which queued
            // the request on RESOURCE_SEMAPHORE for ~25s (+ execution) and tripped the 30s timeout.
            // The WHERE clause only references alias "a", so the count needs no joins at all.
            // OPTION (LOOP JOIN, ORDER GROUP) keeps the grant ~1-2 MB for every sort (department sort was ~6.5 MB).
            var countSql = @"
SELECT COUNT(*) FROM (
    SELECT 1 AS grp
    FROM [Asset] a" + whereClause + @"
    GROUP BY a.[AssetName], a.[AssetSubTypeId], a.[DepartmentId], a.[CurrentStatus], a.[AssetTypeId]
) grouped";

            var totalCount = 0;
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var countCommand = connection.CreateCommand())
                {
                    countCommand.CommandText = countSql;
                    scope.AddScopeParameters(countCommand);
                    AddFilterParameters(countCommand, filter);
                    totalCount = Convert.ToInt32(countCommand.ExecuteScalar());
                }

                var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalCount / safePageSize));
                var safePage = Math.Min(Math.Max(page, 1), totalPages);
                var skip = (safePage - 1) * safePageSize;
                var sql = @"
WITH grouped AS (
    SELECT
        MIN(a.[Id]) AS RepresentativeId,
        a.[AssetName],
        a.[AssetSubTypeId],
        a.[DepartmentId],
        a.[CurrentStatus],
        a.[AssetTypeId],
        COUNT(*) AS UnitCount,
        SUM(a.[AcquisitionCost]) AS TotalAcquisitionCost,
        MAX(a.[CategoryId]) AS GroupCategoryId
    FROM [Asset] a" + whereClause + @"
    GROUP BY a.[AssetName], a.[AssetSubTypeId], a.[DepartmentId], a.[CurrentStatus], a.[AssetTypeId]
)
SELECT
    g.[RepresentativeId],
    g.[AssetName],
    g.[AssetSubTypeId],
    g.[DepartmentId],
    g.[CurrentStatus],
    g.[AssetTypeId],
    g.[UnitCount],
    g.[TotalAcquisitionCost],
    c.[Name] AS CategoryName,
    d.[Name] AS DepartmentName,
    st.[Name] AS AssetSubTypeName
FROM grouped g
LEFT JOIN [AssetCategory] c ON c.[Id] = g.[GroupCategoryId]
LEFT JOIN [Department] d ON d.[Id] = g.[DepartmentId]
LEFT JOIN [AssetSubType] st ON st.[Id] = g.[AssetSubTypeId]
ORDER BY " + orderBy + @"
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
OPTION (LOOP JOIN, ORDER GROUP)";

                var items = new List<AssetGroupListVm>();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = sql;
                    scope.AddScopeParameters(command);
                    AddFilterParameters(command, filter);
                    SqlQueryHelper.AddParameter(command, "@Skip", skip);
                    SqlQueryHelper.AddParameter(command, "@Take", safePageSize);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var subTypeId = reader["AssetSubTypeId"] == DBNull.Value
                                ? (int?)null
                                : Convert.ToInt32(reader["AssetSubTypeId"]);
                            var departmentId = reader["DepartmentId"] == DBNull.Value
                                ? (int?)null
                                : Convert.ToInt32(reader["DepartmentId"]);
                            var status = (AssetStatus)Convert.ToInt32(reader["CurrentStatus"]);
                            var assetName = SqlQueryHelper.GetString(reader, "AssetName");
                            items.Add(new AssetGroupListVm
                            {
                                GroupKey = BuildGroupKey(assetName, subTypeId, departmentId, status),
                                AssetName = assetName,
                                AssetSubTypeId = subTypeId,
                                DepartmentId = departmentId,
                                CurrentStatus = status,
                                Count = Convert.ToInt32(reader["UnitCount"]),
                                // SUM ignores unpriced (NULL) members; all-unpriced groups read as 0.
                                TotalAcquisitionCost = SqlQueryHelper.GetDecimal(reader, "TotalAcquisitionCost"),
                                CategoryName = SqlQueryHelper.GetString(reader, "CategoryName"),
                                DepartmentName = SqlQueryHelper.GetString(reader, "DepartmentName"),
                                AssetSubTypeName = AssetSubTypeNormalizer.NormalizeName(SqlQueryHelper.GetString(reader, "AssetSubTypeName"))
                            });
                        }
                    }
                }

                return new AssetGroupListPageVm
                {
                    Items = items,
                    TotalCount = totalCount,
                    Search = filter == null ? null : filter.Search,
                    Sort = sort,
                    Direction = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc",
                    Page = safePage,
                    PageSize = safePageSize,
                    GroupBy = AssetListGroupBy.Product
                };
            }
        }

        private AssetGroupListPageVm GetSimpleDimensionGroupedListPage(
            AssetFilterVm filter,
            string sort,
            string direction,
            int page,
            int pageSize,
            string groupBy)
        {
            var dimension = ResolveListGroupDimension(groupBy);
            // Linked items (migration 114): "By sub-type" combines linked sub-types into one row by default
            // (filter.CombineLinked == false shows them separately). Only when the link tables exist.
            if (string.Equals(groupBy, AssetListGroupBy.SubType, StringComparison.OrdinalIgnoreCase)
                && AssetSubTypeLinkRules.ShouldCombine(filter == null ? null : filter.CombineLinked)
                && LinkTablesExist())
            {
                dimension = ResolveLinkedSubTypeDimension();
            }

            var scope = ResolveScope(filter);
            var safePageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 100);
            var whereClause = BuildWhereClause(filter);
            var orderBy = BuildSimpleDimensionGroupedOrderBy(sort, direction, dimension);
            var dimensionFrom = FromClause + (dimension.ExtraJoinSql ?? string.Empty);
            var countSql = @"
SELECT COUNT(*) FROM (
    SELECT 1 AS grp
    " + dimensionFrom + whereClause + @"
    GROUP BY " + dimension.GroupBySql + @"
) grouped";

            var totalCount = 0;
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var countCommand = connection.CreateCommand())
                {
                    countCommand.CommandText = countSql;
                    scope.AddScopeParameters(countCommand);
                    AddFilterParameters(countCommand, filter);
                    totalCount = Convert.ToInt32(countCommand.ExecuteScalar());
                }

                var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalCount / safePageSize));
                var safePage = Math.Min(Math.Max(page, 1), totalPages);
                var skip = (safePage - 1) * safePageSize;
                var sql = @"
SELECT
    " + dimension.GroupBySql + @" AS GroupDimensionValue,
    COUNT(*) AS UnitCount,
    SUM(a.[AcquisitionCost]) AS TotalAcquisitionCost,
    " + dimension.LabelSelectSql + @"
" + dimensionFrom + whereClause + @"
GROUP BY " + dimension.GroupBySql + @"
ORDER BY " + orderBy + @"
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY";

                var items = new List<AssetGroupListVm>();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = sql;
                    scope.AddScopeParameters(command);
                    AddFilterParameters(command, filter);
                    SqlQueryHelper.AddParameter(command, "@Skip", skip);
                    SqlQueryHelper.AddParameter(command, "@Take", safePageSize);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            items.Add(MapSimpleDimensionGroupItem(reader, dimension, groupBy));
                        }
                    }
                }

                return new AssetGroupListPageVm
                {
                    Items = items,
                    TotalCount = totalCount,
                    Search = filter == null ? null : filter.Search,
                    Sort = sort,
                    Direction = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc",
                    Page = safePage,
                    PageSize = safePageSize,
                    GroupBy = groupBy
                };
            }
        }

        public AssetGroupMembersPageVm GetGroupMembers(
            AssetFilterVm filter,
            string assetName,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus? groupStatus,
            int? groupCategoryId,
            int? groupAssetTypeId,
            int skip,
            int take)
        {
            var groupBy = AssetListGroupBy.Normalize(filter == null ? null : filter.GroupBy);
            if (!AssetListGroupBy.IsProduct(groupBy))
            {
                return GetSimpleDimensionGroupMembers(
                    filter,
                    groupBy,
                    groupCategoryId,
                    groupAssetTypeId,
                    assetSubTypeId,
                    groupDepartmentId,
                    groupStatus,
                    skip,
                    take);
            }

            var scope = ResolveScope(filter);
            var safeTake = take <= 0 ? 10 : Math.Min(take, 100);
            var safeSkip = Math.Max(skip, 0);
            var groupMemberClause = BuildGroupMemberWhereClause();

            var whereClause = BuildWhereClause(filter) + groupMemberClause;
            var countSql = "SELECT COUNT(*)" + FromClause + whereClause;

            var totalCount = 0;
            var members = new List<AssetListVm>();
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var countCommand = connection.CreateCommand())
                {
                    countCommand.CommandText = countSql;
                    scope.AddScopeParameters(countCommand);
                    AddFilterParameters(countCommand, filter);
                    AddGroupMemberParameters(countCommand, assetName, assetSubTypeId, groupDepartmentId, groupStatus);
                    totalCount = Convert.ToInt32(countCommand.ExecuteScalar());
                }

                if (totalCount > 0 && safeSkip < totalCount)
                {
                    var sql = SelectColumns + FromClause + whereClause
                        + " ORDER BY a.[AssetTag] ASC OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY";

                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = sql;
                        scope.AddScopeParameters(command);
                        AddFilterParameters(command, filter);
                        AddGroupMemberParameters(command, assetName, assetSubTypeId, groupDepartmentId, groupStatus);
                        SqlQueryHelper.AddParameter(command, "@Skip", safeSkip);
                        SqlQueryHelper.AddParameter(command, "@Take", safeTake);

                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                members.Add(MapAssetListItem(reader));
                            }
                        }
                    }
                }
            }

            return new AssetGroupMembersPageVm
            {
                Items = members,
                TotalCount = totalCount,
                Skip = safeSkip,
                Take = safeTake
            };
        }

        private AssetGroupMembersPageVm GetSimpleDimensionGroupMembers(
            AssetFilterVm filter,
            string groupBy,
            int? groupCategoryId,
            int? groupAssetTypeId,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus? groupStatus,
            int skip,
            int take)
        {
            var scope = ResolveScope(filter);
            var safeTake = take <= 0 ? 10 : Math.Min(take, 100);
            var safeSkip = Math.Max(skip, 0);
            var groupMemberClause = BuildSimpleDimensionMemberWhereClause(groupBy);
            if (string.Equals(AssetListGroupBy.Normalize(groupBy), AssetListGroupBy.SubType, StringComparison.OrdinalIgnoreCase)
                && assetSubTypeId.HasValue && assetSubTypeId.Value < 0)
            {
                // Linked item row ("linked|{groupId}" key, passed as -groupId): units of every member sub-type.
                groupMemberClause = LinkTablesExist() ? LinkedGroupMemberClause : " AND 1 = 0";
            }

            var whereClause = BuildWhereClause(filter) + groupMemberClause;
            var countSql = "SELECT COUNT(*)" + FromClause + whereClause;

            var totalCount = 0;
            var members = new List<AssetListVm>();
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var countCommand = connection.CreateCommand())
                {
                    countCommand.CommandText = countSql;
                    scope.AddScopeParameters(countCommand);
                    AddFilterParameters(countCommand, filter);
                    AddSimpleDimensionMemberParameters(
                        countCommand,
                        groupBy,
                        groupCategoryId,
                        groupAssetTypeId,
                        assetSubTypeId,
                        groupDepartmentId,
                        groupStatus);
                    totalCount = Convert.ToInt32(countCommand.ExecuteScalar());
                }

                if (totalCount > 0 && safeSkip < totalCount)
                {
                    var sql = SelectColumns + FromClause + whereClause
                        + " ORDER BY a.[AssetTag] ASC OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY";

                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = sql;
                        scope.AddScopeParameters(command);
                        AddFilterParameters(command, filter);
                        AddSimpleDimensionMemberParameters(
                            command,
                            groupBy,
                            groupCategoryId,
                            groupAssetTypeId,
                            assetSubTypeId,
                            groupDepartmentId,
                            groupStatus);
                        SqlQueryHelper.AddParameter(command, "@Skip", safeSkip);
                        SqlQueryHelper.AddParameter(command, "@Take", safeTake);

                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                members.Add(MapAssetListItem(reader));
                            }
                        }
                    }
                }
            }

            return new AssetGroupMembersPageVm
            {
                Items = members,
                TotalCount = totalCount,
                Skip = safeSkip,
                Take = safeTake
            };
        }

        private static string BuildGroupMemberWhereClause()
        {
            return @" AND a.[AssetName] = @GroupAssetName
 AND ((@GroupAssetSubTypeId IS NULL AND a.[AssetSubTypeId] IS NULL) OR a.[AssetSubTypeId] = @GroupAssetSubTypeId)
 AND ((@GroupDepartmentId IS NULL AND a.[DepartmentId] IS NULL) OR a.[DepartmentId] = @GroupDepartmentId)
 AND (@GroupCurrentStatus IS NULL OR a.[CurrentStatus] = @GroupCurrentStatus)";
        }

        private static void AddGroupMemberParameters(
            IDbCommand command,
            string assetName,
            int? assetSubTypeId,
            int? departmentId,
            AssetStatus? status)
        {
            SqlQueryHelper.AddParameter(command, "@GroupAssetName", assetName);
            SqlQueryHelper.AddParameter(command, "@GroupAssetSubTypeId",
                assetSubTypeId.HasValue ? (object)assetSubTypeId.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@GroupDepartmentId",
                departmentId.HasValue ? (object)departmentId.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@GroupCurrentStatus",
                status.HasValue ? (object)(int)status.Value : DBNull.Value);
        }

        private static string BuildGroupKey(string assetName, int? assetSubTypeId, int? departmentId, AssetStatus status)
        {
            return (assetName ?? string.Empty) + "|"
                + (assetSubTypeId.HasValue ? assetSubTypeId.Value.ToString() : "0") + "|"
                + (departmentId.HasValue ? departmentId.Value.ToString() : "0") + "|"
                + ((int)status).ToString();
        }

        private static string BuildSimpleDimensionGroupKey(string prefix, string valueToken)
        {
            return prefix + "|" + (valueToken ?? "0");
        }

        private static string BuildSimpleDimensionMemberWhereClause(string groupBy)
        {
            switch (AssetListGroupBy.Normalize(groupBy))
            {
                case AssetListGroupBy.Category:
                    return " AND a.[CategoryId] = @GroupCategoryId";
                case AssetListGroupBy.Type:
                    return " AND a.[AssetTypeId] = @GroupAssetTypeId";
                case AssetListGroupBy.SubType:
                    return @" AND ((@GroupAssetSubTypeId IS NULL AND a.[AssetSubTypeId] IS NULL) OR a.[AssetSubTypeId] = @GroupAssetSubTypeId)";
                case AssetListGroupBy.Status:
                    return " AND a.[CurrentStatus] = @GroupCurrentStatus";
                default:
                    return @" AND ((@GroupDepartmentId IS NULL AND a.[DepartmentId] IS NULL) OR a.[DepartmentId] = @GroupDepartmentId)";
            }
        }

        private static void AddSimpleDimensionMemberParameters(
            IDbCommand command,
            string groupBy,
            int? groupCategoryId,
            int? groupAssetTypeId,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus? groupStatus)
        {
            switch (AssetListGroupBy.Normalize(groupBy))
            {
                case AssetListGroupBy.Category:
                    if (!groupCategoryId.HasValue)
                    {
                        throw new InvalidOperationException("Category group members require groupCategoryId.");
                    }

                    SqlQueryHelper.AddParameter(command, "@GroupCategoryId", groupCategoryId.Value);
                    return;
                case AssetListGroupBy.Type:
                    if (!groupAssetTypeId.HasValue)
                    {
                        throw new InvalidOperationException("Type group members require groupAssetTypeId.");
                    }

                    SqlQueryHelper.AddParameter(command, "@GroupAssetTypeId", groupAssetTypeId.Value);
                    return;
                case AssetListGroupBy.SubType:
                    SqlQueryHelper.AddParameter(command, "@GroupAssetSubTypeId",
                        assetSubTypeId.HasValue ? (object)assetSubTypeId.Value : DBNull.Value);
                    return;
                case AssetListGroupBy.Status:
                    if (!groupStatus.HasValue)
                    {
                        throw new InvalidOperationException("Status group members require groupStatus.");
                    }

                    SqlQueryHelper.AddParameter(command, "@GroupCurrentStatus", (int)groupStatus.Value);
                    return;
                default:
                    SqlQueryHelper.AddParameter(command, "@GroupDepartmentId",
                        groupDepartmentId.HasValue ? (object)groupDepartmentId.Value : DBNull.Value);
                    return;
            }
        }

        private static ListGroupDimensionDefinition ResolveListGroupDimension(string groupBy)
        {
            switch (AssetListGroupBy.Normalize(groupBy))
            {
                case AssetListGroupBy.Category:
                    return new ListGroupDimensionDefinition
                    {
                        GroupBySql = "a.[CategoryId]",
                        LabelSelectSql = "MAX(c.[Name]) AS GroupLabel",
                        OrderLabelSql = "MAX(c.[Name])",
                        KeyPrefix = "cat"
                    };
                case AssetListGroupBy.Type:
                    return new ListGroupDimensionDefinition
                    {
                        GroupBySql = "a.[AssetTypeId]",
                        LabelSelectSql = "MAX(at.[Name]) AS GroupLabel",
                        OrderLabelSql = "MAX(at.[Name])",
                        KeyPrefix = "type"
                    };
                case AssetListGroupBy.SubType:
                    return new ListGroupDimensionDefinition
                    {
                        GroupBySql = "a.[AssetSubTypeId]",
                        LabelSelectSql = "MAX(st.[Name]) AS GroupLabel",
                        OrderLabelSql = "MAX(st.[Name])",
                        KeyPrefix = "subtype"
                    };
                case AssetListGroupBy.Status:
                    return new ListGroupDimensionDefinition
                    {
                        GroupBySql = "a.[CurrentStatus]",
                        LabelSelectSql = "a.[CurrentStatus] AS GroupStatus",
                        OrderLabelSql = "a.[CurrentStatus]",
                        KeyPrefix = "status",
                        IsStatus = true
                    };
                default:
                    return new ListGroupDimensionDefinition
                    {
                        GroupBySql = "a.[DepartmentId]",
                        LabelSelectSql = "MAX(d.[Name]) AS GroupLabel",
                        OrderLabelSql = "MAX(d.[Name])",
                        KeyPrefix = "dept",
                        AllowsNullLabel = true,
                        NullLabel = "Company custody"
                    };
            }
        }

        private static AssetGroupListVm MapSimpleDimensionGroupItem(
            IDataReader reader,
            ListGroupDimensionDefinition dimension,
            string groupBy)
        {
            var item = new AssetGroupListVm
            {
                Count = Convert.ToInt32(reader["UnitCount"]),
                TotalAcquisitionCost = SqlQueryHelper.GetDecimal(reader, "TotalAcquisitionCost")
            };

            if (dimension.IsStatus)
            {
                var status = (AssetStatus)Convert.ToInt32(reader["GroupDimensionValue"]);
                item.CurrentStatus = status;
                item.GroupLabel = status.ToString();
                item.GroupKey = BuildSimpleDimensionGroupKey(dimension.KeyPrefix, ((int)status).ToString());
                return item;
            }

            int? nullableId = reader["GroupDimensionValue"] == DBNull.Value
                ? (int?)null
                : Convert.ToInt32(reader["GroupDimensionValue"]);
            var label = SqlQueryHelper.GetString(reader, "GroupLabel");
            if (dimension.IsLinkedSubType && nullableId.HasValue && nullableId.Value < 0)
            {
                // Linked item (migration 114): every member sub-type in one row, named after the report name.
                var linkedLabel = AssetSubTypeLinkRules.NormalizeReportName(label) ?? "Linked item";
                item.GroupLabel = linkedLabel;
                item.AssetName = linkedLabel;
                item.AssetSubTypeName = linkedLabel;
                item.IsLinkedItem = true;
                item.LinkGroupId = -nullableId.Value;
                item.GroupKey = BuildSimpleDimensionGroupKey(AssetListGroupKey.LinkedPrefix, (-nullableId.Value).ToString());
                return item;
            }

            if (dimension.AllowsNullLabel && !nullableId.HasValue)
            {
                label = dimension.NullLabel;
            }
            else if (string.Equals(groupBy, AssetListGroupBy.SubType, StringComparison.OrdinalIgnoreCase)
                && !nullableId.HasValue)
            {
                label = "No sub-type";
            }
            else if (string.Equals(groupBy, AssetListGroupBy.Category, StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(label))
            {
                label = "Uncategorized";
            }
            else if (string.IsNullOrWhiteSpace(label))
            {
                label = "Unspecified";
            }
            else if (string.Equals(groupBy, AssetListGroupBy.SubType, StringComparison.OrdinalIgnoreCase))
            {
                label = AssetSubTypeNormalizer.NormalizeName(label);
            }

            item.GroupLabel = label;
            item.AssetName = label;
            item.GroupKey = BuildSimpleDimensionGroupKey(dimension.KeyPrefix, nullableId.HasValue ? nullableId.Value.ToString() : "0");

            if (string.Equals(groupBy, AssetListGroupBy.Category, StringComparison.OrdinalIgnoreCase))
            {
                item.CategoryId = nullableId;
                item.CategoryName = label;
            }
            else if (string.Equals(groupBy, AssetListGroupBy.Type, StringComparison.OrdinalIgnoreCase))
            {
                item.AssetTypeId = nullableId;
            }
            else if (string.Equals(groupBy, AssetListGroupBy.SubType, StringComparison.OrdinalIgnoreCase))
            {
                item.AssetSubTypeId = nullableId;
                item.AssetSubTypeName = label;
            }
            else if (string.Equals(groupBy, AssetListGroupBy.Department, StringComparison.OrdinalIgnoreCase))
            {
                item.DepartmentId = nullableId;
                item.DepartmentName = label;
            }

            return item;
        }

        private sealed class ListGroupDimensionDefinition
        {
            public string GroupBySql { get; set; }

            public string LabelSelectSql { get; set; }

            public string OrderLabelSql { get; set; }

            public string KeyPrefix { get; set; }

            public bool IsStatus { get; set; }

            public bool AllowsNullLabel { get; set; }

            public string NullLabel { get; set; }

            /// <summary>Extra joins after FromClause (linked items: AssetSubTypeLinkMember / AssetSubTypeLinkGroup).</summary>
            public string ExtraJoinSql { get; set; }

            public bool IsLinkedSubType { get; set; }
        }

        /// <summary>
        /// "By sub-type" with linked items combined: a linked sub-type's units group under -GroupId (never a real
        /// sub-type id, which is positive); unlinked sub-types group under their own id as before.
        /// </summary>
        private static ListGroupDimensionDefinition ResolveLinkedSubTypeDimension()
        {
            return new ListGroupDimensionDefinition
            {
                GroupBySql = LinkedSubTypeGroupBySql,
                LabelSelectSql = "MAX(CASE WHEN lg.[Id] IS NOT NULL THEN lg.[ReportName] ELSE st.[Name] END) AS GroupLabel",
                OrderLabelSql = "MAX(CASE WHEN lg.[Id] IS NOT NULL THEN lg.[ReportName] ELSE st.[Name] END)",
                KeyPrefix = "subtype",
                ExtraJoinSql = AssetSubTypeLinkAvailability.LinkJoinSql,
                IsLinkedSubType = true
            };
        }

        internal const string LinkedSubTypeGroupBySql = "CASE WHEN lg.[Id] IS NOT NULL THEN -lg.[Id] ELSE a.[AssetSubTypeId] END";

        /// <summary>Members of a linked-item row: @GroupAssetSubTypeId carries -GroupId. Same company as the asset.</summary>
        internal const string LinkedGroupMemberClause = @" AND a.[AssetSubTypeId] IN (
    SELECT lm2.[AssetSubTypeId] FROM [AssetSubTypeLinkMember] lm2
    INNER JOIN [AssetSubTypeLinkGroup] lg2 ON lg2.[Id] = lm2.[GroupId] AND lg2.[IsActive] = 1 AND lg2.[OrganizationId] = lm2.[OrganizationId]
    WHERE lm2.[GroupId] = -@GroupAssetSubTypeId AND lm2.[OrganizationId] = a.[OrganizationId])";

        private bool LinkTablesExist()
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                return AssetSubTypeLinkAvailability.TablesExist(connection);
            }
        }

        /// <summary>
        /// Linked-items report (migration 114): assets per sub-type and section, tenant/department scoped like the
        /// asset register. SectionId (migration 116) is NULL for company custody or a unit with no section.
        /// </summary>
        public IList<SubTypeSectionCountVm> GetSubTypeSectionCounts(AssetFilterVm filter)
        {
            var scope = ResolveScope(filter);
            var sql = SubTypeSectionCountsSelectSql + BuildWhereClause(filter) + @"
GROUP BY a.[AssetSubTypeId], d.[SectionId]";
            var result = new List<SubTypeSectionCountVm>();
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = sql;
                    scope.AddScopeParameters(command);
                    AddFilterParameters(command, filter);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            result.Add(new SubTypeSectionCountVm
                            {
                                AssetSubTypeId = reader["AssetSubTypeId"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["AssetSubTypeId"]),
                                SectionId = reader["DeptSectionId"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["DeptSectionId"]),
                                Count = SqlQueryHelper.GetInt32(reader, "UnitCount"),
                                TotalCost = SqlQueryHelper.GetDecimal(reader, "TotalCost")
                            });
                        }
                    }
                }
            }

            return result;
        }

        internal const string SubTypeSectionCountsSelectSql = @"SELECT a.[AssetSubTypeId], d.[SectionId] AS DeptSectionId, COUNT(*) AS UnitCount, ISNULL(SUM(a.[AcquisitionCost]), 0) AS TotalCost
FROM [Asset] a
LEFT JOIN [Department] d ON d.[Id] = a.[DepartmentId]";

        // Columns refer to the outer "g" (grouped CTE) / joined names in GetProductGroupedListPage.
        // RepresentativeId is a unique tie-breaker so OFFSET paging is deterministic.
        private static string BuildGroupedOrderBy(string sort, string direction)
        {
            var desc = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);
            var dir = desc ? " DESC" : " ASC";
            switch ((sort ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "name":
                    return "g.[AssetName]" + dir + ", g.[RepresentativeId]" + dir;
                case "department":
                    return "d.[Name]" + dir + ", g.[RepresentativeId]" + dir;
                case "status":
                    return "g.[CurrentStatus]" + dir + ", g.[RepresentativeId]" + dir;
                case "acquisition":
                    return "g.[TotalAcquisitionCost]" + dir + ", g.[RepresentativeId]" + dir;
                default:
                    return "g.[UnitCount]" + dir + ", g.[AssetName]" + dir + ", g.[RepresentativeId]" + dir;
            }
        }

        private static string BuildSimpleDimensionGroupedOrderBy(string sort, string direction, ListGroupDimensionDefinition dimension)
        {
            var desc = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);
            switch ((sort ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "department":
                case "category":
                case "name":
                    return desc ? dimension.OrderLabelSql + " DESC" : dimension.OrderLabelSql + " ASC";
                case "status":
                    return desc ? "a.[CurrentStatus] DESC" : "a.[CurrentStatus] ASC";
                case "acquisition":
                    return desc ? "SUM(a.[AcquisitionCost]) DESC" : "SUM(a.[AcquisitionCost]) ASC";
                default:
                    return desc
                        ? "COUNT(*) DESC, " + dimension.OrderLabelSql + " DESC"
                        : "COUNT(*) ASC, " + dimension.OrderLabelSql + " ASC";
            }
        }

        /// <summary>
        /// Priced/unpriced counts and the priced total for the filtered, tenant/department-scoped active
        /// assets. One scalar aggregate (stream aggregate, no sort/hash memory grant). Unpriced (NULL)
        /// costs are counted, never summed as 0 or as a sub-type price.
        /// </summary>
        public AssetPriceSummaryVm GetPriceSummary(AssetFilterVm filter)
        {
            var scope = ResolveScope(filter);
            var sql = @"SELECT COUNT(*) AS TotalCount,
    COUNT(a.[AcquisitionCost]) AS PricedCount,
    ISNULL(SUM(a.[AcquisitionCost]), 0) AS PricedTotal
FROM [Asset] a" + BuildWhereClause(filter) + " OPTION (LOOP JOIN)";

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = sql;
                    scope.AddScopeParameters(command);
                    AddFilterParameters(command, filter);
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            return new AssetPriceSummaryVm();
                        }

                        var total = SqlQueryHelper.GetInt32(reader, "TotalCount");
                        var priced = SqlQueryHelper.GetInt32(reader, "PricedCount");
                        return new AssetPriceSummaryVm
                        {
                            TotalCount = total,
                            PricedCount = priced,
                            UnpricedCount = Math.Max(0, total - priced),
                            PricedTotal = SqlQueryHelper.GetDecimal(reader, "PricedTotal")
                        };
                    }
                }
            }
        }

        public int Count(AssetFilterVm filter)
        {
            var scope = TenantQueryScope.Resolve(_organizationScope, _departmentScope);
            return CountInternal(scope, filter);
        }

        public AssetExportResultVm StreamExport(AssetFilterVm filter, string sort, string direction, Action<AssetExportRowVm> writeRow, int? maxRows = null)
        {
            if (writeRow == null)
            {
                throw new ArgumentNullException("writeRow");
            }

            var scope = TenantQueryScope.Resolve(_organizationScope, _departmentScope);
            var exportMax = maxRows ?? ResolveExportMaxRows();
            var whereClause = BuildWhereClause(filter);
            // Perf (Reports Asset Register preview timeout, 2026-10-08): no ORDER BY in SQL. Sorting the
            // whole wide result (plus hash joins for the lookups) asked for a ~18 MB memory grant and
            // queued on RESOURCE_SEMAPHORE. Rows stream with LOOP JOIN lookups (no grant) and are ordered
            // here with the same keys and SQL_Latin1_General_CP1_CI_AS-equivalent string rules.
            // 2026-10-08 (2): the WHERE clause only uses a.* columns, so the category/department LEFT JOINs
            // are dropped (they cost ~2 lookups per row); names come from one small IN lookup each, which
            // is what the LEFT JOIN returned (NULL when missing). IX_Asset_Org_Active_Dept_Export (092)
            // covers this select, so only the org's index pages are read instead of the whole table.
            var sql = @"
SELECT
    a.[AssetTag],
    a.[AssetName],
    a.[CurrentStatus],
    a.[CategoryId] AS ExportCategoryId,
    a.[DepartmentId] AS ExportDepartmentId,
    a.[CurrentCustodianId],
    a.[AcquisitionCost],
    a.[PurchaseDate],
    a.[SerialNumber],
    a.[Id] AS ExportRowId,
    a.[CreatedAt] AS ExportCreatedAt
FROM [Asset] a" + whereClause + " OPTION (MAXDOP 1)";

            var rows = new List<ExportSortRow>();
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = sql;
                    scope.AddScopeParameters(command);
                    AddFilterParameters(command, filter);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            rows.Add(new ExportSortRow
                            {
                                Row = new AssetExportRowVm
                                {
                                    Id = Convert.ToInt32(reader["ExportRowId"]),
                                    AssetTag = SqlQueryHelper.GetString(reader, "AssetTag"),
                                    AssetName = SqlQueryHelper.GetString(reader, "AssetName"),
                                    CurrentStatus = (AssetStatus)SqlQueryHelper.GetInt32(reader, "CurrentStatus"),
                                    CurrentCustodianId = SqlQueryHelper.GetString(reader, "CurrentCustodianId"),
                                    AcquisitionCost = SqlQueryHelper.GetDecimalNullable(reader, "AcquisitionCost"),
                                    PurchaseDate = SqlQueryHelper.GetDateTimeNullable(reader, "PurchaseDate"),
                                    SerialNumber = SqlQueryHelper.GetString(reader, "SerialNumber")
                                },
                                Id = Convert.ToInt32(reader["ExportRowId"]),
                                CreatedAt = SqlQueryHelper.GetDateTimeNullable(reader, "ExportCreatedAt"),
                                CategoryId = reader["ExportCategoryId"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["ExportCategoryId"]),
                                DepartmentId = reader["ExportDepartmentId"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["ExportDepartmentId"])
                            });
                        }
                    }
                }

                var categoryNames = LoadNamesById(connection, "AssetCategory", rows.Where(x => x.CategoryId.HasValue).Select(x => x.CategoryId.Value));
                var departmentNames = LoadNamesById(connection, "Department", rows.Where(x => x.DepartmentId.HasValue).Select(x => x.DepartmentId.Value));
                foreach (var row in rows)
                {
                    string name;
                    row.Row.CategoryName = row.CategoryId.HasValue && categoryNames.TryGetValue(row.CategoryId.Value, out name) ? name : null;
                    row.Row.DepartmentName = row.DepartmentId.HasValue && departmentNames.TryGetValue(row.DepartmentId.Value, out name) ? name : null;
                    row.Row.DepartmentId = row.DepartmentId;
                }
            }

            rows.Sort(ExportSortRow.CreateComparison(sort, direction));
            var rowCount = 0;
            var truncated = false;
            foreach (var row in rows)
            {
                if (rowCount >= exportMax)
                {
                    truncated = true;
                    break;
                }

                writeRow(row.Row);
                rowCount++;
            }

            return new AssetExportResultVm
            {
                RowCount = rowCount,
                Truncated = truncated,
                WarningMessage = truncated
                    ? "Export limited to " + exportMax + " rows. Refine filters to export additional records."
                    : null
            };
        }

        /// <summary>
        /// In-memory twin of <see cref="BuildOrderBy"/> for exports. Strings compare like the
        /// SQL_Latin1_General_CP1_CI_AS columns (Windows word sort, case/kana/width-insensitive,
        /// accent-sensitive, trailing spaces ignored); NULL sorts lowest; Id breaks ties.
        /// </summary>
        private sealed class ExportSortRow
        {
            private static readonly System.Globalization.CompareInfo SqlCompare =
                System.Globalization.CultureInfo.InvariantCulture.CompareInfo;

            private const System.Globalization.CompareOptions SqlCompareOptions =
                System.Globalization.CompareOptions.IgnoreCase
                | System.Globalization.CompareOptions.IgnoreKanaType
                | System.Globalization.CompareOptions.IgnoreWidth;

            public AssetExportRowVm Row { get; set; }

            public int Id { get; set; }

            public DateTime? CreatedAt { get; set; }

            public int? CategoryId { get; set; }

            public int? DepartmentId { get; set; }

            public static Comparison<ExportSortRow> CreateComparison(string sort, string direction)
            {
                var desc = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);
                Comparison<ExportSortRow> primary;
                switch ((sort ?? string.Empty).Trim().ToLowerInvariant())
                {
                    case "name":
                        primary = (x, y) => CompareText(x.Row.AssetName, y.Row.AssetName);
                        break;
                    case "category":
                        primary = (x, y) => CompareText(x.Row.CategoryName, y.Row.CategoryName);
                        break;
                    case "department":
                        primary = (x, y) => CompareText(x.Row.DepartmentName, y.Row.DepartmentName);
                        break;
                    case "status":
                        primary = (x, y) => ((int)x.Row.CurrentStatus).CompareTo((int)y.Row.CurrentStatus);
                        break;
                    case "bookvalue":
                    case "acquisition":
                        primary = (x, y) => Nullable.Compare(x.Row.AcquisitionCost, y.Row.AcquisitionCost);
                        break;
                    case "created":
                        primary = (x, y) => Nullable.Compare(x.CreatedAt, y.CreatedAt);
                        break;
                    default:
                        primary = (x, y) => CompareText(x.Row.AssetTag, y.Row.AssetTag);
                        break;
                }

                return (x, y) =>
                {
                    var result = primary(x, y);
                    if (result == 0)
                    {
                        result = x.Id.CompareTo(y.Id);
                    }

                    return desc ? -result : result;
                };
            }

            private static int CompareText(string x, string y)
            {
                if (x == null)
                {
                    return y == null ? 0 : -1;
                }

                if (y == null)
                {
                    return 1;
                }

                return SqlCompare.Compare(x.TrimEnd(' '), y.TrimEnd(' '), SqlCompareOptions);
            }
        }

        /// <summary>Id -> Name for a lookup table (AssetCategory/Department), same rows a LEFT JOIN on Id would hit.</summary>
        private static Dictionary<int, string> LoadNamesById(IDbConnection connection, string table, IEnumerable<int> ids)
        {
            var names = new Dictionary<int, string>();
            var distinct = ids.Distinct().ToList();
            const int chunkSize = 500;
            for (var offset = 0; offset < distinct.Count; offset += chunkSize)
            {
                var chunk = distinct.Skip(offset).Take(chunkSize).ToList();
                using (var command = connection.CreateCommand())
                {
                    var parameterNames = new List<string>();
                    for (var i = 0; i < chunk.Count; i++)
                    {
                        parameterNames.Add("@LookupId" + i);
                        SqlQueryHelper.AddParameter(command, "@LookupId" + i, chunk[i]);
                    }

                    command.CommandText = "SELECT [Id], [Name] FROM [" + table + "] WHERE [Id] IN (" + string.Join(", ", parameterNames) + ") OPTION (MAXDOP 1)";
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            names[Convert.ToInt32(reader["Id"])] = SqlQueryHelper.GetString(reader, "Name");
                        }
                    }
                }
            }

            return names;
        }

        private static int ResolveExportMaxRows()
        {
            var configured = ConfigurationManager.AppSettings["assetExportMaxRows"];
            int parsed;
            if (!string.IsNullOrWhiteSpace(configured) && int.TryParse(configured, out parsed) && parsed > 0)
            {
                return parsed;
            }

            return DefaultExportMaxRows;
        }

        private static AssetExportRowVm MapExportRow(IDataRecord record)
        {
            return new AssetExportRowVm
            {
                AssetTag = SqlQueryHelper.GetString(record, "AssetTag"),
                AssetName = SqlQueryHelper.GetString(record, "AssetName"),
                CurrentStatus = (AssetStatus)SqlQueryHelper.GetInt32(record, "CurrentStatus"),
                CategoryName = SqlQueryHelper.GetString(record, "CategoryName"),
                DepartmentName = SqlQueryHelper.GetString(record, "DepartmentName"),
                CurrentCustodianId = SqlQueryHelper.GetString(record, "CurrentCustodianId"),
                AcquisitionCost = SqlQueryHelper.GetDecimalNullable(record, "AcquisitionCost"),
                PurchaseDate = SqlQueryHelper.GetDateTimeNullable(record, "PurchaseDate"),
                SerialNumber = SqlQueryHelper.GetString(record, "SerialNumber")
            };
        }

        private int CountInternal(TenantQueryScope scope, AssetFilterVm filter)
        {
            var whereClause = BuildWhereClause(filter);
            var sql = "SELECT COUNT(*)" + FromClause + whereClause;

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = sql;
                    scope.AddScopeParameters(command);
                    AddFilterParameters(command, filter);
                    return Convert.ToInt32(command.ExecuteScalar());
                }
            }
        }

        /// <summary>Asset list "Missing sub-type" filter: assets still to be classified to a sub-type.</summary>
        internal const string MissingSubTypeClause = "a.[AssetSubTypeId] IS NULL";

        /// <summary>Migration 116: the asset's unit is in section @FilterSection or one of its sub-groups (same company).</summary>
        internal const string SectionFilterClause = "a.[DepartmentId] IN (SELECT sd.[Id] FROM [Department] sd WHERE sd.[OrganizationId] = a.[OrganizationId] AND sd.[SectionId] IS NOT NULL AND (sd.[SectionId] = @FilterSection OR sd.[SectionId] IN (SELECT sg.[Id] FROM [OrganizationSection] sg WHERE sg.[OrganizationId] = a.[OrganizationId] AND sg.[ParentSectionId] = @FilterSection)))";

        internal static string BuildWhereClause(AssetFilterVm filter)
        {
            var clauses = new List<string>
            {
                "a.[OrganizationId] = @OrganizationId",
                "a.[IsActive] = 1",
                SqlQueryHelper.FormatAssetDepartmentScopeSql("a")
            };

            if (filter != null)
            {
                if (!string.IsNullOrWhiteSpace(filter.Search))
                {
                    // Current custodian name/email (QA2 T3-search-DemoStaff): same-org user rows only, prefix match
                    // on first name, last name, "First Last" and email, evaluated in SQL as a correlated EXISTS.
                    // 2026-11-12 14:10 EAT: tags also match with hyphens ignored (AssetTagSearch): ACADEMEXAMINAT154 / EXAMINAT15.
                    clauses.Add(@"(
    a.[AssetTag] LIKE @SearchPrefix
    OR " + AssetTagSearch.SqlPredicate("a.[AssetTag]") + @"
    OR EXISTS (SELECT 1 FROM [AssetTagAlias] al WHERE al.[AssetId] = a.[Id] AND al.[OrganizationId] = a.[OrganizationId] AND al.[IsActive] = 1 AND (al.[AliasTag] LIKE @SearchPrefix OR " + AssetTagSearch.SqlPredicate("al.[AliasTag]") + @"))
    OR a.[AssetName] LIKE @SearchPrefix
    OR a.[SerialNumber] LIKE @SearchPrefix
    OR a.[BarcodeOrQRCode] LIKE @SearchPrefix
    OR EXISTS (
        SELECT 1 FROM [Users] cu
        WHERE cu.[Id] = a.[CurrentCustodianId]
          AND cu.[OrganizationId] = @OrganizationId
          AND (cu.[FirstName] LIKE @SearchPrefix
            OR cu.[LastName] LIKE @SearchPrefix
            OR cu.[Email] LIKE @SearchPrefix
            OR (cu.[FirstName] + N' ' + cu.[LastName]) LIKE @SearchPrefix)
    )
)");
                }

                if (filter.UnitDepartmentIds != null && filter.UnitDepartmentIds.Count > 0)
                {
                    // Department popup (2026-11-09): the chosen room, or the chosen department / sub-department and the
                    // units below it. Ids were checked against the user's scoped departments (AssetUnitFilter.Apply);
                    // the tenant and department-scope clauses above still apply.
                    clauses.Add("a.[DepartmentId] IN (" + string.Join(", ", filter.UnitDepartmentIds.Select((x, i) => "@FilterUnitIds" + i)) + ")");
                }
                else if (filter.DepartmentId.HasValue)
                {
                    clauses.Add("a.[DepartmentId] = @FilterDepartmentId");
                }

                if (filter.Section.HasValue)
                {
                    // Migration 116: assets whose own unit is in that company section, or in one of its sub-groups (same tenant).
                    clauses.Add(SectionFilterClause);
                }

                if (filter.CreatedFromUtc.HasValue)
                {
                    clauses.Add("a.[CreatedAt] >= @CreatedFromUtc");
                }

                if (filter.CreatedToUtcExclusive.HasValue)
                {
                    clauses.Add("a.[CreatedAt] < @CreatedToUtc");
                }

                if (filter.AssignedFromUtc.HasValue || filter.AssignedToUtcExclusive.HasValue)
                {
                    // Any assignment of this asset inside the window (not only the latest one).
                    clauses.Add("EXISTS (SELECT 1 FROM [AssetAssignment] aaf WHERE aaf.[AssetId] = a.[Id]"
                        + (filter.AssignedFromUtc.HasValue ? " AND aaf.[AssignedDate] >= @AssignedFromUtc" : string.Empty)
                        + (filter.AssignedToUtcExclusive.HasValue ? " AND aaf.[AssignedDate] < @AssignedToUtc" : string.Empty)
                        + ")");
                }

                if (filter.CategoryId.HasValue)
                {
                    clauses.Add("a.[CategoryId] = @CategoryId");
                }

                if (filter.DepartmentIds != null && filter.DepartmentIds.Count > 0)
                {
                    clauses.Add("a.[DepartmentId] IN (" + string.Join(", ", filter.DepartmentIds.Select((x, i) => "@FilterDeptIds" + i)) + ")");
                }

                if (filter.CategoryIds != null && filter.CategoryIds.Count > 0)
                {
                    clauses.Add("a.[CategoryId] IN (" + string.Join(", ", filter.CategoryIds.Select((x, i) => "@FilterCatIds" + i)) + ")");
                }

                if (filter.AssetTypeId.HasValue)
                {
                    clauses.Add("a.[AssetTypeId] = @AssetTypeId");
                }

                if (filter.AssetSubTypeId.HasValue)
                {
                    clauses.Add("a.[AssetSubTypeId] = @AssetSubTypeId");
                }

                if (filter.PurchaseRecordId.HasValue)
                {
                    // rel1014a: assets received on this purchase (same tenant as the asset), whatever their custody.
                    clauses.Add("EXISTS (SELECT 1 FROM [AssetReceiving] arf WHERE arf.[AssetId] = a.[Id] AND arf.[OrganizationId] = a.[OrganizationId] AND arf.[PurchaseRecordId] = @PurchaseRecordId)");
                }

                if (filter.SupplierId.HasValue)
                {
                    clauses.Add("a.[SupplierId] = @SupplierId");
                }

                if (filter.Status.HasValue)
                {
                    clauses.Add("a.[CurrentStatus] = @Status");
                }

                if (!string.IsNullOrWhiteSpace(filter.CustodianUserId))
                {
                    clauses.Add("a.[CurrentCustodianId] = @CustodianUserId");
                }

                if (filter.UnassignedOnly)
                {
                    clauses.Add("(a.[CurrentCustodianId] IS NULL OR LTRIM(RTRIM(a.[CurrentCustodianId])) = '')");
                }

                if (filter.MissingSubTypeOnly)
                {
                    clauses.Add(MissingSubTypeClause);
                }
            }

            return " WHERE " + string.Join(" AND ", clauses.ToArray());
        }

        internal static void AddFilterParameters(IDbCommand command, AssetFilterVm filter)
        {
            var searchPrefix = filter == null || string.IsNullOrWhiteSpace(filter.Search)
                ? null
                : SqlQueryHelper.BuildPrefixPattern(filter.Search);
            SqlQueryHelper.AddParameter(command, "@SearchPrefix", searchPrefix ?? (object)DBNull.Value);
            SqlQueryHelper.AddParameter(command, AssetTagSearch.ParameterName,
                (filter == null ? null : AssetTagSearch.BuildCompactPattern(filter.Search)) ?? (object)DBNull.Value);

            if (filter == null)
            {
                return;
            }

            SqlQueryHelper.AddParameter(command, "@FilterDepartmentId",
                filter.DepartmentId.HasValue ? (object)filter.DepartmentId.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@FilterSection",
                filter.Section.HasValue ? (object)filter.Section.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@CategoryId",
                filter.CategoryId.HasValue ? (object)filter.CategoryId.Value : DBNull.Value);
            if (filter.DepartmentIds != null)
            {
                for (var i = 0; i < filter.DepartmentIds.Count; i++)
                {
                    SqlQueryHelper.AddParameter(command, "@FilterDeptIds" + i, filter.DepartmentIds[i]);
                }
            }

            if (filter.UnitDepartmentIds != null)
            {
                for (var i = 0; i < filter.UnitDepartmentIds.Count; i++)
                {
                    SqlQueryHelper.AddParameter(command, "@FilterUnitIds" + i, filter.UnitDepartmentIds[i]);
                }
            }

            if (filter.CategoryIds != null)
            {
                for (var i = 0; i < filter.CategoryIds.Count; i++)
                {
                    SqlQueryHelper.AddParameter(command, "@FilterCatIds" + i, filter.CategoryIds[i]);
                }
            }

            SqlQueryHelper.AddParameter(command, "@AssetTypeId",
                filter.AssetTypeId.HasValue ? (object)filter.AssetTypeId.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@AssetSubTypeId",
                filter.AssetSubTypeId.HasValue ? (object)filter.AssetSubTypeId.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@SupplierId",
                filter.SupplierId.HasValue ? (object)filter.SupplierId.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@PurchaseRecordId",
                filter.PurchaseRecordId.HasValue ? (object)filter.PurchaseRecordId.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@Status",
                filter.Status.HasValue ? (object)(int)filter.Status.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@CustodianUserId",
                string.IsNullOrWhiteSpace(filter.CustodianUserId) ? (object)DBNull.Value : filter.CustodianUserId.Trim());
            SqlQueryHelper.AddParameter(command, "@CreatedFromUtc",
                filter.CreatedFromUtc.HasValue ? (object)filter.CreatedFromUtc.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@CreatedToUtc",
                filter.CreatedToUtcExclusive.HasValue ? (object)filter.CreatedToUtcExclusive.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@AssignedFromUtc",
                filter.AssignedFromUtc.HasValue ? (object)filter.AssignedFromUtc.Value : DBNull.Value);
            SqlQueryHelper.AddParameter(command, "@AssignedToUtc",
                filter.AssignedToUtcExclusive.HasValue ? (object)filter.AssignedToUtcExclusive.Value : DBNull.Value);
        }

        internal static string BuildOrderBy(string sort, string direction)
        {
            var desc = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);
            switch ((sort ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "name":
                    return desc ? "a.[AssetName] DESC, a.[Id] DESC" : "a.[AssetName] ASC, a.[Id] ASC";
                case "category":
                    return desc ? "c.[Name] DESC, a.[Id] DESC" : "c.[Name] ASC, a.[Id] ASC";
                case "department":
                    return desc ? "d.[Name] DESC, a.[Id] DESC" : "d.[Name] ASC, a.[Id] ASC";
                case "status":
                    return desc ? "a.[CurrentStatus] DESC, a.[Id] DESC" : "a.[CurrentStatus] ASC, a.[Id] ASC";
                case "bookvalue":
                case "acquisition":
                    return desc ? "a.[AcquisitionCost] DESC, a.[Id] DESC" : "a.[AcquisitionCost] ASC, a.[Id] ASC";
                case "created":
                    return desc ? "a.[CreatedAt] DESC, a.[Id] DESC" : "a.[CreatedAt] ASC, a.[Id] ASC";
                case "assigned":
                    // Never-assigned assets sort last in both directions.
                    return "CASE WHEN " + LastAssignedSql + " IS NULL THEN 1 ELSE 0 END ASC, "
                        + LastAssignedSql + (desc ? " DESC, a.[Id] DESC" : " ASC, a.[Id] ASC");
                case "activity":
                    return LastActivitySql + (desc ? " DESC, a.[Id] DESC" : " ASC, a.[Id] ASC");
                default:
                    return desc ? "a.[AssetTag] DESC, a.[Id] DESC" : "a.[AssetTag] ASC, a.[Id] ASC";
            }
        }

        private TenantQueryScope ResolveScope(AssetFilterVm filter)
        {
            if (filter != null && filter.OrganizationWide)
            {
                return TenantQueryScope.ForOrganizationOnly(_organizationScope);
            }

            return TenantQueryScope.Resolve(_organizationScope, _departmentScope);
        }

        private static AssetListVm MapAssetListItem(IDataRecord record)
        {
            return new AssetListVm
            {
                Id = Convert.ToInt32(record["Id"]),
                AssetTag = SqlQueryHelper.GetString(record, "AssetTag"),
                AssetName = SqlQueryHelper.GetString(record, "AssetName"),
                CategoryId = Convert.ToInt32(record["CategoryId"]),
                CategoryName = SqlQueryHelper.GetString(record, "CategoryName"),
                SerialNumber = SqlQueryHelper.GetString(record, "SerialNumber"),
                DepartmentName = SqlQueryHelper.GetString(record, "DepartmentName"),
                DepartmentId = record["DepartmentId"] == DBNull.Value ? (int?)null : Convert.ToInt32(record["DepartmentId"]),
                AssetTypeId = Convert.ToInt32(record["AssetTypeId"]),
                AssetTypeName = SqlQueryHelper.GetString(record, "AssetTypeName"),
                AssetSubTypeId = record["AssetSubTypeId"] == DBNull.Value ? (int?)null : Convert.ToInt32(record["AssetSubTypeId"]),
                Brand = SqlQueryHelper.GetString(record, "Brand"),
                Model = SqlQueryHelper.GetString(record, "Model"),
                AssetSubTypeName = AssetSubTypeNormalizer.NormalizeName(SqlQueryHelper.GetString(record, "AssetSubTypeName")),
                CurrentCustodianId = SqlQueryHelper.GetString(record, "CurrentCustodianId"),
                CurrentStatus = (AssetStatus)Convert.ToInt32(record["CurrentStatus"]),
                AcquisitionCost = SqlQueryHelper.GetDecimalNullable(record, "AcquisitionCost")
            };
        }
    }
}
