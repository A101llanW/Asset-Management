using System;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantAuditLogEntry
    {
        public int OrganizationId { get; set; }

        public string ActorUserId { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public int? ImpersonationRequestId { get; set; }

        public Guid? ConversationId { get; set; }

        public Guid? PendingActionId { get; set; }

        public string CorrelationId { get; set; }

        public string ToolName { get; set; }

        public string Decision { get; set; }

        public int? LatencyMs { get; set; }

        public string ModelName { get; set; }

        public string ArgumentSummary { get; set; }
    }
}