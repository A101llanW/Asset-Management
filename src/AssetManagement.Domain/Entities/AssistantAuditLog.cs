using System;
using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    public class AssistantAuditLog : ITenantEntity
    {
        public long Id { get; set; }

        public int? OrganizationId { get; set; }

        public string ActorUserId { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public int? ImpersonationRequestId { get; set; }

        public Guid? ConversationId { get; set; }

        public Guid? PendingActionId { get; set; }

        public int? AuditLogId { get; set; }

        public string CorrelationId { get; set; }

        public string ToolName { get; set; }

        public string Decision { get; set; }

        public int? LatencyMs { get; set; }

        public string ModelName { get; set; }

        public string ArgumentSummary { get; set; }

        public DateTime CreatedAtUtc { get; set; }
    }
}