using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantContextFactory : IAssistantContextFactory
    {
        private readonly ICurrentUserContext _currentUser;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IUserAccountQueryRepository _users;
        private readonly IAssistantServerIdentity _identity;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IAssistantTenantSettingsProvider _tenantSettings;
        private readonly IAssistantClock _clock;

        public AssistantContextFactory(
            ICurrentUserContext currentUser,
            IOrganizationScopeService organizationScope,
            IUserAccountQueryRepository users,
            IAssistantServerIdentity identity,
            IDepartmentScopeService departmentScope,
            IAssistantTenantSettingsProvider tenantSettings,
            IAssistantClock clock)
        {
            _currentUser = currentUser;
            _organizationScope = organizationScope;
            _users = users;
            _identity = identity;
            _departmentScope = departmentScope;
            _tenantSettings = tenantSettings;
            _clock = clock;
        }

        public AssistantExecutionContext Create()
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                throw new BusinessException("Organization context is required for the assistant.");
            }

            var userId = _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new BusinessException("User context is required for the assistant.");
            }

            var settings = _tenantSettings.GetAsync(organizationId.Value, default).GetAwaiter().GetResult();
            var bypassScope = _departmentScope.BypassesDepartmentScope;
            var scopedDepartmentId = _departmentScope.ScopedDepartmentId;

            return new AssistantExecutionContext
            {
                UserId = userId,
                OrganizationId = organizationId.Value,
                TenantSlug = _identity.TenantSlug,
                RoleId = _users.GetRoleIdByUserId(userId),
                TenantMode = settings.Mode,
                ImpersonatedByUserId = _identity.ImpersonatedByUserId,
                ImpersonationRequestId = _identity.ImpersonationRequestId,
                ImpersonationStamp = AssistantImpersonationStamp.Normalize(_identity.ImpersonationStamp),
                ScopedDepartmentId = scopedDepartmentId,
                BypassDepartmentScope = bypassScope,
                DenyDepartmentScope = !bypassScope && !scopedDepartmentId.HasValue,
                IncludesClassDepartmentAssets = _departmentScope.IncludesClassDepartmentAssets,
                CorrelationId = Guid.NewGuid().ToString("N"),
                IsConfirmed = false,
                IdempotencyKey = null,
                UtcNow = _clock.UtcNow
            };
        }
    }
}