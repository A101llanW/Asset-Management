using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Contracts
{
    public class AssetTagHistoryRow
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public int AssetId { get; set; }
        public string OriginalTag { get; set; }
        public string ParkedTag { get; set; }
        public string ReasonCode { get; set; }
        public string ReasonNote { get; set; }
        public string ActorUserId { get; set; }
        public string ActorName { get; set; }
        public DateTime OccurredAt { get; set; }
        public string EventType { get; set; }
        public int? ReusedByAssetId { get; set; }
        public string AssetName { get; set; }
        public string SerialNumber { get; set; }
        public string DepartmentName { get; set; }
        public int? DepartmentId { get; set; }
        public string ReusedByAssetName { get; set; }
        public string ReusedByAssetTag { get; set; }
    }

    public class AssetTagRetireOutcome
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public int AssetId { get; set; }
        public string OriginalTag { get; set; }
        public string ParkedTag { get; set; }
        public int HistoryId { get; set; }
    }

    public class AssetTagRetiredListPage
    {
        public IList<AssetTagHistoryRow> Items { get; set; }
        public int TotalCount { get; set; }
        public int Skip { get; set; }
        public int Take { get; set; }
    }

    /// <summary>SQL side of retire and reuse (migration 118 AssetTagHistory).</summary>
    public interface IAssetTagHistoryStore
    {
        AssetTagRetireOutcome Retire(int organizationId, int assetId, string reasonCode, string reasonNote, string actorUserId, string actorName);

        void MarkReused(int organizationId, string tag, int newAssetId);

        int? FindRetiredAssetIdForCurrentTag(int organizationId, int currentAssetId, string currentTag);

        AssetTagRetiredListPage SearchRetired(int organizationId, string search, int skip, int take);

        AssetTagHistoryRow GetRetired(int organizationId, int assetId);
    }
}
