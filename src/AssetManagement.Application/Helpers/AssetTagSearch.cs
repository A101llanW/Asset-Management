using System;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Asset tag search ignores hyphens (Allan, 2026-11-12 14:10 EAT): "ACADEMEXAMINAT154" finds ACADEM-EXAMINAT-154 and a
    /// partial such as "EXAMINAT15" finds it too; a typed hyphen still works (it is stripped the same way, and the old
    /// LIKE on the stored tag stays in place). SQL side: <see cref="SqlPredicate"/> compares REPLACE(tag, '-', '') with the
    /// hyphen-stripped term (<see cref="BuildCompactPattern"/>), inside the caller's tenant / scope WHERE clause.
    /// With fewer than <see cref="MinContainsLength"/> characters the stripped term is a prefix match (like the other
    /// search fields), so a one- or two-letter search does not pull in every tag that merely contains those letters.
    /// </summary>
    public static class AssetTagSearch
    {
        public const string ParameterName = "@SearchTagCompact";
        public const int MinContainsLength = 3;
        public const int MaxTermLength = 200;

        /// <summary>The term without hyphens and surrounding spaces; null when nothing is left.</summary>
        public static string CompactTerm(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return null;
            }

            var compact = term.Trim().Replace("-", string.Empty).Trim();
            if (compact.Length > MaxTermLength)
            {
                compact = compact.Substring(0, MaxTermLength);
            }

            return compact.Length == 0 ? null : compact;
        }

        /// <summary>LIKE pattern for <see cref="SqlPredicate"/>: "%TERM%" (3+ characters) or "TE%"; wildcards escaped.</summary>
        public static string BuildCompactPattern(string term)
        {
            var compact = CompactTerm(term);
            if (compact == null)
            {
                return null;
            }

            var escaped = EscapeLike(compact);
            return compact.Length >= MinContainsLength ? "%" + escaped + "%" : escaped + "%";
        }

        /// <summary>SQL: REPLACE(column, N'-', N'') LIKE @SearchTagCompact (column is a trusted, fixed column name).</summary>
        public static string SqlPredicate(string column)
        {
            return "REPLACE(" + column + ", N'-', N'') LIKE " + ParameterName;
        }

        /// <summary>Same rule for lists filtered in memory (Claims, Incidents, Maintenance).</summary>
        public static bool Matches(string tag, string term)
        {
            var compact = CompactTerm(term);
            if (compact == null || string.IsNullOrEmpty(tag))
            {
                return false;
            }

            var stored = tag.Replace("-", string.Empty);
            return compact.Length >= MinContainsLength
                ? stored.IndexOf(compact, StringComparison.OrdinalIgnoreCase) >= 0
                : stored.StartsWith(compact, StringComparison.OrdinalIgnoreCase);
        }

        private static string EscapeLike(string value)
        {
            return value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
        }
    }
}
