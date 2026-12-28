using System.Collections.Generic;
using AssetManagement.Application.Contracts;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Web.ViewModels
{
    public class AssetTagReplaceFormVm
    {
        public int AssetId { get; set; }
        public string AssetName { get; set; }
        public string CurrentTag { get; set; }
        public string Search { get; set; }
        public int SpareAssetId { get; set; }
        public string SpareTag { get; set; }
        public string SpareName { get; set; }
        public string TypedCurrentTag { get; set; }
        public string Reason { get; set; }
        public string Note { get; set; }
        public IList<AssetTagSpareCandidate> Spares { get; set; }
        public string[] Reasons { get; set; }
    }

    public class RetiredAssetListVm
    {
        public string Search { get; set; }
        public AssetTagRetiredListPage Page { get; set; }
    }

    public class RetiredAssetDetailsVm
    {
        public AssetTagHistoryRow History { get; set; }
        public IList<AuditLog> Audit { get; set; }
        public int OrganizationId { get; set; }
    }

    public class RetiredAssetRetireVm
    {
        public int AssetId { get; set; }
        public string AssetName { get; set; }
        public string CurrentTag { get; set; }
        public string Reason { get; set; }
        public string Note { get; set; }
        public bool Confirmed { get; set; }
    }
}
