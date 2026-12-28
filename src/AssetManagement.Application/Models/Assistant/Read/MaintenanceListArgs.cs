namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class MaintenanceListArgs : AssistantPageRequest
    {
        public string Search { get; set; }

        public int? AssetId { get; set; }
    }
}