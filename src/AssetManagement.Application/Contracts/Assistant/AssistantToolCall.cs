namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantToolCall
    {
        public string Name { get; set; }

        public string ArgumentsJson { get; set; }
    }
}