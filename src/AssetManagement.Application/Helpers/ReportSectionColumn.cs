using System.Collections.Generic;
using System.Linq;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Helpers
{
    /// <summary>QA S1.10 + migration 116: the Section column (company section label) in asset register exports.</summary>
    public static class ReportSectionColumn
    {
        public const string Header = "Section";

        /// <summary>Department id -> section label (the unit's own section, else its nearest ancestor's); none = not listed.</summary>
        public static IDictionary<int, string> LoadSections(IEnumerable<Department> departments, SectionCatalog sections)
        {
            var list = (departments ?? Enumerable.Empty<Department>()).Where(x => x != null).GroupBy(x => x.Id).Select(g => g.First()).ToList();
            var byId = list.ToDictionary(x => x.Id);
            var result = new Dictionary<int, string>();
            if (sections == null || !sections.HasActiveSections)
            {
                return result;
            }

            foreach (var unit in list)
            {
                var sectionId = SectionCatalog.EffectiveSectionId(unit, id =>
                {
                    Department parent;
                    return byId.TryGetValue(id, out parent) ? parent : null;
                });
                var label = sections.Label(sectionId);
                if (label != null)
                {
                    result[unit.Id] = label;
                }
            }

            return result;
        }

        /// <summary>The section label; blank when the asset has no unit or the unit has no section.</summary>
        public static string Label(int? departmentId, IDictionary<int, string> sections)
        {
            string label;
            if (!departmentId.HasValue || sections == null || !sections.TryGetValue(departmentId.Value, out label))
            {
                return string.Empty;
            }

            return label;
        }
    }
}
