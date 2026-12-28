using System;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    public static class AssistantPendingStatus
    {
        public const string Pending = "Pending";
        public const string Executing = "Executing";
        public const string Executed = "Executed";
        public const string Failed = "Failed";
        public const string Rejected = "Rejected";
    }

    public sealed class AssistantPendingAction
    {
        public Guid Id { get; set; }

        public int OrganizationId { get; set; }

        public string UserId { get; set; }

        public Guid ConversationId { get; set; }

        public string ImpersonationStamp { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public string ToolName { get; set; }

        public string PayloadJson { get; set; }

        public string PayloadSha256 { get; set; }

        public string TokenHash { get; set; }

        public string PreviewJson { get; set; }

        public string IdempotencyKey { get; set; }

        public string Status { get; set; }

        public DateTime ExpiresAtUtc { get; set; }

        public DateTime CreatedAtUtc { get; set; }

        public DateTime? ClaimedAtUtc { get; set; }

        public DateTime? ExecutedAtUtc { get; set; }
    }
}