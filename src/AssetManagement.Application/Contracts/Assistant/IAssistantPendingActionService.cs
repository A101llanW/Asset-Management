using System;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantPendingActionPreview
    {
        public Guid PendingActionId { get; set; }

        public string Title { get; set; }

        public string[] PreviewLines { get; set; }

        public DateTime ExpiresAtUtc { get; set; }
    }

    public interface IAssistantPendingActionService
    {
        AssistantPendingActionPreview CreatePreview(
            AssistantExecutionContext context,
            Guid conversationId,
            AssistantExecutionPlan plan);
    }
}