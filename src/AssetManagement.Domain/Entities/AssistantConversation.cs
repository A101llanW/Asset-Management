using System;
using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    public class AssistantConversation : ITenantEntity
    {
        public Guid Id { get; set; }

        public int? OrganizationId { get; set; }

        public string UserId { get; set; }

        public string Title { get; set; }

        public string Status { get; set; }

        public DateTime CreatedAtUtc { get; set; }

        public DateTime UpdatedAtUtc { get; set; }

        public DateTime ExpiresAtUtc { get; set; }
    }
}