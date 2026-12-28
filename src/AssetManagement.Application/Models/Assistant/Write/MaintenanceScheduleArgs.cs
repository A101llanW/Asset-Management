namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class MaintenanceScheduleArgs
    {
        public int AssetId { get; set; }

        public string ReportedIssue { get; set; }

        public string MaintenanceType { get; set; }
    }
}