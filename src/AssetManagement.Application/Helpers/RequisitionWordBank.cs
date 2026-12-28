using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Word bank for the requisition item search. Staff type the word they know ("seat") and the search also finds
    /// catalog items named with related words ("Foldable chair", "Stool"). Plain code, no database table.
    /// Rules (the same rules live in Scripts/app/requisition-wizard.js, keep both in step):
    /// - Text is compared in lower case, apostrophes dropped, other punctuation read as spaces.
    /// - A word ending in "s" is read without it ("chairs" = "chair"), except words of 3 letters or fewer and words ending in "ss".
    /// - The normal name search still applies: an item whose name contains the typed text always matches.
    /// - A word-bank entry matches only whole words in the item name, so a short word like "ac" never matches "black".
    /// - Several typed words must all match (each one by name or by its word-bank entry).
    /// </summary>
    public static class RequisitionWordBank
    {
        private static readonly Dictionary<string, string[]> Entries = Build(new[]
        {
            // Seating
            new[] { "seat", "chair", "foldable chair", "folding chair", "stool", "bench", "armchair", "couch", "sofa", "seating" },
            new[] { "seating", "seat", "chair", "stool", "bench", "armchair", "couch", "sofa" },
            new[] { "chair", "seat", "seating", "armchair" },
            new[] { "stool", "seat" },
            new[] { "bench", "seat", "form" },
            new[] { "couch", "sofa", "settee" },
            new[] { "sofa", "couch", "settee" },
            new[] { "foldable", "folding", "folderable", "folderble", "collapsible" },
            new[] { "folding", "foldable", "folderable", "folderble", "collapsible" },
            // Desks and storage
            new[] { "desk", "table", "workstation" },
            new[] { "table", "desk" },
            new[] { "cupboard", "cabinet", "wardrobe", "locker", "shelf" },
            new[] { "cabinet", "cupboard", "locker", "filing cabinet" },
            new[] { "shelf", "bookshelf", "shelving", "rack" },
            new[] { "locker", "cupboard", "cabinet" },
            // Computers and IT
            new[] { "laptop", "notebook", "notebook computer", "chromebook", "macbook" },
            new[] { "notebook", "laptop" },
            new[] { "computer", "desktop", "laptop", "pc", "notebook", "workstation", "cpu" },
            new[] { "pc", "desktop", "computer", "cpu" },
            new[] { "desktop", "computer", "pc", "cpu", "system unit" },
            new[] { "monitor", "screen", "display" },
            new[] { "screen", "monitor", "display" },
            new[] { "display", "monitor", "screen" },
            new[] { "printer", "copier", "photocopier", "mfp" },
            new[] { "copier", "photocopier", "printer" },
            new[] { "photocopier", "copier", "printer" },
            new[] { "tablet", "ipad" },
            new[] { "ipad", "tablet" },
            new[] { "phone", "telephone", "mobile", "smartphone", "handset" },
            new[] { "telephone", "phone", "handset" },
            new[] { "mobile", "phone", "smartphone" },
            new[] { "router", "modem", "access point", "wifi" },
            new[] { "wifi", "router", "access point" },
            new[] { "ups", "power backup", "battery backup" },
            new[] { "cable", "cord", "wire", "extension", "power strip" },
            new[] { "extension", "extension cable", "power strip", "socket" },
            new[] { "projector", "beamer" },
            new[] { "speaker", "sound system", "pa system" },
            new[] { "camera", "cctv", "webcam" },
            // Boards and rooms
            new[] { "whiteboard", "white board", "board" },
            new[] { "board", "whiteboard", "white board", "chalkboard", "blackboard" },
            new[] { "ac", "air conditioner", "aircon" },
            new[] { "air conditioner", "ac", "aircon" },
            new[] { "fridge", "refrigerator", "freezer" },
            new[] { "refrigerator", "fridge" },
            new[] { "bin", "dustbin", "waste basket", "trash can" },
            new[] { "dustbin", "bin", "waste basket" },
            new[] { "bed", "bunk", "bunk bed" }
        });

        /// <summary>Every entry as [word, words it also finds...], for the page script.</summary>
        public static IList<string[]> EntriesForScript()
        {
            return Entries.Select(e => new[] { e.Key }.Concat(e.Value).ToArray()).ToList();
        }

        /// <summary>Lower case, apostrophes dropped, other punctuation as single spaces, trimmed.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            var lastSpace = true;
            foreach (var raw in text.ToLowerInvariant())
            {
                if (raw == '\'' || raw == '\u2018' || raw == '\u2019')
                {
                    continue;
                }

                if ((raw >= 'a' && raw <= 'z') || (raw >= '0' && raw <= '9'))
                {
                    sb.Append(raw);
                    lastSpace = false;
                }
                else if (!lastSpace)
                {
                    sb.Append(' ');
                    lastSpace = true;
                }
            }

            return sb.ToString().Trim();
        }

        /// <summary>"chairs" -> "chair", "benches" -> "bench"; short words and "-ss" words stay.</summary>
        public static string Singular(string word)
        {
            if (string.IsNullOrEmpty(word) || word.Length <= 3 || !word.EndsWith("s", StringComparison.Ordinal) || word.EndsWith("ss", StringComparison.Ordinal))
            {
                return word ?? string.Empty;
            }

            if (word.EndsWith("ches", StringComparison.Ordinal) || word.EndsWith("shes", StringComparison.Ordinal) || word.EndsWith("xes", StringComparison.Ordinal))
            {
                return word.Substring(0, word.Length - 2);
            }

            return word.Substring(0, word.Length - 1);
        }

        private static string[] Words(string text)
        {
            var n = Normalize(text);
            return n.Length == 0 ? new string[0] : n.Split(' ').Select(Singular).ToArray();
        }

        private static string Key(string text)
        {
            return string.Join(" ", Words(text));
        }

        /// <summary>The words a typed word or phrase also finds (empty when it has no entry).</summary>
        public static IList<string> RelatedWords(string typed)
        {
            string[] related;
            return Entries.TryGetValue(Key(typed), out related) ? related : new string[0];
        }

        private static bool ContainsWords(string[] nameWords, string[] phrase)
        {
            if (phrase.Length == 0 || phrase.Length > nameWords.Length)
            {
                return false;
            }

            for (var start = 0; start + phrase.Length <= nameWords.Length; start++)
            {
                var all = true;
                for (var i = 0; i < phrase.Length; i++)
                {
                    if (!string.Equals(nameWords[start + i], phrase[i], StringComparison.Ordinal))
                    {
                        all = false;
                        break;
                    }
                }

                if (all)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool RelatedHit(string typed, string[] nameWords)
        {
            return RelatedWords(typed).Any(r => ContainsWords(nameWords, Words(r)));
        }

        /// <summary>True when the name contains the typed text (the normal name search).</summary>
        public static bool IsDirectMatch(string query, string name)
        {
            var q = Normalize(query);
            return q.Length > 0 && Normalize(name).IndexOf(q, StringComparison.Ordinal) >= 0;
        }

        /// <summary>Normal name search combined with the word bank.</summary>
        public static bool Matches(string query, string name)
        {
            var q = Normalize(query);
            if (q.Length == 0)
            {
                return false;
            }

            var n = Normalize(name);
            if (n.IndexOf(q, StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            var nameWords = Words(name);
            if (RelatedHit(q, nameWords))
            {
                return true;
            }

            return q.Split(' ').All(t => n.IndexOf(t, StringComparison.Ordinal) >= 0
                || n.IndexOf(Singular(t), StringComparison.Ordinal) >= 0
                || RelatedHit(t, nameWords));
        }

        /// <summary>Items whose name matches; plain name hits first, then word-bank hits, each in input order.</summary>
        public static IList<T> Search<T>(string query, IEnumerable<T> items, Func<T, string> nameOf)
        {
            if (items == null || nameOf == null)
            {
                return new List<T>();
            }

            var list = items.ToList();
            var direct = list.Where(i => IsDirectMatch(query, nameOf(i))).ToList();
            var related = list.Where(i => !IsDirectMatch(query, nameOf(i)) && Matches(query, nameOf(i)));
            return direct.Concat(related).ToList();
        }

        private static Dictionary<string, string[]> Build(IEnumerable<string[]> rows)
        {
            var map = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                map[Key(row[0])] = row.Skip(1).ToArray();
            }

            return map;
        }
    }
}
