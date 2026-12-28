using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Services.Assistant.Ollama;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.PendingActions;
using Moq;

namespace AssetManagement.Tests.Assistant.CoreLoop.Support
{
    internal sealed class ListAssistantSseWriter : IAssistantSseWriter
    {
        public IList<AssistantSseEvent> Events { get; } = new List<AssistantSseEvent>();

        public Task WriteAsync(AssistantSseEvent evt, CancellationToken cancellationToken)
        {
            Events.Add(evt);
            return Task.CompletedTask;
        }
    }

    internal sealed class FixedAssistantClock : IAssistantClock
    {
        public FixedAssistantClock(DateTime utcNow)
        {
            UtcNow = utcNow;
        }

        public DateTime UtcNow { get; set; }
    }

    internal sealed class FixedTenantSettingsProvider : IAssistantTenantSettingsProvider
    {
        public AssistantTenantSettings Settings { get; set; } = new AssistantTenantSettings
        {
            OrganizationId = 1,
            Mode = AssistantMode.Write,
            ModelTier = ModelTier.FastAndAgent,
            AllowedRoleIds = new List<int> { 2 }
        };

        public Task<AssistantTenantSettings> GetAsync(int organizationId, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AssistantTenantSettings
            {
                OrganizationId = organizationId,
                Mode = Settings.Mode,
                ModelTier = Settings.ModelTier,
                AllowedRoleIds = Settings.AllowedRoleIds ?? new List<int>()
            });
        }
    }

    internal sealed class CatalogAllowListPolicy : IAssistantToolPolicy
    {
        private readonly HashSet<string> _names;

        public CatalogAllowListPolicy(IEnumerable<string> names)
        {
            _names = new HashSet<string>(names ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }

        public bool IsHardDenied(string toolName)
        {
            return string.Equals(toolName, "debug.eval", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsAllowListed(string toolName)
        {
            return _names.Contains(toolName);
        }
    }

    internal sealed class CollectingAuditSink : IAssistantAuditSink
    {
        public IList<AssistantAuditEntry> Entries { get; } = new List<AssistantAuditEntry>();

        public Task WriteAsync(AssistantAuditEntry entry, CancellationToken cancellationToken)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }

    internal sealed class FixedServerIdentity : IAssistantServerIdentity
    {
        public string UserId { get; set; } = "user-1";

        public int? OrganizationId { get; set; } = 1;

        public string TenantSlug { get; set; } = "nanosoft";

        public string ImpersonatedByUserId { get; set; }

        public int? ImpersonationRequestId { get; set; }

        public string ImpersonationStamp { get; set; } = AssistantImpersonationStamp.None;
    }

    internal sealed class StubReadTool : IAssistantTool
    {
        public string Name { get; set; } = "read.echo";

        public bool IsWrite { get; set; }

        public string PermissionCode { get; set; } = "Assets.View";

        public string JsonSchema { get; set; } = "{}";

        public int ExecuteCount { get; private set; }

        public Task<AssistantToolPreview> PreviewAsync(AssistantExecutionContext context, string argumentsJson, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AssistantToolPreview { Summary = "preview", DetailsJson = argumentsJson });
        }

        public Task<AssistantToolResult> ExecuteAsync(AssistantExecutionContext context, string argumentsJson, CancellationToken cancellationToken)
        {
            ExecuteCount++;
            return Task.FromResult(new AssistantToolResult { Ok = true, ResultJson = argumentsJson });
        }
    }

    internal sealed class StubWriteTool : IAssistantTool
    {
        public string Name { get; set; } = "write.sample";

        public bool IsWrite { get { return true; } }

        public string PermissionCode { get; set; } = "Assets.Edit";

        public string JsonSchema { get; set; } = "{}";

        public int ExecuteCount { get; private set; }

        public string PreviewDetails { get; set; } = "{\"action\":\"write\"}";

        public Task<AssistantToolPreview> PreviewAsync(AssistantExecutionContext context, string argumentsJson, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AssistantToolPreview { Summary = "Will write", DetailsJson = PreviewDetails });
        }

        public Task<AssistantToolResult> ExecuteAsync(AssistantExecutionContext context, string argumentsJson, CancellationToken cancellationToken)
        {
            ExecuteCount++;
            return Task.FromResult(new AssistantToolResult { Ok = true, ResultJson = "{\"written\":true}" });
        }
    }

    internal sealed class TestToolCatalog : IAssistantToolCatalog
    {
        private readonly Dictionary<string, IAssistantTool> _tools =
            new Dictionary<string, IAssistantTool>(StringComparer.OrdinalIgnoreCase);

        public void Register(IAssistantTool tool)
        {
            _tools[tool.Name] = tool;
        }

        public bool TryGet(string name, out IAssistantTool tool)
        {
            return _tools.TryGetValue(name, out tool);
        }

        public IReadOnlyList<IAssistantTool> ListForMode(AssistantMode mode, bool toolsEnabled)
        {
            if (!toolsEnabled || mode == AssistantMode.Off)
            {
                return new IAssistantTool[0];
            }

            return _tools.Values.Where(t => !t.IsWrite || mode == AssistantMode.Write).ToList();
        }
    }

    internal sealed class ScriptOllamaClient : IOllamaChatClient
    {
        private readonly Queue<OllamaChatChunk> _chunks;
        private readonly bool _reachable;

        public ScriptOllamaClient(IEnumerable<OllamaChatChunk> chunks, bool reachable = true)
        {
            _chunks = new Queue<OllamaChatChunk>(chunks ?? Enumerable.Empty<OllamaChatChunk>());
            _reachable = reachable;
        }

        public Task<bool> IsReachableAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(_reachable);
        }

        public async IAsyncEnumerable<OllamaChatChunk> ChatStreamAsync(
            OllamaChatRequest request,
            OllamaTimeouts timeouts,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var chunk in _chunks)
            {
                yield return chunk;
            }

            await Task.CompletedTask;
        }
    }

    internal static class AssistantCoreLoopTestComposition
    {
        public static IAuthorizationService CreateAuthorization(bool allowAll = true)
        {
            var auth = new Mock<IAuthorizationService>();
            auth.Setup(x => x.HasPermission(It.IsAny<string>(), It.IsAny<string>())).Returns(allowAll);
            return auth.Object;
        }

        public static AssistantExecutionContext DefaultContext(int roleId = 2)
        {
            var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return new AssistantExecutionContext
            {
                UserId = "user-1",
                OrganizationId = 1,
                TenantSlug = "nanosoft",
                RoleId = roleId,
                TenantMode = AssistantMode.Write,
                ImpersonationStamp = AssistantImpersonationStamp.None,
                BypassDepartmentScope = true,
                DenyDepartmentScope = false,
                CorrelationId = "corr-1",
                IsConfirmed = false,
                UtcNow = now
            };
        }

        public static IAssistantOrchestrator CreateOrchestrator(
            IAssistantContextFactory contextFactory,
            FixedTenantSettingsProvider settings,
            IOllamaChatClient ollama,
            TestToolCatalog catalog,
            IAssistantToolPolicy policy,
            IAssistantPendingActionStore store,
            CollectingAuditSink audit,
            FixedAssistantClock clock,
            OllamaOptions options,
            IAuthorizationService authorization = null)
        {
            var schema = new AssistantJsonSchemaValidator();
            return AssistantCoreLoopFactory.Create(
                contextFactory,
                settings,
                new ModelRouter(options),
                ollama,
                catalog,
                policy,
                schema,
                authorization ?? CreateAuthorization(),
                store,
                audit,
                new StaticHelpBotFallback(),
                clock,
                options);
        }
    }
}