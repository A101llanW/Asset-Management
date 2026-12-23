using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// 2026-11-13 (Allan, tag-to-register phase 1): an asset tag is used once per company, for ever. A tag that belonged
    /// to a deleted (inactive), Retired or Disposed asset can never be given to another asset. One shared check for the
    /// full Create form, Edit (tag change), the import / random-tag fallback and the future quick-register, so the
    /// wording is the same everywhere and a SQL unique-index error is never shown.
    /// </summary>
    public static class AssetTagReuseRules
    {
        public enum Outcome
        {
            Available = 0,
            InUse = 1,
            Retired = 2,
            Alias = 3
        }

        public sealed class Result
        {
            public Outcome Outcome { get; set; }

            /// <summary>The asset that holds the tag (null when available or alias).</summary>
            public Asset Holder { get; set; }

            /// <summary>User-facing message, null when the tag is available.</summary>
            public string Message { get; set; }

            public bool IsAvailable
            {
                get { return Outcome == Outcome.Available; }
            }
        }

        /// <summary>Deleted (inactive), Retired or Disposed: the tag stays with that asset for ever.</summary>
        public static bool IsRetired(Asset asset)
        {
            return asset != null
                && (!asset.IsActive || asset.CurrentStatus == AssetStatus.Retired || asset.CurrentStatus == AssetStatus.Disposed);
        }

        public static string RetiredMessage(string tag, string visibleName)
        {
            return "Tag " + Clean(tag) + " belonged to a retired asset"
                + (string.IsNullOrWhiteSpace(visibleName) ? string.Empty : " (" + visibleName.Trim() + ")")
                + " and can't be reused. Use another label.";
        }

        public static string InUseMessage(string tag, string visibleName)
        {
            return "Tag " + Clean(tag) + " is already used by "
                + (string.IsNullOrWhiteSpace(visibleName) ? "another asset" : visibleName.Trim())
                + ". Use another label.";
        }

        /// <summary>Same wording as before (rel1013b rename tool aliases).</summary>
        public static string AliasMessage(string tag)
        {
            return "AssetTag '" + Clean(tag) + "' is an old tag that still points to a renamed asset. Choose another tag.";
        }

        /// <summary>Used when the database refused the save and the holder could not be read back.</summary>
        public static string UnknownHolderMessage(string tag)
        {
            return "Tag " + Clean(tag) + " already belongs to another asset (in use or retired) and can't be reused. Use another label.";
        }

        /// <summary>
        /// The shared check. <paramref name="holders"/> are ALL assets of the company with this tag (active or not);
        /// <paramref name="canSeeName"/> says whether the current user may see that asset (otherwise the name is hidden).
        /// An asset in use wins over a retired one; aliases are checked last.
        /// </summary>
        public static Result Check(string tag, int? ignoreAssetId, IEnumerable<Asset> holders, bool aliasExists, Func<Asset, bool> canSeeName)
        {
            var normalized = Clean(tag);
            var others = (holders ?? Enumerable.Empty<Asset>())
                .Where(x => x != null
                    && (!ignoreAssetId.HasValue || x.Id != ignoreAssetId.Value)
                    && string.Equals(Clean(x.AssetTag), normalized, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var inUse = others.FirstOrDefault(x => !IsRetired(x));
            if (inUse != null)
            {
                return new Result { Outcome = Outcome.InUse, Holder = inUse, Message = InUseMessage(normalized, VisibleName(inUse, canSeeName)) };
            }

            var retired = others.FirstOrDefault();
            if (retired != null)
            {
                return new Result { Outcome = Outcome.Retired, Holder = retired, Message = RetiredMessage(normalized, VisibleName(retired, canSeeName)) };
            }

            if (aliasExists)
            {
                return new Result { Outcome = Outcome.Alias, Message = AliasMessage(normalized) };
            }

            return new Result { Outcome = Outcome.Available };
        }

        /// <summary>
        /// True for SQL Server duplicate-key errors (2601 / 2627) on the Asset tag index (IX_Asset_Org_AssetTag, or the
        /// older global IX_AssetTag). Walks inner exceptions. Serial-number or other duplicates return false.
        /// </summary>
        public static bool IsAssetTagUniqueViolation(Exception exception)
        {
            for (var ex = exception; ex != null; ex = ex.InnerException)
            {
                var message = ex.Message ?? string.Empty;
                var sql = ex as Microsoft.Data.SqlClient.SqlException;
                var duplicate = (sql != null && (sql.Number == 2601 || sql.Number == 2627))
                    || message.IndexOf("duplicate key", StringComparison.OrdinalIgnoreCase) >= 0;
                if (duplicate
                    && (message.IndexOf("IX_Asset_Org_AssetTag", StringComparison.OrdinalIgnoreCase) >= 0
                        || message.IndexOf("'IX_AssetTag'", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }
            }

            return false;
        }

        private static string VisibleName(Asset asset, Func<Asset, bool> canSeeName)
        {
            if (asset == null || canSeeName == null)
            {
                return null;
            }

            try
            {
                return canSeeName(asset) ? asset.AssetName : null;
            }
            catch (Exception)
            {
                return null; // never leak a name because a scope check failed
            }
        }

        private static string Clean(string tag)
        {
            return (tag ?? string.Empty).Trim().ToUpperInvariant();
        }
    }
}
