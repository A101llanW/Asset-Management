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

        void RegisterExecutionPlan(AssistantExecutionContext context, AssistantExecutionPlan plan);

        AssistantExecutionPlan GetRegisteredExecutionPlan(AssistantExecutionContext context, Guid planId);

        bool IsExecutionConsumed(AssistantExecutionContext context, AssistantExecutionPlan plan);

        /// <summary>
        /// Marks a plan as consumed for execution. Returns false when the same plan was already confirmed (idempotent no-op).
        /// </summary>
        bool TryConsumeExecution(AssistantExecutionContext context, AssistantExecutionPlan plan, out string error);
    }
}