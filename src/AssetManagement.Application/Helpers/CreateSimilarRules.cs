using System;
using System.Collections.Generic;
using System.Linq;

namespace AssetManagement.Application.Helpers
{
    /// <summary>2026-11-13 (Allan, Create similar, design 5.6): batch limits and serial checks shared by the service and tests.</summary>
    public static class CreateSimilarRules
    {
        public const int MinQuantity = 1;
        public const int MaxQuantity = 100;
        public const string QuantityMessage = "You can create 1 to 100 similar assets at a time.";

        public static string NormalizeSerial(string serial)
        {
            return string.IsNullOrWhiteSpace(serial) ? null : serial.Trim();
        }

        public static bool IsValidQuantity(int quantity)
        {
            return quantity >= MinQuantity && quantity <= MaxQuantity;
        }

        /// <summary>Serials used on more than one row (trimmed, case-insensitive). Key = serial as first typed, value = 1-based row numbers.</summary>
        public static IList<KeyValuePair<string, IList<int>>> FindDuplicateSerials(IList<string> serials)
        {
            var groups = new Dictionary<string, KeyValuePair<string, IList<int>>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            for (var i = 0; i < (serials == null ? 0 : serials.Count); i++)
            {
                var serial = NormalizeSerial(serials[i]);
                if (serial == null)
                {
                    continue;
                }

                KeyValuePair<string, IList<int>> group;
                if (!groups.TryGetValue(serial, out group))
                {
                    group = new KeyValuePair<string, IList<int>>(serial, new List<int>());
                    groups[serial] = group;
                    order.Add(serial);
                }

                group.Value.Add(i + 1);
            }

            return order.Select(x => groups[x]).Where(x => x.Value.Count > 1).ToList();
        }

        public static string DuplicateSerialMessage(KeyValuePair<string, IList<int>> duplicate)
        {
            var rows = duplicate.Value;
            var list = rows.Count == 2
                ? rows[0] + " and " + rows[1]
                : string.Join(", ", rows.Take(rows.Count - 1)) + " and " + rows[rows.Count - 1];
            return "Rows " + list + " have the same serial " + duplicate.Key + ".";
        }
    }
}
