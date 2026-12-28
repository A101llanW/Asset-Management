namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantConfirmResult
    {
        public bool Succeeded { get; set; }

        public string ErrorCode { get; set; }

        public string ErrorMessage { get; set; }

        public AssistantToolResult ToolResult { get; set; }
    }
}