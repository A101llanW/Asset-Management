using System;
using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    public class AssistantMessage : ITenantEntity
    {
        public long Id { get; set; }

        public int? OrganizationId { get; set; }

        public Guid ConversationId { get; set; }

        public string Role { get; set; }

        public string Content { get; set; }

        public string ToolName { get; set; }

        public DateTime CreatedAtUtc { get; set; }
    }
}