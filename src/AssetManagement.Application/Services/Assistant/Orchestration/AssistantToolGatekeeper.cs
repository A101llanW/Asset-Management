using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantToolGatekeeper
    {
        private readonly IAssistantToolCatalog _catalog;
        private readonly IAssistantToolPolicy _policy;
        private readonly IAssistantToolSchemaValidator _schemaValidator;
        private readonly IAuthorizationService _authorization;

        public AssistantToolGatekeeper(
            IAssistantToolCatalog catalog,
            IAssistantToolPolicy policy,
            IAssistantToolSchemaValidator schemaValidator,
            IAuthorizationService authorization)
        {
            _catalog = catalog;
            _policy = policy;
            _schemaValidator = schemaValidator;
            _authorization = authorization;
        }

        public AssistantDispatchResult TryPrepare(
            AssistantExecutionContext context,
            AssistantToolCall call,
            AssistantMode mode,
            IReadOnlyList<int> allowedRoleIds)
        {
            if (call == null || string.IsNullOrWhiteSpace(call.Name))
            {
                return Deny("invalid_tool", "Tool name is required.");
            }

            if (_policy.IsHardDenied(call.Name))
            {
                return Deny("blocked", "Tool is not permitted.");
            }

            if (!_policy.IsAllowListed(call.Name))
            {
                return Deny("not_allow_listed", "Tool is not on the allow list.");
            }

            IAssistantTool tool;
            if (!_catalog.TryGet(call.Name, out tool))
            {
                return Deny("unknown_tool", "Unknown tool.");
            }

            if (mode == AssistantMode.Off)
            {
                return Deny("mode_off", "Assistant is disabled for this tenant.");
            }

            if (tool.IsWrite && mode == AssistantMode.ReadOnly)
            {
                return Deny("read_only", "Write tools are disabled in read-only mode.");
            }

            if (!AssistantRoleAccess.IsRoleAllowed(context, allowedRoleIds))
            {
                return Deny("forbidden", "Your role cannot use the assistant.");
            }

            string forbiddenKey;
            if (AssistantForbiddenToolArguments.ContainsForbiddenKey(call.ArgumentsJson, out forbiddenKey))
            {
                return Deny("blocked", "Tool arguments must not include " + forbiddenKey + ".");
            }

            string schemaError;
            if (!_schemaValidator.TryValidate(tool.JsonSchema, call.ArgumentsJson, out schemaError))
            {
                return Deny("invalid_arguments", schemaError ?? "Arguments failed schema validation.");
            }

            if (!_authorization.HasPermission(context.UserId, tool.PermissionCode))
            {
                return Deny("missing_permission", "You do not have permission for this action.");
            }

            return new AssistantDispatchResult
            {
                Status = AssistantDispatchStatus.Executed,
                ToolResult = null
            };
        }

        public async Task<AssistantToolResult> ExecuteAsync(
            IAssistantTool tool,
            AssistantExecutionContext context,
            string argumentsJson,
            CancellationToken cancellationToken)
        {
            return await tool.ExecuteAsync(context, argumentsJson, cancellationToken).ConfigureAwait(false);
        }

        public async Task<AssistantToolPreview> PreviewAsync(
            IAssistantTool tool,
            AssistantExecutionContext context,
            string argumentsJson,
            CancellationToken cancellationToken)
        {
            return await tool.PreviewAsync(context, argumentsJson, cancellationToken).ConfigureAwait(false);
        }

        private static AssistantDispatchResult Deny(string code, string message)
        {
            return new AssistantDispatchResult
            {
                Status = AssistantDispatchStatus.Denied,
                DenyCode = code,
                DenyMessage = message
            };
        }
    }
}