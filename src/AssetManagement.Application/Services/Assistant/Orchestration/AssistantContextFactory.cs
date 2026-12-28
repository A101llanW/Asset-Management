using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services.Assistant.Security;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantContextFactory : IAssistantContextFactory
    {
        private readonly ICurrentUserContext _currentUser;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAssistantServerIdentity _identity;
        private readonly AssistantTenantGuard _tenantGuard;

        public AssistantContextFactory(
            ICurrentUserContext currentUser,
            IOrganizationScopeService organizationScope,
            IAssistantServerIdentity identity,
            AssistantTenantGuard tenantGuard)
        {
            _currentUser = currentUser;
            _organizationScope = organizationScope;
            _identity = identity;
            _tenantGuard = tenantGuard ?? throw new System.ArgumentNullException(nameof(tenantGuard));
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

            var guardResult = _tenantGuard.Evaluate(new AssistantGuardRequest
            {
                UserId = userId,
                RouteOrganizationId = organizationId,
                RouteOrganizationIsActive = _identity.RouteOrganizationIsActive,
                RouteTenantSlug = _identity.TenantSlug,
                SessionImpersonationRequestId = _identity.ImpersonationRequestId,
                SessionImpersonatedOrganizationId = _identity.SessionImpersonatedOrganizationId
            });

            if (!guardResult.Allowed)
            {
                throw new BusinessException(guardResult.Code ?? "assistant_requires_company_context");
            }

            return guardResult.Context;
        }
    }
}