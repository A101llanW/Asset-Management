using AssetManagement.Application.ViewModels;

namespace AssetManagement.Web.Helpers
{
    /// <summary>
    /// 2026-11-12 16:11 EAT (Allan): the Asset register empty state. "No assets match these filters" + Clear filters when the
    /// user's own search / filters hide everything; "No assets yet" only when nothing is filtered (the company, within the
    /// user's scope, has no assets). Scope lists set by the server (DepartmentIds / CategoryIds / OrganizationWide) are not
    /// user filters and do not count.
    /// </summary>
    public static class AssetListEmptyState
    {
        public const string NoMatchTitle = "No assets match these filters";
        public const string NoMatchText = "Nothing in the register matches the current search and filters.";
        public const string NoAssetsTitle = "No assets yet";
        public const string NoAssetsText = "Start by creating your first asset record, then use the asset profile to assign it, transfer it, or track maintenance.";

        public static bool HasActiveFilter(AssetFilterVm filter, string search)
        {
            if (!string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            if (filter == null)
            {
                return false;
            }

            return !string.IsNullOrWhiteSpace(filter.Search)
                || filter.DepartmentId.HasValue
                || filter.SubDepartmentId.HasValue
                || filter.FilterRoomId.HasValue
                || filter.UnitFilterRejected
                || filter.Section.HasValue
                || filter.CategoryId.HasValue
                || filter.AssetTypeId.HasValue
                || filter.AssetSubTypeId.HasValue
                || filter.SupplierId.HasValue
                || filter.PurchaseRecordId.HasValue
                || filter.Status.HasValue
                || !string.IsNullOrWhiteSpace(filter.CustodianUserId)
                || filter.UnassignedOnly
                || filter.MissingSubTypeOnly
                || filter.CreatedFromUtc.HasValue
                || filter.CreatedToUtcExclusive.HasValue
                || filter.AssignedFromUtc.HasValue
                || filter.AssignedToUtcExclusive.HasValue;
        }
    }
}
