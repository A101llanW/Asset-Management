using System;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantExecutionContext
    {
        public string UserId { get; set; }

        public int OrganizationId { get; set; }

        public string TenantSlug { get; set; }

        public int? RoleId { get; set; }

        public AssistantMode TenantMode { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public int? ImpersonationRequestId { get; set; }

        public string ImpersonationStamp { get; set; }

        public int? ScopedDepartmentId { get; set; }

        public bool BypassDepartmentScope { get; set; }

        public bool DenyDepartmentScope { get; set; }

        public bool IncludesClassDepartmentAssets { get; set; }

        public string CorrelationId { get; set; }

        public bool IsConfirmed { get; set; }

        public string IdempotencyKey { get; set; }

        public DateTime UtcNow { get; set; }
    }
}