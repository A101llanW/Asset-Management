namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class AssignmentHistoryArgs : AssistantPageRequest
    {
        public int AssetId { get; set; }
    }
}