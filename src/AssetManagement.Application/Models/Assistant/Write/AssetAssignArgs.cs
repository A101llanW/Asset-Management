using System;

namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class AssetAssignArgs
    {
        public int AssetId { get; set; }

        public string ToUserId { get; set; }

        public int? ToDepartmentId { get; set; }

        public string AssignmentType { get; set; }

        public DateTime AssignedDate { get; set; }

        public DateTime? ExpectedReturnDate { get; set; }

        public string DepartmentDisposition { get; set; }

        public string PicPlacementChoice { get; set; }

        public string ConditionBeforeHandover { get; set; }

        public string HandoverNotes { get; set; }
    }
}