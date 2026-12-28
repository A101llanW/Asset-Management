using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantTenantSettings
    {
        public int OrganizationId { get; set; }

        public AssistantMode Mode { get; set; }

        public ModelTier ModelTier { get; set; }

        public IReadOnlyList<int> AllowedRoleIds { get; set; }
    }
}