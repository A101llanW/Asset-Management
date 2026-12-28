using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantToolDispatcher : IAssistantToolDispatcher
    {
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAuthorizationService _authorization;
        private readonly ITenantAssistantSettingsReader _settings;
        private readonly IAssistantAuditLogWriter _audit;
        private readonly AssistantRateLimiter _rateLimiter;
        private readonly AssistantRedactor _redactor;
        private readonly IUnitOfWork _unitOfWork;

        public AssistantToolDispatcher(
            IOrganizationScopeService organizationScope,
            IAuthorizationService authorization,
            ITenantAssistantSettingsReader settings,
            IAssistantAuditLogWriter audit,
            AssistantRateLimiter rateLimiter,
            IUnitOfWork unitOfWork,
            AssistantRedactor redactor = null)
        {
            _organizationScope = organizationScope;
            _authorization = authorization;
            _settings = settings;
            _audit = audit;
            _rateLimiter = rateLimiter;
            _unitOfWork = unitOfWork;
            _redactor = redactor ?? new AssistantRedactor();
        }

        public AssistantToolSecurityResult Execute(AssistantExecutionContext context, string toolName, string argumentsJson)
        {
            if (context == null || context.OrganizationId <= 0 || string.IsNullOrWhiteSpace(context.UserId))
            {
                WriteBlocked(null, toolName, "missing_context");
                return Blocked("forbidden", "Assistant company context is required.");
            }

            var currentOrgId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            if (!currentOrgId.HasValue || currentOrgId.Value != context.OrganizationId)
            {
                WriteBlocked(context, toolName, "org_mismatch");
                return Blocked("forbidden", "Organization context mismatch.");
            }

            if (!string.Equals(context.ImpersonationStamp ?? AssistantImpersonationStamp.None, ResolveLiveStamp(context), StringComparison.Ordinal))
            {
                WriteBlocked(context, toolName, "stamp_mismatch");
                return Blocked("forbidden", "Impersonation context changed.");
            }

            if (AssistantDenyList.IsDenied(toolName, null, argumentsJson))
            {
                WriteBlocked(context, toolName, AssistantDenyList.Reason(toolName));
                return Blocked("forbidden", "That action is not available through the assistant.");
            }

            string schemaError;
            if (!AssistantToolSchemaGuard.TryValidate(argumentsJson, out schemaError))
            {
                WriteBlocked(context, toolName, schemaError);
                return Blocked("forbidden", "Tool arguments are not allowed.");
            }

            string assetErrorCode;
            string assetSummary;
            if (!AssistantAssetArgumentGuard.TryValidateScopedAsset(
                _unitOfWork,
                context.OrganizationId,
                argumentsJson,
                out assetErrorCode,
                out assetSummary))
            {
                WriteBlocked(context, toolName, assetErrorCode);
                return Blocked(assetErrorCode ?? "forbidden", assetSummary ?? "Asset was not found.");
            }

            var tenantSettings = _settings.GetOrOff(context.OrganizationId);
            if (string.Equals(tenantSettings.Mode, AssistantTenantModes.Off, StringComparison.OrdinalIgnoreCase))
            {
                WriteBlocked(context, toolName, "tenant_off");
                return Blocked("forbidden", "Assistant is disabled for this company.");
            }

            if (!AssistantRoleAllowList.IsRoleAllowed(tenantSettings.AllowedRoleIdsJson, context.RoleId))
            {
                WriteBlocked(context, toolName, "role_denied");
                return Blocked("forbidden", "Your role cannot use the assistant.");
            }

            if (AssistantDenyList.IsWriteTool(toolName)
                && string.Equals(tenantSettings.Mode, AssistantTenantModes.ReadOnly, StringComparison.OrdinalIgnoreCase))
            {
                WriteBlocked(context, toolName, "read_only");
                return Blocked("forbidden", "Assistant write mode is not enabled.");
            }

            if (!AssistantDenyList.IsAllowListedReadTool(toolName) && !AssistantDenyList.IsWriteTool(toolName))
            {
                WriteBlocked(context, toolName, "not_allowlisted");
                return Blocked("forbidden", "Unknown tool.");
            }

            if (!_rateLimiter.TryAcquireTurn(context.OrganizationId, context.UserId, tenantSettings.MaxTurnsPerHour, tenantSettings.MaxTurnsPerDay))
            {
                WriteBlocked(context, toolName, "rate_limit");
                return Blocked("forbidden", "Assistant quota exceeded. Try again later.");
            }

            if (AssistantDenyList.IsWriteTool(toolName)
                && !_rateLimiter.TryAcquireWrite(context.OrganizationId, context.UserId, tenantSettings.MaxWritesPerDay))
            {
                WriteBlocked(context, toolName, "write_rate_limit");
                return Blocked("forbidden", "Assistant write quota exceeded.");
            }

            if (!HasLivePermission(context, toolName))
            {
                WriteBlocked(context, toolName, "permission");
                return Blocked("forbidden", "You do not have permission for this action.");
            }

            _audit.Append(new AssistantAuditLogEntry
            {
                OrganizationId = context.OrganizationId,
                ActorUserId = context.UserId,
                ImpersonatedByUserId = context.ImpersonatedByUserId,
                ImpersonationRequestId = context.ImpersonationRequestId,
                CorrelationId = context.CorrelationId,
                ToolName = toolName,
                Decision = "Allowed",
                ArgumentSummary = _redactor.Redact(toolName)
            });

            return new AssistantToolSecurityResult
            {
                Ok = true,
                Code = "not_implemented",
                Summary = "Tool security checks passed; handler not wired in this slice."
            };
        }

        private string ResolveLiveStamp(AssistantExecutionContext context)
        {
            if (context.ImpersonationRequestId.HasValue && _unitOfWork != null)
            {
                var request = _unitOfWork.Repository<ImpersonationRequest>().GetById(context.ImpersonationRequestId.Value);
                if (AssistantImpersonationStamp.IsRequestActive(request))
                {
                    var expiryTicks = request.ExpiryDate.HasValue ? request.ExpiryDate.Value.Ticks : 0L;
                    return AssistantImpersonationStamp.Compute(
                        request.Id,
                        context.OrganizationId,
                        expiryTicks,
                        context.ImpersonatedByUserId ?? context.UserId);
                }
            }

            return AssistantImpersonationStamp.None;
        }

        private bool HasLivePermission(AssistantExecutionContext context, string toolName)
        {
            if (_authorization == null || string.IsNullOrWhiteSpace(context.UserId))
            {
                return false;
            }

            var name = (toolName ?? string.Empty).Trim().ToLowerInvariant();
            if (name.StartsWith("asset_", StringComparison.Ordinal))
            {
                return _authorization.HasPermission(context.UserId, "Assets.View")
                    || _authorization.HasPermission(context.UserId, "Assets.Return")
                    || _authorization.HasPermission(context.UserId, "Assets.Dispose")
                    || _authorization.HasPermission(context.UserId, "Assets.Assign")
                    || _authorization.HasPermission(context.UserId, "Assets.Transfer");
            }

            if (name.StartsWith("purchase_", StringComparison.Ordinal))
            {
                return _authorization.HasPermission(context.UserId, "Purchases.View")
                    || _authorization.HasPermission(context.UserId, "Purchases.Create");
            }

            if (name.StartsWith("maintenance_", StringComparison.Ordinal) || name == "kpi_summary")
            {
                return _authorization.HasPermission(context.UserId, "Assets.View");
            }

            return false;
        }

        private void WriteBlocked(AssistantExecutionContext context, string toolName, string reason)
        {
            if (context == null || context.OrganizationId <= 0)
            {
                return;
            }

            _audit.Append(new AssistantAuditLogEntry
            {
                OrganizationId = context.OrganizationId,
                ActorUserId = context.UserId,
                ImpersonatedByUserId = context.ImpersonatedByUserId,
                ImpersonationRequestId = context.ImpersonationRequestId,
                CorrelationId = context.CorrelationId,
                ToolName = toolName,
                Decision = "Blocked",
                ArgumentSummary = _redactor.Redact(reason)
            });
        }

        private static AssistantToolSecurityResult Blocked(string code, string summary)
        {
            return new AssistantToolSecurityResult
            {
                Ok = false,
                Code = code,
                Summary = summary
            };
        }
    }
}