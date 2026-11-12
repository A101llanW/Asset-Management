using System;
using System.Collections.Generic;
using System.Linq;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Migration 114 (linked items, Allan 2026-11-09): read-only "N available as linked item X in Section" hints for
    /// requisition lines, shared by the requisition details page and the create form. Nothing is moved or reserved.
    /// </summary>
    public static class LinkedStockHintRules
    {
        public const string InformationNote = "For information only: these units are of a linked sub-type (same item, another name). Nothing is moved.";

        /// <summary>
        /// Details page: one list for the requisition. Each distinct sub-type is asked once; with more than one line the
        /// hint is prefixed by the first line's label ("Chair: ...").
        /// </summary>
        public static IList<string> ForLines(IList<KeyValuePair<int?, string>> lines, Func<int, IEnumerable<string>> getHints)
        {
            var result = new List<string>();
            if (lines == null || getHints == null)
            {
                return result;
            }

            var multipleLines = lines.Count > 1;
            var seen = new HashSet<int>();
            foreach (var line in lines)
            {
                if (!line.Key.HasValue || line.Key.Value <= 0 || !seen.Add(line.Key.Value))
                {
                    continue;
                }

                var prefix = multipleLines && !string.IsNullOrWhiteSpace(line.Value) ? line.Value.Trim() + ": " : string.Empty;
                foreach (var hint in getHints(line.Key.Value) ?? Enumerable.Empty<string>())
                {
                    if (!string.IsNullOrWhiteSpace(hint))
                    {
                        result.Add(prefix + hint);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Create form: hints per line index (no prefix, the hint sits under its own line). Each distinct sub-type is
        /// asked once; lines without a sub-type or without hints are left out.
        /// </summary>
        public static IDictionary<int, IList<string>> PerLine(IList<int?> lineSubTypeIds, Func<int, IEnumerable<string>> getHints)
        {
            var result = new Dictionary<int, IList<string>>();
            if (lineSubTypeIds == null || getHints == null)
            {
                return result;
            }

            var cache = new Dictionary<int, IList<string>>();
            for (var i = 0; i < lineSubTypeIds.Count; i++)
            {
                var id = lineSubTypeIds[i];
                if (!id.HasValue || id.Value <= 0)
                {
                    continue;
                }

                IList<string> hints;
                if (!cache.TryGetValue(id.Value, out hints))
                {
                    hints = (getHints(id.Value) ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                    cache[id.Value] = hints;
                }

                if (hints.Count > 0)
                {
                    result[i] = hints;
                }
            }

            return result;
        }
    }
}
