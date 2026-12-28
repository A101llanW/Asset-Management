using System;
using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    public class AssistantPendingAction : ITenantEntity
    {
        public Guid Id { get; set; }

        public int? OrganizationId { get; set; }

        public string UserId { get; set; }

        public Guid ConversationId { get; set; }

        public string ToolName { get; set; }

        public string PayloadJson { get; set; }

        public string PreviewJson { get; set; }

        public string PayloadSha256 { get; set; }

        public string TokenHash { get; set; }

        public string Status { get; set; }

        public string IdempotencyKey { get; set; }

        public string ImpersonationStamp { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public DateTime CreatedAtUtc { get; set; }

        public DateTime ExpiresAtUtc { get; set; }

        public DateTime? ClaimedAtUtc { get; set; }

        public DateTime? ExecutedAtUtc { get; set; }

        public string ResultSummary { get; set; }

        public long? AssistantAuditLogId { get; set; }
    }
}