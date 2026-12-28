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
        private readonly IAuthorizationService _authorization;

        public AssistantContextFactory(
            ICurrentUserContext currentUser,
            IOrganizationScopeService organizationScope,
            IUserAccountQueryRepository users,
            IAssistantServerIdentity identity,
            IAuthorizationService authorization)
        {
            _currentUser = currentUser;
            _organizationScope = organizationScope;
            _users = users;
            _identity = identity;
            _authorization = authorization;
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

            return new AssistantExecutionContext
            {
                UserId = userId,
                OrganizationId = organizationId.Value,
                RoleId = _users.GetRoleIdByUserId(userId),
                ImpersonatedByUserId = _identity.ImpersonatedByUserId,
                ImpersonationStamp = _identity.ImpersonationStamp ?? string.Empty,
                HasPermission = code => _authorization.HasPermission(userId, code)
            };
        }
    }
}