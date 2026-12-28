using System;

namespace AssetManagement.Application.Contracts.Assistant
{
<<<<<<< HEAD
    public sealed record AssistantExecutionContext
    {
        public const string NoImpersonationStamp = "none";

        public string UserId { get; init; }

        public int OrganizationId { get; init; }

        public string TenantSlug { get; init; }

        public int? RoleId { get; init; }

        public string TenantMode { get; init; }

        public string ImpersonatedByUserId { get; init; }

        public int? ImpersonationRequestId { get; init; }

        public string ImpersonationStamp { get; init; }

        public int? ScopedDepartmentId { get; init; }

        public bool BypassDepartmentScope { get; init; }

        public bool DenyDepartmentScope { get; init; }

        public bool IncludesClassDepartmentAssets { get; init; }

        public string CorrelationId { get; init; }

        public bool IsConfirmed { get; init; }

        public string IdempotencyKey { get; init; }

        public DateTime UtcNow { get; init; }

        public static AssistantExecutionContext FromServer(
            string userId,
            int organizationId,
            int? scopedDepartmentId,
            bool bypassDepartmentScope,
            bool denyDepartmentScope,
            bool includesClassDepartmentAssets,
            string correlationId,
            bool isConfirmed,
            string idempotencyKey,
            DateTime utcNow,
            string tenantSlug = null,
            int? roleId = null,
            string tenantMode = null,
            string impersonatedByUserId = null,
            int? impersonationRequestId = null,
            string impersonationStamp = null)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("UserId is required.", nameof(userId));
            }

            if (organizationId <= 0)
            {
                throw new ArgumentException("OrganizationId must be positive.", nameof(organizationId));
            }

            var stamp = string.IsNullOrWhiteSpace(impersonationStamp)
                ? NoImpersonationStamp
                : impersonationStamp.Trim();

            return new AssistantExecutionContext
            {
                UserId = userId.Trim(),
                OrganizationId = organizationId,
                TenantSlug = string.IsNullOrWhiteSpace(tenantSlug) ? null : tenantSlug.Trim(),
                RoleId = roleId,
                TenantMode = string.IsNullOrWhiteSpace(tenantMode) ? null : tenantMode.Trim(),
                ImpersonatedByUserId = string.IsNullOrWhiteSpace(impersonatedByUserId) ? null : impersonatedByUserId.Trim(),
                ImpersonationRequestId = impersonationRequestId,
                ImpersonationStamp = stamp,
                ScopedDepartmentId = scopedDepartmentId,
                BypassDepartmentScope = bypassDepartmentScope,
                DenyDepartmentScope = denyDepartmentScope,
                IncludesClassDepartmentAssets = includesClassDepartmentAssets,
                CorrelationId = correlationId,
                IsConfirmed = isConfirmed,
                IdempotencyKey = idempotencyKey,
                UtcNow = utcNow
            };
        }
=======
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
>>>>>>> origin/feature/agentic-core-loop
    }
}