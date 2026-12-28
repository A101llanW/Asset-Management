using System;

namespace AssetManagement.Application.Contracts.Assistant
{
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
}