using System;

namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class MaintenanceCompleteArgs
    {
        public int MaintenanceId { get; set; }

        public DateTime CompletionDate { get; set; }

        public string Outcome { get; set; }

        public string Disposition { get; set; }

        public string ConditionAfter { get; set; }

        public int? ToDepartmentId { get; set; }

        public string ToUserId { get; set; }

        public string HandoverNotes { get; set; }
    }
}