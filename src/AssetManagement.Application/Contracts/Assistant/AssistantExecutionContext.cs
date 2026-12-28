using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantExecutionContext
    {
        public string CorrelationId { get; set; }

        public int OrganizationId { get; set; }

        public string TenantSlug { get; set; }

        public string UserId { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public string ImpersonationStamp { get; set; }

        public int? DepartmentId { get; set; }

        public bool BypassesDepartmentScope { get; set; }

        public IReadOnlyDictionary<string, bool> PermissionSnapshot { get; set; }
    }
}