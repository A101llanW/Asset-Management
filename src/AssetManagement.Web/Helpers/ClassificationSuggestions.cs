using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Web.Helpers
{
    /// <summary>One type-ahead suggestion for the Category / Type / Sub-type pickers, with its parents so the page can auto-fill them.</summary>
    public class ClassificationSuggestion
    {
        public int Id { get; set; }

        public string Name { get; set; }

        /// <summary>category, type or subtype.</summary>
        public string Level { get; set; }

        public int? CategoryId { get; set; }

        public string CategoryName { get; set; }

        public int? TypeId { get; set; }

        public string TypeName { get; set; }
    }

    /// <summary>
    /// 2026-11-12: server-side suggestions for the cascading Category &gt; Type &gt; Sub-type type-ahead on Bulk Label Print.
    /// Company-scoped: built from <see cref="LabelPrintSupport.BuildClassificationCatalog(int?, IEnumerable{AssetCategory}, IEnumerable{AssetType}, IEnumerable{AssetSubType})"/>
    /// with the caller's organization id, and an unknown organization returns nothing. Active rows only, and a child is offered
    /// only under an active parent. A chosen category limits types and sub-types; a chosen type limits sub-types.
    /// Matching is case-insensitive "contains"; names that start with the text come first, then A-Z.
    /// </summary>
    /// <summary>Selected Category / Type / Sub-type with display names (Asset register "What" boxes).</summary>
    public class ClassificationSelection
    {
        public int? CategoryId { get; set; }

        public string CategoryName { get; set; }

        public int? AssetTypeId { get; set; }

        public string AssetTypeName { get; set; }

        public int? TypeCategoryId { get; set; }

        public int? AssetSubTypeId { get; set; }

        public string AssetSubTypeName { get; set; }

        public int? SubTypeTypeId { get; set; }
    }

    public static class ClassificationSuggestions
    {
        public const string LevelCategory = "category";
        public const string LevelType = "type";
        public const string LevelSubType = "subtype";
        public const int DefaultTake = 20;
        public const int MaxTake = 50;
        public const int MaxQueryLength = 100;

        public static string NormalizeLevel(string level)
        {
            var value = (level ?? string.Empty).Trim().ToLowerInvariant().Replace("-", string.Empty).Replace("_", string.Empty);
            switch (value)
            {
                case LevelCategory:
                    return LevelCategory;
                case LevelType:
                case "assettype":
                    return LevelType;
                case LevelSubType:
                case "assetsubtype":
                    return LevelSubType;
                default:
                    return null;
            }
        }

        /// <summary>
        /// 2026-11-12 15:28 EAT (Allan): names for the Asset register "What" boxes (Category / Type / Sub-type) when the URL
        /// carries CategoryId / AssetTypeId / AssetSubTypeId. Current company's active rows only (nothing when the company
        /// is unknown), so a foreign or inactive id shows no name; the list itself stays company-scoped by the query.
        /// </summary>
        public static ClassificationSelection ResolveSelection(
            int? organizationId,
            IEnumerable<AssetCategory> categories,
            IEnumerable<AssetType> types,
            IEnumerable<AssetSubType> subTypes,
            int? categoryId,
            int? assetTypeId,
            int? assetSubTypeId)
        {
            var selection = new ClassificationSelection();
            if (!organizationId.HasValue || organizationId.Value <= 0 || (!categoryId.HasValue && !assetTypeId.HasValue && !assetSubTypeId.HasValue))
            {
                return selection;
            }

            var catalog = LabelPrintSupport.BuildClassificationCatalog(organizationId, categories, types, subTypes);
            var category = categoryId.HasValue ? catalog.Categories.FirstOrDefault(x => x.Id == categoryId.Value) : null;
            var type = assetTypeId.HasValue ? catalog.Types.FirstOrDefault(x => x.Id == assetTypeId.Value) : null;
            var subType = assetSubTypeId.HasValue ? catalog.SubTypes.FirstOrDefault(x => x.Id == assetSubTypeId.Value) : null;
            if (category != null)
            {
                selection.CategoryId = category.Id;
                selection.CategoryName = category.Name;
            }

            if (type != null)
            {
                selection.AssetTypeId = type.Id;
                selection.AssetTypeName = type.Name;
                selection.TypeCategoryId = type.ParentId;
            }

            if (subType != null)
            {
                selection.AssetSubTypeId = subType.Id;
                selection.AssetSubTypeName = subType.Name;
                selection.SubTypeTypeId = subType.ParentId;
            }

            return selection;
        }

        public static int NormalizeTake(int? take)
        {
            return Math.Min(Math.Max(take ?? DefaultTake, 1), MaxTake);
        }

        public static IList<ClassificationSuggestion> Build(
            int? organizationId,
            IEnumerable<AssetCategory> categories,
            IEnumerable<AssetType> types,
            IEnumerable<AssetSubType> subTypes,
            string level,
            string query,
            int? categoryId,
            int? assetTypeId,
            int? take)
        {
            var result = new List<ClassificationSuggestion>();
            var normalizedLevel = NormalizeLevel(level);
            if (!organizationId.HasValue || organizationId.Value <= 0 || normalizedLevel == null)
            {
                return result;
            }

            var catalog = LabelPrintSupport.BuildClassificationCatalog(organizationId, categories, types, subTypes);
            var categoryById = catalog.Categories.ToDictionary(x => x.Id);
            var typeById = catalog.Types.ToDictionary(x => x.Id);
            var text = (query ?? string.Empty).Trim();
            if (text.Length > MaxQueryLength)
            {
                text = text.Substring(0, MaxQueryLength);
            }

            var catFilter = categoryId.HasValue && categoryId.Value > 0 ? categoryId : null;
            var typeFilter = assetTypeId.HasValue && assetTypeId.Value > 0 ? assetTypeId : null;

            IEnumerable<ClassificationSuggestion> items;
            if (normalizedLevel == LevelCategory)
            {
                items = catalog.Categories.Select(c => new ClassificationSuggestion
                {
                    Id = c.Id,
                    Name = c.Name,
                    Level = LevelCategory,
                    CategoryId = c.Id,
                    CategoryName = c.Name
                });
            }
            else if (normalizedLevel == LevelType)
            {
                items = catalog.Types
                    .Where(t => !catFilter.HasValue || t.ParentId == catFilter.Value)
                    .Select(t =>
                    {
                        ClassificationOption cat;
                        categoryById.TryGetValue(t.ParentId ?? 0, out cat);
                        return new ClassificationSuggestion
                        {
                            Id = t.Id,
                            Name = t.Name,
                            Level = LevelType,
                            CategoryId = t.ParentId,
                            CategoryName = cat == null ? null : cat.Name,
                            TypeId = t.Id,
                            TypeName = t.Name
                        };
                    });
            }
            else
            {
                items = catalog.SubTypes
                    .Select(s =>
                    {
                        ClassificationOption type;
                        typeById.TryGetValue(s.ParentId ?? 0, out type);
                        ClassificationOption cat = null;
                        if (type != null)
                        {
                            categoryById.TryGetValue(type.ParentId ?? 0, out cat);
                        }

                        return new ClassificationSuggestion
                        {
                            Id = s.Id,
                            Name = s.Name,
                            Level = LevelSubType,
                            CategoryId = type == null ? null : type.ParentId,
                            CategoryName = cat == null ? null : cat.Name,
                            TypeId = s.ParentId,
                            TypeName = type == null ? null : type.Name
                        };
                    })
                    .Where(s => (!typeFilter.HasValue || s.TypeId == typeFilter.Value)
                        && (!catFilter.HasValue || s.CategoryId == catFilter.Value));
            }

            if (text.Length > 0)
            {
                items = items.Where(x => (x.Name ?? string.Empty).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            return items
                .OrderBy(x => text.Length > 0 && (x.Name ?? string.Empty).StartsWith(text, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Id)
                .Take(NormalizeTake(take))
                .ToList();
        }
    }
}
