using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class AssignmentCheckResult
    {
        public int AssetId { get; set; }

        public string AssetTag { get; set; }

        public AssetStatus CurrentStatus { get; set; }

        public bool CanAssign { get; set; }

        public string Reason { get; set; }

        public string CurrentCustodianName { get; set; }
    }
}