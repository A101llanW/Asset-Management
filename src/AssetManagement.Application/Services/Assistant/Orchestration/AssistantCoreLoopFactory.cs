using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Services.Assistant.Ollama;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Application.Services.Assistant.Registry;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public static class AssistantCoreLoopFactory
    {
        public static IAssistantOrchestrator Create(
            IAssistantContextFactory contextFactory,
            IAssistantTenantSettingsProvider tenantSettings,
            IModelRouter modelRouter,
            IOllamaChatClient ollama,
            IAssistantToolCatalog toolCatalog,
            IAssistantToolRegistry toolRegistry,
            IAssistantToolPolicy toolPolicy,
            IAssistantToolSchemaValidator schemaValidator,
            IAuthorizationService authorization,
            IAssistantPendingActionStore pendingStore,
            IAssistantAuditSink audit,
            IHelpBotFallback helpBot,
            IAssistantClock clock,
            OllamaOptions ollamaOptions)
        {
            var registry = toolRegistry ?? new AssistantToolRegistry();
            var gatekeeper = new AssistantToolGatekeeper(toolCatalog, registry, toolPolicy, schemaValidator, authorization);
            var pendingActions = new AssistantPendingActionService(
                pendingStore,
                toolCatalog,
                registry,
                gatekeeper,
                tenantSettings,
                audit,
                clock);
            var dispatcher = new AssistantToolDispatcher(toolCatalog, registry, tenantSettings, gatekeeper, pendingActions);
            return new AssistantOrchestrator(
                contextFactory,
                tenantSettings,
                modelRouter,
                ollama,
                toolCatalog,
                dispatcher,
                pendingActions,
                helpBot,
                ollamaOptions);
        }
    }
}