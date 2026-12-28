using System;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Replace a lost or damaged tag with a free tag from the company's Spare Tags room.
    /// No schema change: the old tag stays as an AssetTagAlias (migration 103) and the batch Status is TagReplace
    /// so the Settings rename Undo never touches a replace.
    /// </summary>
    public static class AssetTagReplaceRules
    {
        public const string SpareRoomName = "Spare Tags";
        public const string BatchStatus = "TagReplace";
        public const string ConcurrentSpareMessage = "That spare tag was just used by someone else";
        public const int MaxNoteLength = 300;

        public const string ReasonFellOff = "Tag fell off";
        public const string ReasonDamaged = "Tag damaged or unreadable";
        public const string ReasonLost = "Tag lost";
        public const string ReasonOther = "Other";

        public static readonly string[] Reasons =
        {
            ReasonFellOff,
            ReasonDamaged,
            ReasonLost,
            ReasonOther
        };

        public static bool IsKnownReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return false;
            }

            var trimmed = reason.Trim();
            for (var i = 0; i < Reasons.Length; i++)
            {
                if (string.Equals(Reasons[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static string NormalizeReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return null;
            }

            var trimmed = reason.Trim();
            for (var i = 0; i < Reasons.Length; i++)
            {
                if (string.Equals(Reasons[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return Reasons[i];
                }
            }

            return null;
        }

        public static string ValidateReason(string reason, string note)
        {
            var normalized = NormalizeReason(reason);
            if (normalized == null)
            {
                return "Choose a reason for replacing the tag.";
            }

            if (string.Equals(normalized, ReasonOther, StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(note))
                {
                    return "Add a short note when the reason is Other.";
                }

                if (note.Trim().Length > MaxNoteLength)
                {
                    return "The note can be at most " + MaxNoteLength + " characters.";
                }
            }
            else if (!string.IsNullOrWhiteSpace(note) && note.Trim().Length > MaxNoteLength)
            {
                return "The note can be at most " + MaxNoteLength + " characters.";
            }

            return null;
        }

        public static bool CurrentTagMatches(string typed, string current)
        {
            return string.Equals(
                (typed ?? string.Empty).Trim(),
                (current ?? string.Empty).Trim(),
                StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSpareRoomName(string name)
        {
            return string.Equals((name ?? string.Empty).Trim(), SpareRoomName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Archived spare tag: spare-USED-id, truncated to the 60-character tag column.</summary>
        public static string ArchivedSpareTag(string spareTag, int spareAssetId)
        {
            var suffix = "-USED-" + spareAssetId.ToString();
            var tag = (spareTag ?? string.Empty).Trim();
            var max = 60 - suffix.Length;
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

        public static string FormatReasonForAudit(string reason, string note)
        {
            var normalized = NormalizeReason(reason) ?? (reason ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(note))
            {
                return normalized;
            }

            return normalized + ": " + note.Trim();
        }
    }
}
