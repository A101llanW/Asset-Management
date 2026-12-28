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
    }
=======
    public sealed record AssistantExecutionContext(
        string UserId,
        int OrganizationId,
        string TenantSlug,
        int? RoleId,
        string TenantMode,
        string ImpersonatedByUserId,
        int? ImpersonationRequestId,
        string ImpersonationStamp,
        int? ScopedDepartmentId,
        bool BypassDepartmentScope,
        bool DenyDepartmentScope,
        bool IncludesClassDepartmentAssets,
        string CorrelationId,
        bool IsConfirmed,
        string IdempotencyKey,
        DateTime UtcNow);
>>>>>>> origin/feature/agentic-security-guardrails
}