using System;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    public sealed class AssistantPendingClaim
    {
        public string TokenHash { get; set; }

        public int OrganizationId { get; set; }

        public string UserId { get; set; }

        public string ConversationId { get; set; }

        public string ImpersonationStamp { get; set; }

        public DateTime ExecutingAtUtc { get; set; }
    }
}