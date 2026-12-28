using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantToolGatekeeper
    {
        private readonly IAssistantToolCatalog _catalog;
        private readonly IAssistantToolPolicy _policy;
        private readonly IAssistantToolSchemaValidator _schemaValidator;

        public AssistantToolGatekeeper(
            IAssistantToolCatalog catalog,
            IAssistantToolPolicy policy,
            IAssistantToolSchemaValidator schemaValidator)
        {
            _catalog = catalog;
            _policy = policy;
            _schemaValidator = schemaValidator;
        }

        public bool RoleAllowed(AssistantExecutionContext context, IReadOnlyList<int> allowedRoleIds)
        {
            if (allowedRoleIds == null || allowedRoleIds.Count == 0)
            {
                return true;
            }

            return context.RoleId.HasValue && allowedRoleIds.Contains(context.RoleId.Value);
        }

        public static string SanitizeArguments(string argumentsJson)
        {
            return StripClientOrganizationId(argumentsJson);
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
                return Deny("deny_list", "Tool is not permitted.");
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

            if (!RoleAllowed(context, allowedRoleIds))
            {
                return Deny("forbidden", "Your role cannot use the assistant.");
            }

            var sanitizedArguments = StripClientOrganizationId(call.ArgumentsJson);
            call = new AssistantToolCall { Name = call.Name, ArgumentsJson = sanitizedArguments };

            string schemaError;
            if (!_schemaValidator.TryValidate(tool.JsonSchema, sanitizedArguments, out schemaError))
            {
                return Deny("schema_invalid", schemaError ?? "Arguments failed schema validation.");
            }

            if (!context.HasPermission(tool.PermissionCode))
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

        private static string StripClientOrganizationId(string argumentsJson)
        {
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                return "{}";
            }

            try
            {
                var obj = JObject.Parse(argumentsJson);
                obj.Remove("organizationId");
                obj.Remove("OrganizationId");
                return obj.ToString(Newtonsoft.Json.Formatting.None);
            }
            catch
            {
                return argumentsJson;
            }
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