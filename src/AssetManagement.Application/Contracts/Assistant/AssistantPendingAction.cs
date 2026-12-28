using System;

namespace AssetManagement.Application.Contracts.Assistant
{
  public sealed class AssistantPendingAction
  {
    public Guid Id { get; set; }

    public int OrganizationId { get; set; }

    public string UserId { get; set; }

    public Guid ConversationId { get; set; }

    public string ToolName { get; set; }

    public string PayloadJson { get; set; }

    public string PayloadSha256 { get; set; }

    public string Status { get; set; }

    public string IdempotencyKey { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public string ImpersonationStamp { get; set; }

    public string ImpersonatedByUserId { get; set; }
  }
}