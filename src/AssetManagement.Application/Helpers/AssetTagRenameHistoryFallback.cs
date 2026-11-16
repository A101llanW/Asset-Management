using System;
using System.Collections.Generic;
using AssetManagement.Application.Contracts;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Q1 seam for "new assets use their own room's code" (feature/room-code-tags).
    /// Recommended answer C (not yet confirmed by Allan): when a room/class has no stored
    /// Department.AssetTagPrefix, use the prefix from that room's latest applied rename batch.
    ///
    /// Adjust later without rewriting add paths:
    /// - Q1 A (Tag initials / data only, no runtime guess): set UseRenameHistoryFallback to false
    ///   (tenant setting AssetTag.Prefix.UseRenameHistoryFallback=false, or leave the lookup unpopulated).
    /// - Q1 B (runtime lookup only, no data change): keep this fallback on; do not run the backfill
    ///   script and turn off AssetTagRenameRoomPrefixSaver (AssetTag.Rename.SaveRoomPrefix=false).
    /// - Q1 C (default here): fallback on, rename tool saves a unique prefix onto an empty room,
    ///   and the staged backfill script may be run later with explicit approval.
    /// </summary>
    public static class AssetTagRenameHistoryFallback
    {
        public const string SettingKey = "AssetTag.Prefix.UseRenameHistoryFallback";
        public const bool DefaultEnabled = true;
        public const string Source = "Rename history fallback";

        public static bool IsEnabled(IDictionary<string, string> settings)
        {
            if (settings == null)
            {
                return DefaultEnabled;
            }

            string value;
            bool parsed;
            if (settings.TryGetValue(SettingKey, out value) && value != null && bool.TryParse(value.Trim(), out parsed))
            {
                return parsed;
            }

            return DefaultEnabled;
        }

        /// <summary>Attaches the per-room history map when the fallback is enabled. Safe to call with a null store or map.</summary>
        public static void ApplyToOptions(AssetTagPrefixResolver.Options options, IDictionary<string, string> settings, IDictionary<int, string> prefixes)
        {
            if (options == null)
            {
                return;
            }

            options.UseRenameHistoryFallback = IsEnabled(settings);
            options.RenameHistoryPrefixes = options.UseRenameHistoryFallback ? prefixes : null;
        }

        public static IDictionary<int, string> Load(IAssetTagRenameStore store, int organizationId)
        {
            if (store == null)
            {
                return null;
            }

            return store.GetLatestAppliedRoomPrefixes(organizationId);
        }
    }
}
