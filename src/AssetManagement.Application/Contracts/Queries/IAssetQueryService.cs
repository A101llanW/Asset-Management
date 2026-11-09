using System;
using System.Collections.Generic;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Contracts.Queries
{
    public interface IAssetQueryService
    {
        AssetListPageVm GetListPage(AssetFilterVm filter, string sort, string direction, int page, int pageSize);

        AssetGroupListPageVm GetGroupedListPage(AssetFilterVm filter, string sort, string direction, int page, int pageSize);

        AssetGroupMembersPageVm GetGroupMembers(
            AssetFilterVm filter,
            string assetName,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus? groupStatus,
            int? groupCategoryId,
            int? groupAssetTypeId,
            int skip,
            int take);

        int Count(AssetFilterVm filter);

        /// <summary>Priced total plus priced/unpriced counts for the filtered active assets (nulls never summed).</summary>
        AssetPriceSummaryVm GetPriceSummary(AssetFilterVm filter);

        /// <summary>Linked-items report (migration 114): unit counts and cost per sub-type and section for the filter.</summary>
        IList<SubTypeSectionCountVm> GetSubTypeSectionCounts(AssetFilterVm filter);

        AssetExportResultVm StreamExport(AssetFilterVm filter, string sort, string direction, Action<AssetExportRowVm> writeRow, int? maxRows = null);
    }
}
