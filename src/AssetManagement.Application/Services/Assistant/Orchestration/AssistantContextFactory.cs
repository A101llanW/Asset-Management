using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services.Assistant.Security;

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
        private readonly AssistantTenantGuard _tenantGuard;

        public AssistantContextFactory(
            ICurrentUserContext currentUser,
            IOrganizationScopeService organizationScope,
            IUserAccountQueryRepository users,
            IAssistantServerIdentity identity,
            IDepartmentScopeService departmentScope,
            IAssistantTenantSettingsProvider tenantSettings,
            IAssistantClock clock,
            AssistantTenantGuard tenantGuard = null)
        {
            _currentUser = currentUser;
            _organizationScope = organizationScope;
            _users = users;
            _identity = identity;
            _departmentScope = departmentScope;
            _tenantSettings = tenantSettings;
            _clock = clock;
            _tenantGuard = tenantGuard;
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

            if (_tenantGuard != null)
            {
                var guardResult = _tenantGuard.Evaluate(new AssistantGuardRequest
                {
                    UserId = userId,
                    RouteOrganizationId = organizationId,
                    RouteOrganizationIsActive = true,
                    RouteTenantSlug = _identity.TenantSlug,
                    SessionImpersonationRequestId = _identity.ImpersonationRequestId,
                    SessionImpersonatedOrganizationId = organizationId
                });

                if (!guardResult.Allowed)
                {
                    throw new BusinessException(guardResult.Code ?? "assistant_requires_company_context");
                }

                return guardResult.Context;
            }

            var settings = _tenantSettings.GetAsync(organizationId.Value, default).GetAwaiter().GetResult();
            var bypassScope = _departmentScope.BypassesDepartmentScope;
            var scopedDepartmentId = _departmentScope.ScopedDepartmentId;

            return AssistantExecutionContext.FromServer(
                userId,
                organizationId.Value,
                scopedDepartmentId,
                bypassScope,
                !bypassScope && !scopedDepartmentId.HasValue,
                _departmentScope.IncludesClassDepartmentAssets,
                Guid.NewGuid().ToString("N"),
                false,
                null,
                _clock.UtcNow,
                _identity.TenantSlug,
                _users.GetRoleIdByUserId(userId),
                AssistantTenantModeText.FromAssistantMode(settings.Mode),
                _identity.ImpersonatedByUserId,
                _identity.ImpersonationRequestId,
                AssistantImpersonationStamp.Normalize(_identity.ImpersonationStamp));
        }
    }
}