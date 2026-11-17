using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Year ordering and the report section filter helper. Since migration 116 sections are company-managed
    /// (<see cref="SectionCatalog"/>); nothing here names a section.
    /// </summary>
    public static class DepartmentSectionHelper
    {
        private static readonly Regex YearCodeRegex = new Regex(
            @"^G(\d{1,2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>The Year number in a G## code (G00 = 0, G05 = 5); null for any other code.</summary>
        public static int? ParseGradeNumber(string code)
        {
            var match = YearCodeRegex.Match((code ?? string.Empty).Trim());
            return match.Success
                ? (int?)int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
                : null;
        }

        /// <summary>Explicit sort number, else the number in the G## code, else last (int.MaxValue).</summary>
        public static int EffectiveSortNumber(int? sortOrder, string code)
        {
            if (sortOrder.HasValue)
            {
                return sortOrder.Value;
            }

            var parsed = ParseGradeNumber(code);
            return parsed.HasValue ? parsed.Value : int.MaxValue;
        }

        /// <summary>
        /// Report Section filter: the department ids a report should use. With explicit ids ticked, only those that are in the
        /// Section; with none ticked, every department of the Section. Empty result = the single sentinel id -1 (no department has
        /// Id -1), because an empty id list means "all departments" to every report builder.
        /// </summary>
        public static List<int> IntersectForReport(IEnumerable<int> sectionDepartmentIds, IList<int> requestedIds)
        {
            var inSection = (sectionDepartmentIds ?? new int[0]).Distinct().ToList();
            var effective = requestedIds != null && requestedIds.Count > 0
                ? requestedIds.Where(inSection.Contains).Distinct().ToList()
                : inSection;
            if (effective.Count == 0)
            {
                effective = new List<int> { -1 };
            }

            return effective;
        }
    }
}
