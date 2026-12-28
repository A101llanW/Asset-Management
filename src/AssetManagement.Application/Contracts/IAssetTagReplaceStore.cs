using System.Collections.Generic;

namespace AssetManagement.Application.Contracts
{
    public class AssetTagSpareCandidate
    {
        public int AssetId { get; set; }
        public string AssetTag { get; set; }
        public string AssetName { get; set; }
        public int? DepartmentId { get; set; }
        public string DepartmentName { get; set; }
    }

    public class AssetTagReplaceOutcome
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public int AssetId { get; set; }
        public int SpareAssetId { get; set; }
        public string OldTag { get; set; }
        public string NewTag { get; set; }
        public int BatchId { get; set; }
    }

    /// <summary>SQL side of Replace tag. Apply runs in one transaction under the company-wide tag lock.</summary>
    public interface IAssetTagReplaceStore
    {
        IList<AssetTagSpareCandidate> ListSpareTags(int organizationId, string search, ICollection<int> departmentIds, bool bypassScope);

        AssetTagReplaceOutcome Apply(int organizationId, int assetId, int spareAssetId, string expectedCurrentTag, string actorUserId);
    }
}
