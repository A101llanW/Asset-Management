using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Application.Services.Assistant.Security;
using SecurityToolDispatcher = AssetManagement.Application.Services.Assistant.Security.IAssistantToolDispatcher;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantToolDispatcher : IAssistantToolDispatcher
    {
        private readonly IAssistantToolCatalog _catalog;
        private readonly IAssistantToolRegistry _registry;
        private readonly IAssistantTenantSettingsProvider _tenantSettings;
        private readonly AssistantToolGatekeeper _gatekeeper;
        private readonly IAssistantConfirmActionService _pendingActions;
        private readonly SecurityToolDispatcher _securityDispatcher;

        public AssistantToolDispatcher(
            IAssistantToolCatalog catalog,
            IAssistantToolRegistry registry,
            IAssistantTenantSettingsProvider tenantSettings,
            AssistantToolGatekeeper gatekeeper,
            IAssistantConfirmActionService pendingActions,
            SecurityToolDispatcher securityDispatcher = null)
        {
            _catalog = catalog;
            _registry = registry;
            _tenantSettings = tenantSettings;
            _gatekeeper = gatekeeper;
            _pendingActions = pendingActions;
            _securityDispatcher = securityDispatcher;
        }

        public async Task<AssistantDispatchResult> DispatchAsync(
            AssistantExecutionContext context,
            string conversationId,
            AssistantToolCall call,
            CancellationToken cancellationToken)
        {
            var settings = await _tenantSettings.GetAsync(context.OrganizationId, cancellationToken).ConfigureAwait(false);
            if (_securityDispatcher != null)
            {
                var security = _securityDispatcher.Execute(context, call.Name, call.ArgumentsJson);
                if (security == null || !security.Ok)
                {
                    return new AssistantDispatchResult
                    {
                        Status = AssistantDispatchStatus.Denied,
                        DenyCode = security == null ? "forbidden" : security.Code,
                        DenyMessage = security == null ? "Tool blocked." : security.Summary
                    };
                }
            }

            var prepared = _gatekeeper.TryPrepare(context, call, settings.Mode, settings.AllowedRoleIds);
            if (prepared.Status == AssistantDispatchStatus.Denied)
            {
                return prepared;
            }

            IAssistantTool tool;
            if (!_catalog.TryGet(call.Name, out tool))
            {
                return new AssistantDispatchResult
                {
                    Status = AssistantDispatchStatus.Denied,
                    DenyCode = "unknown_tool",
                    DenyMessage = "Unknown tool."
                };
            }

            var argumentsJson = call.ArgumentsJson;
            AssistantToolDescriptor descriptor;
            _registry.TryGet(call.Name, out descriptor);
            var isWrite = descriptor != null && AssistantToolInvoker.IsWriteKind(descriptor.Kind);
            if (isWrite)
            {
                var preview = await _gatekeeper.PreviewAsync(tool, context, argumentsJson, cancellationToken).ConfigureAwait(false);
                var pending = await _pendingActions.CreatePreviewAsync(
                    context,
                    conversationId,
                    new AssistantToolCall { Name = call.Name, ArgumentsJson = argumentsJson },
                    preview,
                    cancellationToken).ConfigureAwait(false);

                return new AssistantDispatchResult
                {
                    Status = AssistantDispatchStatus.AwaitingConfirmation,
                    PendingPreview = pending
                };
            }

            var result = await _gatekeeper.ExecuteAsync(tool, context, argumentsJson, cancellationToken).ConfigureAwait(false);
            return new AssistantDispatchResult
            {
                Status = AssistantDispatchStatus.Executed,
                ToolResult = result
            };
        }
    }
}