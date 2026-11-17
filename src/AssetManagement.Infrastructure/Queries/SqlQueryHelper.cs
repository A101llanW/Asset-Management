using System;
using System.Data;

namespace AssetManagement.Infrastructure.Queries
{
    public static class SqlQueryHelper
    {
        public const string AssetDepartmentScopeSql =
            "(@BypassDepartmentScope = 1 OR (@DenyDepartmentScope = 0 AND @DepartmentId IS NOT NULL AND {0}.[DepartmentId] = @DepartmentId)" +
            " OR (@IncludeClassDepartmentAssets = 1 AND EXISTS (SELECT 1 FROM [Department] dc WHERE dc.[Id] = {0}.[DepartmentId] AND dc.[DepartmentKind] = 2 AND dc.[IsActive] = 1))" +
            SectionScopeSql + ")";

        /// <summary>
        /// Migration 116: a section head / deputy with "sees all of this section's assets" on also sees every asset whose
        /// unit is in that (active) section or one of its sub-groups. @SectionScopeUserId is NULL for everyone else.
        /// A sub-group's own head / flag columns are ignored (sub-groups are grouping only; the parent section's apply).
        /// </summary>
        public const string SectionScopeSql =
            " OR (@SectionScopeUserId IS NOT NULL AND EXISTS (SELECT 1 FROM [Department] dss" +
            " INNER JOIN [OrganizationSection] ss ON ss.[Id] = dss.[SectionId] AND ss.[OrganizationId] = dss.[OrganizationId] AND ss.[IsActive] = 1" +
            " LEFT JOIN [OrganizationSection] sp ON sp.[Id] = ss.[ParentSectionId] AND sp.[OrganizationId] = ss.[OrganizationId] AND sp.[IsActive] = 1" +
            " WHERE dss.[Id] = {0}.[DepartmentId] AND (" +
            "(ss.[ParentSectionId] IS NULL AND ((ss.[HeadSeesAllAssets] = 1 AND ss.[HeadUserId] = @SectionScopeUserId) OR (ss.[DeputySeesAllAssets] = 1 AND ss.[DeputyHeadUserId] = @SectionScopeUserId)))" +
            " OR (sp.[Id] IS NOT NULL AND ((sp.[HeadSeesAllAssets] = 1 AND sp.[HeadUserId] = @SectionScopeUserId) OR (sp.[DeputySeesAllAssets] = 1 AND sp.[DeputyHeadUserId] = @SectionScopeUserId))))))";

        public static string FormatAssetDepartmentScopeSql(string tableAlias)
        {
            return string.Format(AssetDepartmentScopeSql, tableAlias);
        }

        public static void AddDepartmentScopeParameters(
            IDbCommand command,
            bool bypassesDepartmentScope,
            bool denyDepartmentScope,
            int? departmentId,
            bool includeClassDepartmentAssets = false,
            string sectionScopeUserId = null)
        {
            AddParameter(command, "@BypassDepartmentScope", bypassesDepartmentScope ? 1 : 0);
            AddParameter(command, "@DenyDepartmentScope", denyDepartmentScope ? 1 : 0);
            AddParameter(command, "@DepartmentId", departmentId.HasValue ? (object)departmentId.Value : DBNull.Value);
            AddParameter(command, "@IncludeClassDepartmentAssets", includeClassDepartmentAssets ? 1 : 0);
            AddParameter(command, "@SectionScopeUserId", string.IsNullOrWhiteSpace(sectionScopeUserId) ? (object)DBNull.Value : sectionScopeUserId.Trim());
        }

        public static void AddParameter(IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }

        public static string GetString(IDataRecord record, string columnName)
        {
            var value = record[columnName];
            return value == DBNull.Value ? null : value.ToString();
        }

        public static DateTime? GetDateTimeNullable(IDataRecord record, string columnName)
        {
            var value = record[columnName];
            if (value == null || value == DBNull.Value)
            {
                return null;
            }

            return Convert.ToDateTime(value);
        }

        public static decimal GetDecimal(IDataRecord record, string columnName, decimal defaultValue = 0m)
        {
            var value = record[columnName];
            if (value == null || value == DBNull.Value)
            {
                return defaultValue;
            }

            return Convert.ToDecimal(value);
        }

        public static decimal? GetDecimalNullable(IDataRecord record, string columnName)
        {
            var value = record[columnName];
            if (value == null || value == DBNull.Value)
            {
                return null;
            }

            return Convert.ToDecimal(value);
        }

        public static int GetInt32(IDataRecord record, string columnName, int defaultValue = 0)
        {
            var value = record[columnName];
            if (value == null || value == DBNull.Value)
            {
                return defaultValue;
            }

            return Convert.ToInt32(value);
        }

        public static string BuildPrefixPattern(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return null;
            }

            return term.Trim() + "%";
        }

        public static string BuildContainsPattern(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return null;
            }

            return "%" + term.Trim() + "%";
        }
    }
}
