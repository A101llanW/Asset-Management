namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantChatMessage
    {
        public string Role { get; set; }

        public string Content { get; set; }

        public string ToolName { get; set; }
    }
}