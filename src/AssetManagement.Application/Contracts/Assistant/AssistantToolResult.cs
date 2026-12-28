namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantToolResult
    {
        public bool Ok { get; set; }

        public string ResultJson { get; set; }

        public string ErrorMessage { get; set; }
    }
}