using System;
using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    public class TenantAssistantSettings : ITenantEntity
    {
        public int? OrganizationId { get; set; }

        public string Mode { get; set; }

        public string AllowedRoleIdsJson { get; set; }

        public string ModelTier { get; set; }

        public int MaxTurnsPerHour { get; set; }

        public int MaxWritesPerDay { get; set; }

        public int MaxTurnsPerDay { get; set; }

        public int ConversationRetentionDays { get; set; }

        public int PendingActionMinutes { get; set; }

        public DateTime UpdatedAtUtc { get; set; }

        public string UpdatedByUserId { get; set; }
    }
}