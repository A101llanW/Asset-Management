using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantTenantGuard
    {
        private readonly IOrganizationScopeService _organizationScope;
        private readonly ICurrentUserContext _currentUser;
        private readonly IUserService _userService;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ITenantAssistantSettingsReader _settings;

        public AssistantTenantGuard(
            IOrganizationScopeService organizationScope,
            ICurrentUserContext currentUser,
            IUserService userService,
            IDepartmentScopeService departmentScope,
            IUnitOfWork unitOfWork,
            ITenantAssistantSettingsReader settings)
        {
            _organizationScope = organizationScope;
            _currentUser = currentUser;
            _userService = userService;
            _departmentScope = departmentScope;
            _unitOfWork = unitOfWork;
            _settings = settings;
        }

        public static bool AppliesToPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var normalized = path.Trim().TrimEnd('/');
            if (normalized.StartsWith("/", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(1);
            }

            var parts = normalized.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
            {
                return false;
            }

            var controller = parts[1];
            var action = parts[2];
            if (!string.Equals(controller, "Assistant", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return string.Equals(action, "Stream", StringComparison.OrdinalIgnoreCase)
                || string.Equals(action, "Confirm", StringComparison.OrdinalIgnoreCase)
                || string.Equals(action, "Cancel", StringComparison.OrdinalIgnoreCase)
                || string.Equals(action, "Status", StringComparison.OrdinalIgnoreCase);
        }

        public AssistantGuardResult Evaluate(AssistantGuardRequest request)
        {
            if (request == null)
            {
                return AssistantGuardResult.Blocked(403, "assistant_requires_company_context");
            }

            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId)
                || string.IsNullOrWhiteSpace(request.UserId)
                || !string.Equals(userId, request.UserId, StringComparison.OrdinalIgnoreCase))
            {
                return AssistantGuardResult.Blocked(403, "assistant_requires_company_context");
            }

            if (!request.RouteOrganizationId.HasValue
                || request.RouteOrganizationId.Value <= 0
                || !request.RouteOrganizationIsActive)
            {
                return AssistantGuardResult.Blocked(403, "assistant_requires_company_context");
            }

            var currentOrgId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            if (!currentOrgId.HasValue || currentOrgId.Value != request.RouteOrganizationId.Value)
            {
                return AssistantGuardResult.Blocked(403, "assistant_requires_company_context");
            }

            string impersonatedByUserId = null;
            string impersonationStamp = AssistantImpersonationStamp.None;
            int? impersonationRequestId = null;

            if (_organizationScope != null && _organizationScope.IsActualPlatformAdmin())
            {
                if (!request.SessionImpersonationRequestId.HasValue
                    || !request.SessionImpersonatedOrganizationId.HasValue
                    || request.SessionImpersonatedOrganizationId.Value != request.RouteOrganizationId.Value)
                {
                    return AssistantGuardResult.Blocked(403, "assistant_requires_company_context");
                }

                var impRequest = _unitOfWork == null
                    ? null
                    : _unitOfWork.Repository<ImpersonationRequest>().GetById(request.SessionImpersonationRequestId.Value);
                if (!AssistantImpersonationStamp.IsRequestActive(impRequest)
                    || !impRequest.OrganizationId.HasValue
                    || impRequest.OrganizationId.Value != request.RouteOrganizationId.Value)
                {
                    return AssistantGuardResult.Blocked(403, "assistant_requires_company_context");
                }

                impersonatedByUserId = userId;
                impersonationRequestId = impRequest.Id;
                var expiryTicks = impRequest.ExpiryDate.HasValue
                    ? impRequest.ExpiryDate.Value.Ticks
                    : 0L;
                impersonationStamp = AssistantImpersonationStamp.Compute(
                    impRequest.Id,
                    request.RouteOrganizationId.Value,
                    expiryTicks,
                    userId);
            }
            else if (_organizationScope == null || !_organizationScope.IsActualPlatformAdmin())
            {
                var profile = _userService == null ? null : _userService.GetById(userId);
                if (profile == null || !profile.IsActive)
                {
                    return AssistantGuardResult.Blocked(403, "assistant_requires_company_context");
                }
            }

            var tenantSettings = _settings == null
                ? null
                : _settings.GetOrOff(request.RouteOrganizationId.Value);
            if (tenantSettings == null
                || string.Equals(tenantSettings.Mode, AssistantTenantModes.Off, StringComparison.OrdinalIgnoreCase))
            {
                return AssistantGuardResult.Blocked(403, "assistant_disabled");
            }

            var roleId = ResolveRoleId(userId);
            if (!AssistantRoleAllowList.IsRoleAllowed(tenantSettings.AllowedRoleIdsJson, roleId))
            {
                return AssistantGuardResult.Blocked(403, "assistant_role_denied");
            }

            var bypassDepartmentScope = _departmentScope != null && _departmentScope.BypassesDepartmentScope;
            int? scopedDepartmentId = null;
            var denyDepartmentScope = false;
            var includesClassDepartmentAssets = false;
            if (_departmentScope != null && !bypassDepartmentScope)
            {
                scopedDepartmentId = _departmentScope.ScopedDepartmentId;
                denyDepartmentScope = !scopedDepartmentId.HasValue;
                includesClassDepartmentAssets = _departmentScope.IncludesClassDepartmentAssets;
            }

            var context = new AssistantExecutionContext(
                userId,
                request.RouteOrganizationId.Value,
                request.RouteTenantSlug,
                roleId,
                tenantSettings.Mode,
                impersonatedByUserId,
                impersonationRequestId,
                impersonationStamp,
                scopedDepartmentId,
                bypassDepartmentScope,
                denyDepartmentScope,
                includesClassDepartmentAssets,
                Guid.NewGuid().ToString("N"),
                IsConfirmed: false,
                IdempotencyKey: null,
                UtcNow: DateTime.UtcNow);

            return AssistantGuardResult.Success(context);
        }

        private int? ResolveRoleId(string userId)
        {
            var profile = _userService == null ? null : _userService.GetById(userId);
            return profile == null ? null : profile.RoleId;
        }
    }
}