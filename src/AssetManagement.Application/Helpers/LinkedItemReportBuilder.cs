using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Helpers
{
    /// <summary>Sub-type names for the linked-items report (one entry per sub-type id).</summary>
    public sealed class LinkedItemSubTypeInfo
    {
        public string Name { get; set; }
        public string TypeName { get; set; }
        public string CategoryName { get; set; }
    }

    /// <summary>One row of the "Item Counts by Section" report.</summary>
    public sealed class LinkedItemReportRow
    {
        public string ItemName { get; set; }
        public string CategoryName { get; set; }
        public string TypeName { get; set; }

        /// <summary>Combined rows: the member sub-type names ("A + B"). Unlinked rows: the sub-type's own linked item name, if any.</summary>
        public string LinkedWith { get; set; }

        public bool IsLinked { get; set; }
        /// <summary>Migration 116: units per TOP-LEVEL company section id (sub-groups roll up into their section).</summary>
        public IDictionary<int, int> BySection { get; } = new Dictionary<int, int>();

        /// <summary>Company custody (no unit) or a unit with no section (school-wide).</summary>
        public int NoSection { get; set; }
        public decimal TotalCost { get; set; }

        public int Total
        {
            get { return BySection.Values.Sum() + NoSection; }
        }

        public int CountFor(int sectionId)
        {
            int value;
            return BySection.TryGetValue(sectionId, out value) ? value : 0;
        }
    }

    /// <summary>
    /// Pure builder for the linked-items report (Allan, 2026-11-09: reports combine linked items by default, with a
    /// per-report option to show them unlinked). Combined: every linked sub-type's units roll up into one row named
    /// after the group's report name, split by section. Unlinked: one row per sub-type (linked ones still say which
    /// linked item they belong to).
    /// </summary>
    public static class LinkedItemReportBuilder
    {
        public const string NoSubTypeLabel = "No sub-type";

        public static IList<LinkedItemReportRow> Build(
            IEnumerable<SubTypeSectionCountVm> counts,
            IDictionary<int, LinkedItemSubTypeInfo> subTypes,
            IDictionary<int, AssetSubTypeLinkInfo> links,
            bool combine)
        {
            return Build(counts, subTypes, links, combine, null);
        }

        /// <summary>Migration 116: section columns come from the company's own sections (null catalog = by raw section id).</summary>
        public static IList<LinkedItemReportRow> Build(
            IEnumerable<SubTypeSectionCountVm> counts,
            IDictionary<int, LinkedItemSubTypeInfo> subTypes,
            IDictionary<int, AssetSubTypeLinkInfo> links,
            bool combine,
            SectionCatalog sections)
        {
            subTypes = subTypes ?? new Dictionary<int, LinkedItemSubTypeInfo>();
            links = links ?? new Dictionary<int, AssetSubTypeLinkInfo>();
            var rows = new Dictionary<string, LinkedItemReportRow>(StringComparer.Ordinal);
            var memberNames = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);

            foreach (var count in counts ?? Enumerable.Empty<SubTypeSectionCountVm>())
            {
                if (count == null || count.Count <= 0)
                {
                    continue;
                }

                LinkedItemSubTypeInfo info = null;
                AssetSubTypeLinkInfo link = null;
                if (count.AssetSubTypeId.HasValue)
                {
                    subTypes.TryGetValue(count.AssetSubTypeId.Value, out info);
                    links.TryGetValue(count.AssetSubTypeId.Value, out link);
                }

                var subTypeName = info == null
                    ? (count.AssetSubTypeId.HasValue ? "Sub-type #" + count.AssetSubTypeId.Value : NoSubTypeLabel)
                    : info.Name;
                var key = combine && link != null
                    ? "g" + link.GroupId
                    : (count.AssetSubTypeId.HasValue ? "s" + count.AssetSubTypeId.Value : "none");

                LinkedItemReportRow row;
                if (!rows.TryGetValue(key, out row))
                {
                    row = new LinkedItemReportRow
                    {
                        ItemName = combine && link != null ? link.ReportName : subTypeName,
                        CategoryName = info == null ? null : info.CategoryName,
                        TypeName = info == null ? null : info.TypeName,
                        IsLinked = link != null,
                        LinkedWith = !combine && link != null ? link.ReportName : null
                    };
                    rows[key] = row;
                    memberNames[key] = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                }

                if (combine && link != null)
                {
                    memberNames[key].Add(subTypeName);
                }

                AddToSection(row, count.SectionId, count.Count, sections);
                row.TotalCost += count.TotalCost;
            }

            foreach (var pair in rows)
            {
                if (pair.Value.IsLinked && combine)
                {
                    pair.Value.LinkedWith = string.Join(" + ", memberNames[pair.Key].ToArray());
                }
            }

            return rows.Values
                .OrderBy(x => x.ItemName == NoSubTypeLabel ? 1 : 0)
                .ThenBy(x => x.ItemName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void AddToSection(LinkedItemReportRow row, int? sectionId, int count, SectionCatalog sections)
        {
            int? key = sectionId;
            if (sectionId.HasValue && sections != null)
            {
                var top = sections.TopLevel(sectionId);
                key = top == null ? (int?)null : top.Id;
            }

            if (!key.HasValue)
            {
                row.NoSection += count;
                return;
            }

            int existing;
            row.BySection.TryGetValue(key.Value, out existing);
            row.BySection[key.Value] = existing + count;
        }
    }
}
