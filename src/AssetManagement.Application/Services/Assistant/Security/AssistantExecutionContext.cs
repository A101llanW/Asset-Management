namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantExecutionContext
    {
        public AssistantExecutionContext(
            string correlationId,
            int organizationId,
            string tenantSlug,
            string userId,
            string impersonatedByUserId,
            string impersonationStamp,
            int? impersonationRequestId,
            int? departmentId,
            bool bypassesDepartmentScope,
            int? roleId,
            string tenantMode)
        {
            CorrelationId = correlationId;
            OrganizationId = organizationId;
            TenantSlug = tenantSlug;
            UserId = userId;
            ImpersonatedByUserId = impersonatedByUserId;
            ImpersonationStamp = impersonationStamp;
            ImpersonationRequestId = impersonationRequestId;
            DepartmentId = departmentId;
            BypassesDepartmentScope = bypassesDepartmentScope;
            RoleId = roleId;
            TenantMode = tenantMode;
        }

        public string CorrelationId { get; private set; }

        public int OrganizationId { get; private set; }

        public string TenantSlug { get; private set; }

        public string UserId { get; private set; }

        public string ImpersonatedByUserId { get; private set; }

        public string ImpersonationStamp { get; private set; }

        public int? ImpersonationRequestId { get; private set; }

        public int? DepartmentId { get; private set; }

        public bool BypassesDepartmentScope { get; private set; }

        public int? RoleId { get; private set; }

        public string TenantMode { get; private set; }
    }
}