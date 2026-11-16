using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Linked items (migration 114, Allan 2026-11-09): sub-types that are the same physical item under different
    /// names, e.g. Senior "Student chair (Plastic)" and KG/Prep "Assistant teacher chair". Pure rules shared by the
    /// service, the reports, the grouped asset list, search and the requisition hint (no I/O, unit tested).
    /// Allan's decisions: sub-types only (no type-level links); every member shares one asset type; reports combine
    /// linked items by default with a per-report "show unlinked" option; requisitions get a read-only hint only.
    /// </summary>
    public static class AssetSubTypeLinkRules
    {
        /// <summary>Create, edit and delete linked items. Assignable on the Roles screen; migration 114 grants it to Company Admin only.</summary>
        public const string ManagePermission = "Catalog.LinkItems";

        /// <summary>Viewing the linked-items list.</summary>
        public const string ViewPermission = "Assets.View";

        public const int MaxReportNameLength = 200;

        public const int MinMembers = 2;

        public const string ReportNameFromMember = "member";

        public const string ReportNameCustom = "custom";

        public const string AuditCreate = "AssetSubTypeLinks.Create";
        public const string AuditEdit = "AssetSubTypeLinks.Edit";
        public const string AuditDelete = "AssetSubTypeLinks.Delete";
        public const string AuditMemberRemoved = "AssetSubTypeLinks.MemberRemoved";

        public const string GroupTable = "AssetSubTypeLinkGroup";
        public const string MemberTable = "AssetSubTypeLinkMember";

        public const string NotAvailableMessage = "Linked items are not available yet: database migration 114 (AssetSubTypeLink) has not been applied.";

        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>Asset statuses that count as free stock (same list as AssetStockService).</summary>
        public static readonly AssetStatus[] FreeStockStatuses = { AssetStatus.InStore, AssetStatus.Returned, AssetStatus.Received };

        /// <summary>Trimmed, inner whitespace collapsed; null when blank.</summary>
        public static string NormalizeReportName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return Whitespace.Replace(value.Trim(), " ");
        }

        public static bool ReportNamesEqual(string left, string right)
        {
            return string.Equals(NormalizeReportName(left), NormalizeReportName(right), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The name reports show for the group: either one member sub-type's name (source "member" + its id) or a custom
        /// name (source "custom"). Throws ArgumentException with a user-facing message when the choice is invalid.
        /// </summary>
        public static string ResolveReportName(string source, int? memberSubTypeId, string customName, IDictionary<int, string> memberNames)
        {
            if (string.Equals((source ?? string.Empty).Trim(), ReportNameCustom, StringComparison.OrdinalIgnoreCase))
            {
                var custom = NormalizeReportName(customName);
                if (custom == null)
                {
                    throw new ArgumentException("Enter the custom report name, or pick one of the linked sub-type names.");
                }

                if (custom.Length > MaxReportNameLength)
                {
                    throw new ArgumentException("The report name can be at most " + MaxReportNameLength + " characters.");
                }

                return custom;
            }

            string memberName;
            if (!memberSubTypeId.HasValue || memberNames == null || !memberNames.TryGetValue(memberSubTypeId.Value, out memberName))
            {
                throw new ArgumentException("Pick which linked sub-type name reports should show, or choose a custom name.");
            }

            var normalized = NormalizeReportName(memberName);
            if (normalized == null)
            {
                throw new ArgumentException("That sub-type has no name; choose a custom report name.");
            }

            return normalized.Length > MaxReportNameLength ? normalized.Substring(0, MaxReportNameLength) : normalized;
        }

        /// <summary>Ids whose type is not the group's type (Allan: no cross-type links). Order kept, duplicates removed.</summary>
        public static IList<int> FindCrossTypeMembers(int groupAssetTypeId, IEnumerable<KeyValuePair<int, int>> memberSubTypeIdToTypeId)
        {
            return (memberSubTypeIdToTypeId ?? Enumerable.Empty<KeyValuePair<int, int>>())
                .Where(x => x.Value != groupAssetTypeId)
                .Select(x => x.Key)
                .Distinct()
                .ToList();
        }

        /// <summary>Distinct positive ids in first-seen order.</summary>
        public static IList<int> NormalizeMemberIds(IEnumerable<int> ids)
        {
            var seen = new HashSet<int>();
            var result = new List<int>();
            foreach (var id in ids ?? Enumerable.Empty<int>())
            {
                if (id > 0 && seen.Add(id))
                {
                    result.Add(id);
                }
            }

            return result;
        }

        public const string NoSectionHintLabel = "company custody / school-wide";

        /// <summary>The section label, or "company custody / school-wide" when there is none.</summary>
        public static string SectionLabel(string sectionLabel)
        {
            return string.IsNullOrWhiteSpace(sectionLabel) ? NoSectionHintLabel : sectionLabel.Trim();
        }

        /// <summary>Allan's wording: "N available as linked item &lt;name&gt; in &lt;section&gt;".</summary>
        public static string FormatStockHint(int count, string reportName, string sectionLabel)
        {
            return count + " available as linked item " + (NormalizeReportName(reportName) ?? "(unnamed)") + " in " + SectionLabel(sectionLabel);
        }

        /// <summary>
        /// Requisition hint lines (read-only): only when the line's own sub-type has no free stock; one line per section
        /// (migration 116: by section id, in the company's section order) that holds free units of the OTHER members,
        /// then company custody / school-wide.
        /// </summary>
        public static IList<string> BuildStockHints(int ownFreeStock, string reportName, IEnumerable<KeyValuePair<int?, int>> otherMembersFreeBySection, SectionCatalog sections)
        {
            var hints = new List<string>();
            if (ownFreeStock > 0)
            {
                return hints;
            }

            sections = sections ?? SectionCatalog.Empty;
            var bySection = new Dictionary<int, int>();
            foreach (var pair in otherMembersFreeBySection ?? Enumerable.Empty<KeyValuePair<int?, int>>())
            {
                if (pair.Value <= 0)
                {
                    continue;
                }

                var key = pair.Key.HasValue && sections.Get(pair.Key) != null ? pair.Key.Value : -1;
                int existing;
                bySection.TryGetValue(key, out existing);
                bySection[key] = existing + pair.Value;
            }

            var order = sections.Ordered(false).Select(x => x.Id).ToList();
            foreach (var key in bySection.Keys.OrderBy(k => k < 0 ? int.MaxValue : order.IndexOf(k)))
            {
                hints.Add(FormatStockHint(bySection[key], reportName, key < 0 ? null : sections.Label(key)));
            }

            return hints;
        }

        /// <summary>Search match label for an asset returned because its sub-type is linked to what was searched.</summary>
        public static string SearchMatchLabel(string reportName)
        {
            return "Linked item: " + (NormalizeReportName(reportName) ?? "(unnamed)");
        }

        /// <summary>Reports and the grouped list combine linked items unless the user ticks "show unlinked" (null = combine).</summary>
        public static bool ShouldCombine(bool? combineLinked)
        {
            return combineLinked != false;
        }
    }
}
