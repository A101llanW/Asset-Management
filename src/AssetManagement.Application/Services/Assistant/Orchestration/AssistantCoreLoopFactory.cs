using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Services.Assistant.Ollama;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Application.Services.Assistant.Registry;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Domain.Entities;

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
            PendingActions.IAssistantPendingActionStore pendingStore,
            IAssistantAuditSink audit,
            IHelpBotFallback helpBot,
            IAssistantClock clock,
            OllamaOptions ollamaOptions,
            IOrganizationScopeService organizationScope,
            IUnitOfWork unitOfWork,
            IDistributedRateLimiter distributedRateLimiter)
        {
            if (organizationScope == null)
            {
                throw new System.ArgumentNullException(nameof(organizationScope));
            }

            if (unitOfWork == null)
            {
                throw new System.ArgumentNullException(nameof(unitOfWork));
            }

            if (distributedRateLimiter == null)
            {
                throw new System.ArgumentNullException(nameof(distributedRateLimiter));
            }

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
            var securityDispatcher = new AssetManagement.Application.Services.Assistant.Security.AssistantToolDispatcher(
                organizationScope,
                authorization,
                new TenantAssistantSettingsReader(unitOfWork),
                new AssistantAuditLogWriter(unitOfWork),
                new AssistantRateLimiter(distributedRateLimiter),
                unitOfWork);
            var dispatcher = new AssistantToolDispatcher(toolCatalog, registry, tenantSettings, gatekeeper, pendingActions, securityDispatcher);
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