using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services
{
    /// <summary>
    /// "Item Counts by Section" (linked items, migration 114): units per sub-type in each company section /
    /// school-wide or company custody. Linked sub-types are one row by default (request.CombineLinked = false lists them separately,
    /// each row naming the linked item it belongs to). Same tenant + department scope as the asset register.
    /// </summary>
    public partial class ReportService
    {
        public const string LinkedItemsReportKey = "linked-items";

        private ReportBuildContext BuildLinkedItemsContext(ReportExportRequestVm request)
        {
            var filter = new AssetFilterVm
            {
                DepartmentIds = request.DepartmentIds,
                CategoryIds = request.CategoryIds,
                Status = request.Status
            };

            var combine = AssetSubTypeLinkRules.ShouldCombine(request.CombineLinked);
            var counts = _assetQueryService.GetSubTypeSectionCounts(filter) ?? new List<SubTypeSectionCountVm>();
            var links = _linkService != null && _linkService.IsAvailable
                ? _linkService.GetMemberMap()
                : new Dictionary<int, AssetSubTypeLinkInfo>();
            // Migration 116: one column per top-level company section (sub-groups roll up), then school-wide / custody.
            var catalog = OrganizationSectionService.LoadCatalog(_unitOfWork);
            var columns = catalog.Ordered(false).Where(x => !x.ParentSectionId.HasValue || catalog.Get(x.ParentSectionId) == null).ToList();
            var rows = LinkedItemReportBuilder.Build(counts, LoadSubTypeInfo(counts), links, combine, catalog);

            var headers = new List<string> { "Item", "Category", "Type", combine ? "Linked sub-types" : "Linked item" };
            headers.AddRange(columns.Select(x => x.Name));
            headers.AddRange(new[] { columns.Count == 0 ? "Units" : "School-wide / custody", "Total", "Cost" });
            var csvHeader = new List<string> { "Item", "Category", "Type", combine ? "LinkedSubTypes" : "LinkedItem" };
            csvHeader.AddRange(columns.Select(x => x.Name));
            csvHeader.AddRange(new[] { columns.Count == 0 ? "Units" : "SchoolWideOrCustody", "Total", "AcquisitionCost" });
            var csvRows = new List<string[]> { csvHeader.ToArray() };
            var displayRows = new List<IList<string>>();
            foreach (var row in rows)
            {
                var values = new List<string>
                {
                    row.ItemName ?? string.Empty,
                    row.CategoryName ?? string.Empty,
                    row.TypeName ?? string.Empty,
                    row.LinkedWith ?? string.Empty
                };
                values.AddRange(columns.Select(x => row.CountFor(x.Id).ToString()));
                values.Add(row.NoSection.ToString());
                values.Add(row.Total.ToString());
                values.Add(CurrencyFormatter.Format(row.TotalCost));
                csvRows.Add(values.ToArray());
                displayRows.Add(values.ToArray());
            }

            var linkedRows = rows.Count(x => x.IsLinked);
            return new ReportBuildContext
            {
                Title = "Item Counts by Section",
                Subtitle = combine
                    ? "Units per item by school section; linked items counted together"
                    : "Units per sub-type by school section; linked items listed separately",
                ThemeColor = "#0b7285",
                ReportCode = "AM-RPT-ITEMS",
                FileStem = LinkedItemsReportKey,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = links.Count == 0
                    ? "No linked items are set up (Settings > Linked items)."
                    : "Linked items are set up on Settings > Linked items. Section comes from each unit; a unit with no section or no unit = school-wide / custody.",
                Headers = headers,
                Rows = displayRows,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Rows", Value = rows.Count.ToString() },
                    new ReportStatCard { Label = "Units", Value = rows.Sum(x => x.Total).ToString() },
                    new ReportStatCard { Label = combine ? "Linked items" : "Linked sub-types", Value = linkedRows.ToString() },
                    new ReportStatCard { Label = "Value", Value = CurrencyFormatter.Format(rows.Sum(x => x.TotalCost)) }
                }
            };
        }

        private IDictionary<int, LinkedItemSubTypeInfo> LoadSubTypeInfo(IEnumerable<SubTypeSectionCountVm> counts)
        {
            var result = new Dictionary<int, LinkedItemSubTypeInfo>();
            var ids = counts.Where(x => x != null && x.AssetSubTypeId.HasValue).Select(x => x.AssetSubTypeId.Value).Distinct().ToList();
            if (ids.Count == 0)
            {
                return result;
            }

            var subTypes = _unitOfWork.Repository<AssetSubType>().Find(x => ids.Contains(x.Id)).ToList();
            var typeIds = subTypes.Select(x => x.AssetTypeId).Distinct().ToList();
            var types = typeIds.Count == 0
                ? new List<AssetType>()
                : _unitOfWork.Repository<AssetType>().Find(x => typeIds.Contains(x.Id)).ToList();
            var categoryIds = types.Select(x => x.AssetCategoryId).Distinct().ToList();
            var categories = categoryIds.Count == 0
                ? new List<AssetCategory>()
                : _unitOfWork.Repository<AssetCategory>().Find(x => categoryIds.Contains(x.Id)).ToList();
            var typeById = types.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
            var categoryById = categories.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());

            foreach (var subType in subTypes)
            {
                AssetType type;
                typeById.TryGetValue(subType.AssetTypeId, out type);
                AssetCategory category = null;
                if (type != null)
                {
                    categoryById.TryGetValue(type.AssetCategoryId, out category);
                }

                result[subType.Id] = new LinkedItemSubTypeInfo
                {
                    Name = subType.Name,
                    TypeName = type == null ? null : type.Name,
                    CategoryName = category == null ? null : category.Name
                };
            }

            return result;
        }
    }
}
