using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// 2026-11-13 (Allan, tag-to-register phase 2): "Tag initials" = Department.AssetTagPrefix (migration 102), the
    /// prefix override on a department, sub-department or room. Shared by the department Edit screen and the
    /// Settings › Asset tags overrides table so both validate the same way. Changing initials only affects NEW tags;
    /// nothing here touches an Asset row.
    /// </summary>
    public static class AssetTagInitialsRules
    {
        public const int MinLength = 2;
        public const int MaxLength = AssetTagPrefixResolver.MaxPrefixLength; // 20

        public const string NewTagsOnlyHint = "Changing the code only affects new tags. Existing tags keep their current code.";

        public const string RequiredOnCreateMessage = "Tag initials are required when creating a room. They must be unique in the company.";

        public const string CannotClearMessage = "Tag initials can't be cleared once a room has them. Existing tags stay the same; only new tags use these initials.";

        private static readonly Regex AllowedChars = new Regex("^[A-Z0-9-]+$", RegexOptions.Compiled);
        private static readonly Regex TrailingNumberGroup = new Regex("(^|-)[0-9]+$", RegexOptions.Compiled);

        public sealed class Check
        {
            /// <summary>Upper-cased value to store; null = blank (inherit).</summary>
            public string Normalized { get; set; }

            public string Error { get; set; }

            public string Warning { get; set; }

            public bool IsValid
            {
                get { return Error == null; }
            }
        }

        /// <summary>
        /// Format only. Blank = inherit (valid, Normalized null). Upper-cases and turns spaces/underscores into hyphens,
        /// then refuses anything else rather than silently dropping characters.
        /// </summary>
        public static Check ValidateFormat(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return new Check { Normalized = null };
            }

            var value = Regex.Replace(raw.Trim().ToUpperInvariant(), @"[\s_]+", "-");
            if (!AllowedChars.IsMatch(value))
            {
                return new Check { Normalized = value, Error = "Tag initials may only use letters A-Z, digits 0-9 and single hyphens." };
            }

            if (value.Contains("--") || value.StartsWith("-", StringComparison.Ordinal) || value.EndsWith("-", StringComparison.Ordinal))
            {
                return new Check { Normalized = value, Error = "Tag initials may only use single hyphens between letters or digits (not at the start or end)." };
            }

            if (value.Length < MinLength || value.Length > MaxLength)
            {
                return new Check { Normalized = value, Error = "Tag initials must be " + MinLength + " to " + MaxLength + " characters (\"" + value + "\" has " + value.Length + ")." };
            }

            if (TrailingNumberGroup.IsMatch(value))
            {
                return new Check { Normalized = value, Error = "Tag initials can't end with a number group (\"" + value + "\" would look like a tag number). Use letters at the end, e.g. ART-B." };
            }

            return new Check { Normalized = value };
        }

        /// <summary>Another ACTIVE department/room of the same company already using these initials, or null.</summary>
        public static Department FindDuplicate(int departmentId, int? organizationId, string normalized, IEnumerable<Department> departments)
        {
            if (string.IsNullOrWhiteSpace(normalized) || departments == null)
            {
                return null;
            }

            return departments.FirstOrDefault(x => x != null
                && x.Id != departmentId
                && x.IsActive
                && (!organizationId.HasValue || !x.OrganizationId.HasValue || x.OrganizationId == organizationId)
                && string.Equals(AssetTagPrefixResolver.NormalizePrefix(x.AssetTagPrefix), normalized, StringComparison.Ordinal));
        }

        public static string DuplicateMessage(string normalized, Department other)
        {
            return "Tag initials " + normalized + " are already used by " + (other == null ? "another department or room" : DescribeUnit(other))
                + ". Pick different initials.";
        }

        /// <summary>Warning only (never blocks): the initials equal the tenant prefix or a section prefix (Prep / Senior / KG).</summary>
        public static string SectionClashWarning(string normalized, string tenantPrefix, IDictionary<DepartmentSection, string> sectionPrefixes)
        {
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return null;
            }

            if (sectionPrefixes != null)
            {
                foreach (var pair in sectionPrefixes)
                {
                    if (string.Equals(AssetTagPrefixResolver.NormalizePrefix(pair.Value), normalized, StringComparison.Ordinal))
                    {
                        return "Note: " + normalized + " is also the " + DepartmentSectionHelper.Label(pair.Key)
                            + " section prefix, so tags from both will share one number series.";
                    }
                }
            }

            if (string.Equals(AssetTagPrefixResolver.NormalizePrefix(tenantPrefix), normalized, StringComparison.Ordinal))
            {
                return "Note: " + normalized + " is also the company-wide tag prefix, so tags from both will share one number series.";
            }

            return null;
        }

        /// <summary>Full check used by the Edit screen and the service (format, then duplicate, then warning).</summary>
        public static Check Evaluate(
            int departmentId,
            int? organizationId,
            string raw,
            IEnumerable<Department> departments,
            string tenantPrefix,
            IDictionary<DepartmentSection, string> sectionPrefixes)
        {
            var check = ValidateFormat(raw);
            if (!check.IsValid || check.Normalized == null)
            {
                return check;
            }

            var duplicate = FindDuplicate(departmentId, organizationId, check.Normalized, departments);
            if (duplicate != null)
            {
                check.Error = DuplicateMessage(check.Normalized, duplicate);
                return check;
            }

            check.Warning = SectionClashWarning(check.Normalized, tenantPrefix, sectionPrefixes);
            return check;
        }

        /// <summary>Create room or class: blank is an error (not inherit). Same format and uniqueness as Evaluate.</summary>
        public static Check EvaluateRequiredOnCreate(
            int? organizationId,
            string raw,
            IEnumerable<Department> departments,
            string tenantPrefix,
            IDictionary<DepartmentSection, string> sectionPrefixes)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return new Check { Error = RequiredOnCreateMessage };
            }

            return Evaluate(0, organizationId, raw, departments, tenantPrefix, sectionPrefixes);
        }

        /// <summary>
        /// Edit/save. If this is a room or class that already has initials, blank is refused. Otherwise same as Evaluate
        /// (blank still means inherit for departments, sub-departments, and rooms that never had initials).
        /// </summary>
        public static Check EvaluateSave(
            int departmentId,
            int? organizationId,
            string raw,
            IEnumerable<Department> departments,
            string tenantPrefix,
            IDictionary<DepartmentSection, string> sectionPrefixes,
            bool isRoomKind,
            string currentNormalized)
        {
            var check = ValidateFormat(raw);
            if (isRoomKind && !string.IsNullOrWhiteSpace(currentNormalized) && check.IsValid && check.Normalized == null)
            {
                check.Error = CannotClearMessage;
                return check;
            }

            if (!check.IsValid || check.Normalized == null)
            {
                return check;
            }

            var duplicate = FindDuplicate(departmentId, organizationId, check.Normalized, departments);
            if (duplicate != null)
            {
                check.Error = DuplicateMessage(check.Normalized, duplicate);
                return check;
            }

            check.Warning = SectionClashWarning(check.Normalized, tenantPrefix, sectionPrefixes);
            return check;
        }

        private static string DescribeUnit(Department unit)
        {
            var kind = unit.DepartmentKind == DepartmentKind.Room || unit.DepartmentKind == DepartmentKind.Class
                ? "room"
                : unit.DepartmentKind == DepartmentKind.SubDepartment ? "sub-department" : "department";
            return kind + " " + (unit.Name ?? ("#" + unit.Id));
        }
    }
}
