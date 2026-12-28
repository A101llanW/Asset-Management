using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.PendingActions;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantToolDispatcher : IAssistantToolDispatcher
    {
        private readonly IAssistantToolCatalog _catalog;
        private readonly IAssistantTenantSettingsProvider _tenantSettings;
        private readonly AssistantToolGatekeeper _gatekeeper;
        private readonly IAssistantPendingActionService _pendingActions;

        public AssistantToolDispatcher(
            IAssistantToolCatalog catalog,
            IAssistantTenantSettingsProvider tenantSettings,
            AssistantToolGatekeeper gatekeeper,
            IAssistantPendingActionService pendingActions)
        {
            _catalog = catalog;
            _tenantSettings = tenantSettings;
            _gatekeeper = gatekeeper;
            _pendingActions = pendingActions;
        }

        public async Task<AssistantDispatchResult> DispatchAsync(
            AssistantExecutionContext context,
            string conversationId,
            AssistantToolCall call,
            CancellationToken cancellationToken)
        {
            var settings = await _tenantSettings.GetAsync(context.OrganizationId, cancellationToken).ConfigureAwait(false);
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

            var argumentsJson = AssistantToolGatekeeper.SanitizeArguments(call.ArgumentsJson);
            if (tool.IsWrite)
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