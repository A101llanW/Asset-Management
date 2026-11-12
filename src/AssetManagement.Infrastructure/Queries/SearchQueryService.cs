using System;
using AssetManagement.Application.Helpers;
using System.Collections.Generic;
using System.Data;
using AssetManagement.Application;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Queries
{
    public class SearchQueryService : ISearchQueryService
    {
        internal static readonly string SearchSql = BuildSearchSql(false);

        /// <summary>Search with linked items (migration 114): also returns units of sub-types linked to a match.</summary>
        internal static readonly string LinkedSearchSql = BuildSearchSql(true);

        /// <summary>
        /// Linked item whose report name, or any member sub-type's name, matches the prefix, for the asset's own
        /// sub-type. Same company throughout (asset, member, group, member sub-type).
        /// </summary>
        internal const string LinkedApplySql = @"
OUTER APPLY (
    SELECT TOP (1) slg.[ReportName] AS LinkedName
    FROM [AssetSubTypeLinkMember] slm
    INNER JOIN [AssetSubTypeLinkGroup] slg ON slg.[Id] = slm.[GroupId] AND slg.[OrganizationId] = slm.[OrganizationId] AND slg.[IsActive] = 1
    WHERE a.[AssetSubTypeId] IS NOT NULL
      AND slm.[AssetSubTypeId] = a.[AssetSubTypeId]
      AND slm.[OrganizationId] = a.[OrganizationId]
      AND (
        slg.[ReportName] LIKE @Prefix
        OR EXISTS (
            SELECT 1 FROM [AssetSubTypeLinkMember] om
            INNER JOIN [AssetSubType] ost ON ost.[Id] = om.[AssetSubTypeId] AND ost.[OrganizationId] = om.[OrganizationId]
            WHERE om.[GroupId] = slg.[Id] AND om.[OrganizationId] = slg.[OrganizationId] AND ost.[Name] LIKE @Prefix)
      )
) lk";

        /// <summary>
        /// 2026-11-12 17:01 EAT (Allan): Scan/Lookup and the header search match the asset NAME anywhere, so "chair" finds
        /// "Foldable chair". Same rule as the hyphen-free tag search (AssetTagSearch): 3+ characters match anywhere,
        /// 1-2 characters match the start only. LIKE wildcards in the term are escaped. Tags, serials, departments
        /// and custodians are unchanged.
        /// </summary>
        internal const string NameParameterName = "@NameSearch";

        internal static string BuildNamePattern(string term)
        {
            var value = (term ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return null;
            }

            if (value.Length > AssetTagSearch.MaxTermLength)
            {
                value = value.Substring(0, AssetTagSearch.MaxTermLength);
            }

            var escaped = value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
            return value.Length >= AssetTagSearch.MinContainsLength ? "%" + escaped + "%" : escaped + "%";
        }

        private static string BuildSearchSql(bool includeLinked)
        {
            return @"
SELECT TOP (@MaxResults)
    a.[Id] AS AssetId,
    a.[AssetTag],
    a.[AssetName],
    a.[SerialNumber],
    a.[CurrentStatus],
    d.[Name] AS DepartmentName,
    CASE
        WHEN NULLIF(LTRIM(RTRIM(ISNULL(u.[FirstName], '') + ' ' + ISNULL(u.[LastName], ''))), '') IS NOT NULL
        THEN LTRIM(RTRIM(ISNULL(u.[FirstName], '') + ' ' + ISNULL(u.[LastName], '')))
        ELSE u.[Email]
    END AS CustodianName,
    CASE WHEN a.[AssetTag] LIKE @Prefix OR " + AssetTagSearch.SqlPredicate("a.[AssetTag]") + @" OR EXISTS (SELECT 1 FROM [AssetTagAlias] al WHERE al.[AssetId] = a.[Id] AND al.[OrganizationId] = a.[OrganizationId] AND al.[IsActive] = 1 AND (al.[AliasTag] LIKE @Prefix OR " + AssetTagSearch.SqlPredicate("al.[AliasTag]") + @")) THEN 1 ELSE 0 END AS MatchTag,
    CASE WHEN a.[SerialNumber] LIKE @Prefix THEN 1 ELSE 0 END AS MatchSerial,
    CASE WHEN a.[AssetName] LIKE @NameSearch THEN 1 ELSE 0 END AS MatchName,
    CASE WHEN d.[Name] LIKE @Prefix THEN 1 ELSE 0 END AS MatchDepartment,
    CASE
        WHEN u.[Id] IS NOT NULL AND (
            (ISNULL(u.[FirstName], '') + ' ' + ISNULL(u.[LastName], '')) LIKE @Prefix
            OR u.[Email] LIKE @Prefix
        ) THEN 1
        ELSE 0
    END AS MatchCustodian" + (includeLinked ? @",
    lk.[LinkedName] AS LinkedItemName" : string.Empty) + @"
FROM [Asset] a
LEFT JOIN [Department] d ON d.[Id] = a.[DepartmentId]
LEFT JOIN [Users] u ON u.[Id] = a.[CurrentCustodianId]" + (includeLinked ? LinkedApplySql : string.Empty) + @"
WHERE a.[OrganizationId] = @OrganizationId
  AND a.[IsActive] = 1
  AND " + SqlQueryHelper.FormatAssetDepartmentScopeSql("a") + @"
  AND (
    a.[AssetTag] LIKE @Prefix
    OR " + AssetTagSearch.SqlPredicate("a.[AssetTag]") + @"
    OR EXISTS (SELECT 1 FROM [AssetTagAlias] al WHERE al.[AssetId] = a.[Id] AND al.[OrganizationId] = a.[OrganizationId] AND al.[IsActive] = 1 AND (al.[AliasTag] LIKE @Prefix OR " + AssetTagSearch.SqlPredicate("al.[AliasTag]") + @"))
    OR a.[SerialNumber] LIKE @Prefix
    OR a.[AssetName] LIKE @NameSearch
    OR d.[Name] LIKE @Prefix
    OR (ISNULL(u.[FirstName], '') + ' ' + ISNULL(u.[LastName], '')) LIKE @Prefix
    OR u.[Email] LIKE @Prefix" + (includeLinked ? @"
    OR lk.[LinkedName] IS NOT NULL" : string.Empty) + @"
  )
ORDER BY
    CASE WHEN " + TagMatchSql + @" THEN 0 WHEN a.[AssetName] LIKE @NameSearch THEN 1 ELSE 2 END,
    CASE WHEN " + TagMatchSql + @" THEN a.[AssetTag] END ASC,
    a.[AssetName] ASC,
    a.[AssetTag] ASC,
    a.[Id] ASC";
        }

        /// <summary>
        /// Order (2026-11-12 17:01 EAT): tag matches first in tag order (scanner / tag searches unchanged), then name
        /// matches grouped by name (so "chair" lists each kind of chair together), then the rest; tag breaks ties.
        /// A property, not a field: SearchSql is built in a static initializer that runs before later fields.
        /// </summary>
        private static string TagMatchSql
        {
            get { return "a.[AssetTag] LIKE @Prefix OR " + AssetTagSearch.SqlPredicate("a.[AssetTag]") + " OR EXISTS (SELECT 1 FROM [AssetTagAlias] al WHERE al.[AssetId] = a.[Id] AND al.[OrganizationId] = a.[OrganizationId] AND al.[IsActive] = 1 AND (al.[AliasTag] LIKE @Prefix OR " + AssetTagSearch.SqlPredicate("al.[AliasTag]") + "))"; }
        }

        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IDepartmentScopeService _departmentScope;

        public SearchQueryService(
            ISqlConnectionFactory connectionFactory,
            IOrganizationScopeService organizationScope,
            IDepartmentScopeService departmentScope)
        {
            _connectionFactory = connectionFactory;
            _organizationScope = organizationScope;
            _departmentScope = departmentScope;
        }

        public GlobalSearchResultVm GlobalSearch(string term, int maxResults)
        {
            var query = (term ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(query))
            {
                return new GlobalSearchResultVm
                {
                    Query = query,
                    Assets = new List<GlobalSearchHitVm>(),
                    TotalCount = 0
                };
            }

            var take = maxResults <= 0 ? 25 : Math.Min(maxResults, 25);
            var scope = TenantQueryScope.Resolve(_organizationScope, _departmentScope);
            var hits = new List<GlobalSearchHitVm>();

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                var includeLinked = AssetSubTypeLinkAvailability.TablesExist(connection);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = includeLinked ? LinkedSearchSql : SearchSql;
                    scope.AddScopeParameters(command);
                    SqlQueryHelper.AddParameter(command, "@Prefix", SqlQueryHelper.BuildPrefixPattern(query));
                    // 2026-11-12: header search also finds tags typed without hyphens (AssetTagSearch).
                    SqlQueryHelper.AddParameter(command, AssetTagSearch.ParameterName, AssetTagSearch.BuildCompactPattern(query) ?? (object)DBNull.Value);
                    SqlQueryHelper.AddParameter(command, NameParameterName, BuildNamePattern(query) ?? (object)DBNull.Value);
                    SqlQueryHelper.AddParameter(command, "@MaxResults", take);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            hits.Add(MapHit(reader, includeLinked));
                        }
                    }
                }
            }

            return new GlobalSearchResultVm
            {
                Query = query,
                Assets = hits,
                TotalCount = hits.Count
            };
        }

        private static GlobalSearchHitVm MapHit(IDataRecord record, bool includeLinked)
        {
            var reasons = new List<string>();
            if (Convert.ToInt32(record["MatchTag"]) == 1)
            {
                reasons.Add("Asset tag");
            }

            if (Convert.ToInt32(record["MatchSerial"]) == 1)
            {
                reasons.Add("Serial number");
            }

            if (Convert.ToInt32(record["MatchName"]) == 1)
            {
                reasons.Add("Asset name");
            }

            if (Convert.ToInt32(record["MatchDepartment"]) == 1)
            {
                reasons.Add("Department");
            }

            if (Convert.ToInt32(record["MatchCustodian"]) == 1)
            {
                reasons.Add("Custodian");
            }

            // Linked items (migration 114): a unit found only through its linked item says so.
            if (includeLinked && reasons.Count == 0)
            {
                var linkedName = SqlQueryHelper.GetString(record, "LinkedItemName");
                if (!string.IsNullOrWhiteSpace(linkedName))
                {
                    reasons.Add(AssetManagement.Application.Helpers.AssetSubTypeLinkRules.SearchMatchLabel(linkedName));
                }
            }

            return new GlobalSearchHitVm
            {
                AssetId = Convert.ToInt32(record["AssetId"]),
                AssetTag = SqlQueryHelper.GetString(record, "AssetTag"),
                AssetName = SqlQueryHelper.GetString(record, "AssetName"),
                SerialNumber = SqlQueryHelper.GetString(record, "SerialNumber"),
                DepartmentName = SqlQueryHelper.GetString(record, "DepartmentName"),
                CustodianName = SqlQueryHelper.GetString(record, "CustodianName") ?? DisplayText.Empty,
                Status = ((AssetStatus)Convert.ToInt32(record["CurrentStatus"])).ToString(),
                MatchReason = string.Join(", ", reasons.ToArray())
            };
        }
    }
}
