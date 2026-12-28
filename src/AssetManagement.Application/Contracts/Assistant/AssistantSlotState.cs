using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantSlotState
    {
        public Guid ConversationId { get; set; }

        public int OrganizationId { get; set; }

        public string UserId { get; set; }

        public string ToolName { get; set; }

        public int ItemCount { get; set; }

        public AssistantSlotFillStatus Status { get; set; }

        public IDictionary<string, string> SharedValues { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public IList<IDictionary<string, string>> ItemValues { get; set; } = new List<IDictionary<string, string>>();

        public string PendingSlotName { get; set; }

        public IList<SlotLookupCandidate> PendingCandidates { get; set; }

        public DateTime ExpiresAtUtc { get; set; }

        public DateTime LastUpdatedUtc { get; set; }
    }

    public sealed class SlotLookupCandidate
    {
        public string Id { get; set; }

        public string Label { get; set; }
    }
}