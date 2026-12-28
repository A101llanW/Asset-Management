namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantSseEvent
    {
        public string Event { get; set; }

        public string DataJson { get; set; }
    }
}