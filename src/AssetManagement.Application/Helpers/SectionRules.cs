using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Helpers
{
    /// <summary>Migration 116: validation for company-managed sections (pure; no database).</summary>
    public static class SectionRules
    {
        public const int MaxCodeLength = 20;
        public const int MaxNameLength = 100;
        public const int MaxTagPrefixLength = 20;

        public const string SubGroupOwnSettingsMessage =
            "A sub-group is for grouping and filtering only: it has no head, deputy, approval or visibility settings and no tag prefix of its own. It uses its parent section's.";

        /// <summary>
        /// Allan 2026-11-16: sub-groups (e.g. O levels / A levels under Senior School) are grouping / filtering only.
        /// True when the section carries any head, deputy, approval, visibility or tag-prefix setting.
        /// </summary>
        public static bool HasOwnSettings(OrganizationSection section)
        {
            return section != null
                && (!string.IsNullOrWhiteSpace(section.HeadUserId)
                    || !string.IsNullOrWhiteSpace(section.DeputyHeadUserId)
                    || !string.IsNullOrWhiteSpace(section.TagPrefix)
                    || section.HeadSeesAllAssets
                    || section.DeputySeesAllAssets
                    || section.DeputyMayApproveWhenHeadAway
                    || section.HeadIsAway);
        }

        /// <summary>Clears every head / deputy / approval / visibility / tag-prefix setting (used for sub-groups).</summary>
        public static void ClearOwnSettings(OrganizationSection section)
        {
            if (section == null)
            {
                return;
            }

            section.HeadUserId = null;
            section.DeputyHeadUserId = null;
            section.TagPrefix = null;
            section.HeadSeesAllAssets = false;
            section.DeputySeesAllAssets = false;
            section.DeputyMayApproveWhenHeadAway = false;
            section.HeadIsAway = false;
        }

        /// <summary>Upper-cases and keeps A-Z, 0-9 and single hyphens (trimmed). Null when nothing usable is left.</summary>
        public static string NormalizeCode(string raw)
        {
            var text = Regex.Replace((raw ?? string.Empty).Trim().ToUpperInvariant(), "[^A-Z0-9-]", string.Empty);
            text = Regex.Replace(text, "-{2,}", "-").Trim('-');
            return text.Length == 0 ? null : text;
        }

        public static string NormalizeName(string raw)
        {
            var text = Regex.Replace((raw ?? string.Empty).Trim(), @"\s{2,}", " ");
            return text.Length == 0 ? null : text;
        }

        /// <summary>
        /// Errors for saving <paramref name="candidate"/> among the company's <paramref name="existing"/> sections
        /// (the candidate itself may be in the list when editing). Empty list = valid.
        /// </summary>
        public static IList<string> Validate(OrganizationSection candidate, IEnumerable<OrganizationSection> existing)
        {
            var errors = new List<string>();
            if (candidate == null)
            {
                errors.Add("Nothing to save.");
                return errors;
            }

            var others = (existing ?? Enumerable.Empty<OrganizationSection>())
                .Where(x => x != null && x.Id != candidate.Id && x.OrganizationId == candidate.OrganizationId)
                .ToList();
            var name = NormalizeName(candidate.Name);
            var code = NormalizeCode(candidate.Code);
            if (name == null)
            {
                errors.Add("Name is required.");
            }
            else if (name.Length > MaxNameLength)
            {
                errors.Add("Name can be at most " + MaxNameLength + " characters.");
            }

            if (code == null)
            {
                errors.Add("Code is required (letters, digits and hyphens).");
            }
            else if (code.Length > MaxCodeLength)
            {
                errors.Add("Code can be at most " + MaxCodeLength + " characters.");
            }

            if (name != null && others.Any(x => string.Equals(NormalizeName(x.Name), name, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add("Another section in this company is already called \"" + name + "\".");
            }

            if (code != null && others.Any(x => string.Equals(NormalizeCode(x.Code), code, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add("Another section in this company already uses the code " + code + ".");
            }

            if (candidate.ParentSectionId.HasValue)
            {
                var parent = others.FirstOrDefault(x => x.Id == candidate.ParentSectionId.Value);
                if (candidate.Id > 0 && candidate.ParentSectionId.Value == candidate.Id)
                {
                    errors.Add("A section cannot be its own sub-group.");
                }
                else if (parent == null)
                {
                    errors.Add("The parent section was not found in this company.");
                }
                else if (parent.ParentSectionId.HasValue)
                {
                    errors.Add("Sub-groups are one level deep: " + parent.Name + " is already a sub-group.");
                }

                if (candidate.Id > 0 && others.Any(x => x.ParentSectionId == candidate.Id))
                {
                    errors.Add("This section has sub-groups, so it cannot become a sub-group itself.");
                }
            }

            if (!string.IsNullOrWhiteSpace(candidate.TagPrefix)
                && (!Regex.IsMatch(candidate.TagPrefix.Trim(), "^[A-Za-z0-9-]+$") || AssetTagPrefixResolver.NormalizePrefix(candidate.TagPrefix) == null))
            {
                errors.Add("Tag prefix can only use letters, digits and hyphens.");
            }

            if (!string.IsNullOrWhiteSpace(candidate.HeadUserId)
                && string.Equals(candidate.HeadUserId.Trim(), (candidate.DeputyHeadUserId ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
            {
                errors.Add("The deputy must be a different person from the head.");
            }

            if (candidate.ParentSectionId.HasValue && HasOwnSettings(candidate))
            {
                errors.Add(SubGroupOwnSettingsMessage);
            }

            return errors;
        }

        /// <summary>
        /// Why the section (with its sub-groups) cannot be deactivated, or null when it is free.
        /// In use = an active sub-group, an active unit (department, Year, class, room) in it, or an open requisition for one.
        /// </summary>
        public static string DeactivateBlockedReason(
            int sectionId,
            SectionCatalog catalog,
            IEnumerable<Department> departments,
            int openRequisitionCount,
            int assetCount)
        {
            catalog = catalog ?? SectionCatalog.Empty;
            var parts = new List<string>();
            var activeChildren = catalog.Children(sectionId, true);
            if (activeChildren.Count > 0)
            {
                parts.Add(activeChildren.Count + " active sub-group(s)");
            }

            var ids = new HashSet<int>(catalog.ExpandIds(sectionId));
            var units = (departments ?? Enumerable.Empty<Department>())
                .Count(x => x != null && x.IsActive && x.SectionId.HasValue && ids.Contains(x.SectionId.Value));
            if (units > 0)
            {
                parts.Add(units + " active unit(s)");
            }

            if (assetCount > 0)
            {
                parts.Add(assetCount + " asset(s)");
            }

            if (openRequisitionCount > 0)
            {
                parts.Add(openRequisitionCount + " open requisition(s)");
            }

            return parts.Count == 0
                ? null
                : "This section is still in use (" + string.Join(", ", parts.ToArray()) + "). Move them to another section or school-wide first.";
        }

        /// <summary>
        /// A sub-type name may not contain a section's name or code (whole word, case-insensitive). Returns the clashing
        /// section's name, or null when the name is fine.
        /// </summary>
        public static string FindSectionNameInSubTypeName(string subTypeName, IEnumerable<OrganizationSection> sections)
        {
            var text = (subTypeName ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return null;
            }

            foreach (var section in sections ?? Enumerable.Empty<OrganizationSection>())
            {
                if (section == null)
                {
                    continue;
                }

                foreach (var token in new[] { NormalizeName(section.Name), NormalizeCode(section.Code) })
                {
                    if (string.IsNullOrWhiteSpace(token))
                    {
                        continue;
                    }

                    var pattern = @"(^|[^A-Za-z0-9])" + Regex.Escape(token) + @"($|[^A-Za-z0-9])";
                    if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        return section.Name;
                    }
                }
            }

            return null;
        }

        /// <summary>True when the exception means the 116 schema (table or column) is not in the database yet.</summary>
        public static bool IsMissingSectionSchema(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                var message = current.Message ?? string.Empty;
                if (message.IndexOf("OrganizationSection", StringComparison.OrdinalIgnoreCase) >= 0
                    || message.IndexOf("SectionId", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (message.IndexOf("Invalid object name", StringComparison.OrdinalIgnoreCase) >= 0
                        || message.IndexOf("Invalid column name", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
