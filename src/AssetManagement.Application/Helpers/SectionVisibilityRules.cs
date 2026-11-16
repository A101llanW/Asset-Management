using System;
using System.Collections.Generic;
using System.Linq;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Migration 116: which sections a person sees in full. Only an active section's head (with "head sees all" on) or
    /// deputy (with "deputy sees all" on); a top-level section includes its sub-groups. Off = normal department scope only.
    /// </summary>
    public static class SectionVisibilityRules
    {
        public static IList<int> VisibleSectionIds(SectionCatalog catalog, string userId)
        {
            var result = new List<int>();
            if (catalog == null || string.IsNullOrWhiteSpace(userId))
            {
                return result;
            }

            var id = userId.Trim();
            // Allan 2026-11-16: only top-level sections carry head / deputy visibility; a sub-group's own values are ignored.
            foreach (var section in catalog.All.Where(x => x.IsActive && !x.ParentSectionId.HasValue))
            {
                var sees = (section.HeadSeesAllAssets && string.Equals((section.HeadUserId ?? string.Empty).Trim(), id, StringComparison.OrdinalIgnoreCase))
                    || (section.DeputySeesAllAssets && string.Equals((section.DeputyHeadUserId ?? string.Empty).Trim(), id, StringComparison.OrdinalIgnoreCase));
                if (sees)
                {
                    result.AddRange(catalog.ExpandIds(section.Id).Where(x => catalog.Get(x) != null && catalog.Get(x).IsActive));
                }
            }

            return result.Distinct().ToList();
        }
    }
}
