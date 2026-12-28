using System;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Retire an asset and free its current tag. The stored tag is parked as TAG~R{assetId};
    /// the original tag is kept in AssetTagHistory (migration 118). Old-way Retired / Disposed / deleted
    /// assets still hold their original tag, so the 13 Nov reuse refusal stays in force for those rows.
    /// </summary>
    public static class AssetTagRetireRules
    {
        public const string Permission = "Assets.RetireTag";
        public const string EventRetired = "Retired";
        public const string EventReplaced = "Replaced";
        public const int MaxNoteLength = 300;
        public const int TagMaxLength = 60;

        public const string ReasonScrapped = "Scrapped";
        public const string ReasonDamaged = "Damaged";
        public const string ReasonStolen = "Stolen";
        public const string ReasonLost = "Lost";
        public const string ReasonDuplicate = "Duplicate";
        public const string ReasonOther = "Other";

        public static readonly string[] ReasonCodes =
        {
            ReasonScrapped,
            ReasonDamaged,
            ReasonStolen,
            ReasonLost,
            ReasonDuplicate,
            ReasonOther
        };

        public static string ReasonLabel(string code)
        {
            var normalized = NormalizeReason(code);
            if (normalized == ReasonScrapped)
            {
                return "Scrapped / written off";
            }

            if (normalized == ReasonDamaged)
            {
                return "Damaged beyond repair";
            }

            if (normalized == ReasonStolen)
            {
                return "Stolen";
            }

            if (normalized == ReasonLost)
            {
                return "Lost";
            }

            if (normalized == ReasonDuplicate)
            {
                return "Duplicate record";
            }

            if (normalized == ReasonOther)
            {
                return "Other";
            }

            return code;
        }

        public static string NormalizeReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return null;
            }

            var trimmed = reason.Trim();
            if (string.Equals(trimmed, ReasonScrapped, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Scrapped / written off", StringComparison.OrdinalIgnoreCase))
            {
                return ReasonScrapped;
            }

            if (string.Equals(trimmed, ReasonDamaged, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Damaged beyond repair", StringComparison.OrdinalIgnoreCase))
            {
                return ReasonDamaged;
            }

            if (string.Equals(trimmed, ReasonStolen, StringComparison.OrdinalIgnoreCase))
            {
                return ReasonStolen;
            }

            if (string.Equals(trimmed, ReasonLost, StringComparison.OrdinalIgnoreCase))
            {
                return ReasonLost;
            }

            if (string.Equals(trimmed, ReasonDuplicate, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Duplicate record", StringComparison.OrdinalIgnoreCase))
            {
                return ReasonDuplicate;
            }

            if (string.Equals(trimmed, ReasonOther, StringComparison.OrdinalIgnoreCase))
            {
                return ReasonOther;
            }

            return null;
        }

        public static string Validate(string reason, string note, bool confirmed)
        {
            if (!confirmed)
            {
                return "Tick the confirm box to retire this asset and free its tag.";
            }

            var normalized = NormalizeReason(reason);
            if (normalized == null)
            {
                return "Choose a reason for retiring this asset.";
            }

            if (string.Equals(normalized, ReasonOther, StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(note))
                {
                    return "Add a short note when the reason is Other.";
                }
            }

            if (!string.IsNullOrWhiteSpace(note) && note.Trim().Length > MaxNoteLength)
            {
                return "The note can be at most " + MaxNoteLength + " characters.";
            }

            return null;
        }

        public static string ParkedTag(string originalTag, int assetId)
        {
            var suffix = "~R" + assetId.ToString();
            var tag = (originalTag ?? string.Empty).Trim();
            var max = TagMaxLength - suffix.Length;
            if (max < 1)
            {
                max = 1;
            }

            if (tag.Length > max)
            {
                tag = tag.Substring(0, max);
            }

            return tag + suffix;
        }

        public static bool IsParkedTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                return false;
            }

            var value = tag.Trim();
            var marker = value.LastIndexOf("~R", StringComparison.Ordinal);
            if (marker <= 0 || marker + 2 >= value.Length)
            {
                return false;
            }

            for (var i = marker + 2; i < value.Length; i++)
            {
                if (!char.IsDigit(value[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
