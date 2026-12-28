namespace AssetManagement.Application.Contracts.Assistant
{
    public enum AssistantDispatchStatus
    {
        Executed,
        AwaitingConfirmation,
        Denied
    }

    public sealed class AssistantDispatchResult
    {
        public AssistantDispatchStatus Status { get; set; }

        public string DenyCode { get; set; }

        public string DenyMessage { get; set; }

        public AssistantToolResult ToolResult { get; set; }

        public AssistantPendingPreview PendingPreview { get; set; }
    }
}