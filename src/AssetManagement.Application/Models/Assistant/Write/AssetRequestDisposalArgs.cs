using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class AssetRequestDisposalArgs
    {
        public int AssetId { get; set; }

        public string DisposalReason { get; set; }

        public DisposalMethod DisposalMethod { get; set; }

        public string Notes { get; set; }
    }
}