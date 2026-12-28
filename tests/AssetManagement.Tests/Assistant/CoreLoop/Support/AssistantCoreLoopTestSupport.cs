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
using AssetManagement.Application.Services.Assistant.Registry;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Domain.Entities;
using AssetManagement.Tests.Helpers;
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

    internal static class AssistantTestConversations
    {
        public static readonly Guid Conv1 = new Guid("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

        public static readonly Guid OrchestratorConv = new Guid("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        public static string Conv1Text
        {
            get { return Conv1.ToString("D"); }
        }

        public static string OrchestratorConvText
        {
            get { return OrchestratorConv.ToString("D"); }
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

        public bool RouteOrganizationIsActive { get; set; } = true;

        public int? SessionImpersonatedOrganizationId { get; set; }
    }

    internal sealed class StubReadTool : IAssistantTool
    {
        public string Name { get; set; } = "asset_search";

        public string Description { get; set; } = "Echo read tool";

        public AssistantToolKind Kind { get; set; } = AssistantToolKind.Read;

        public string ParametersJsonSchema { get; set; } = "{}";

        public int ExecuteCount { get; private set; }

        public AssistantToolResult Execute(AssistantExecutionContext context, string argumentsJson)
        {
            ExecuteCount++;
            return AssistantToolResult.Ok(argumentsJson);
        }
    }

    internal sealed class StubWriteTool : IAssistantWriteTool
    {
        public string Name { get; set; } = "asset_assign";

        public string Description { get; set; } = "Sample write tool";

        public AssistantToolKind Kind
        {
            get { return AssistantToolKind.Write; }
        }

        public string ParametersJsonSchema { get; set; } = "{}";

        public int ExecuteCount { get; private set; }

        public string PreviewDetails { get; set; } = "{\"action\":\"write\"}";

        public AssistantToolResult Preview(AssistantExecutionContext context, string argumentsJson)
        {
            return AssistantToolResult.Confirm(new AssistantWritePreview
            {
                ToolName = Name,
                SummaryLines = new[] { "Will write" }
            });
        }

        public AssistantToolResult ExecuteConfirmed(AssistantExecutionContext context, string argumentsJson)
        {
            ExecuteCount++;
            return AssistantToolResult.Ok("{\"written\":true}");
        }

        public AssistantToolResult Execute(AssistantExecutionContext context, string argumentsJson)
        {
            return Preview(context, argumentsJson);
        }
    }

    internal sealed class TestToolRegistry : IAssistantToolRegistry
    {
        private readonly Dictionary<string, AssistantToolDescriptor> _descriptors =
            new Dictionary<string, AssistantToolDescriptor>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<string> AllowedToolNames
        {
            get { return new List<string>(_descriptors.Keys); }
        }

        public void Register(IAssistantTool tool, string permission)
        {
            _descriptors[tool.Name] = new AssistantToolDescriptor
            {
                Name = tool.Name,
                Description = tool.Description,
                Kind = tool.Kind,
                RequiredPermission = permission,
                ParametersJsonSchema = tool.ParametersJsonSchema
            };
        }

        public bool IsAllowed(string toolName)
        {
            return _descriptors.ContainsKey(toolName);
        }

        public bool TryGet(string toolName, out AssistantToolDescriptor descriptor)
        {
            return _descriptors.TryGetValue(toolName, out descriptor);
        }

        public AssistantToolResult ValidateArguments(string toolName, string argumentsJson)
        {
            AssistantToolDescriptor descriptor;
            if (!TryGet(toolName, out descriptor))
            {
                return AssistantToolResult.Fail(AssistantToolResultCode.Invalid, "Unknown tool.");
            }

            return AssistantToolSchemaValidator.Validate(descriptor.ParametersJsonSchema, argumentsJson);
        }

        public string ExportOllamaToolsJson()
        {
            return "[]";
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

            return _tools.Values.Where(t => t.Kind != AssistantToolKind.Write && t.Kind != AssistantToolKind.MultiStep || mode == AssistantMode.Write).ToList();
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
                TenantMode = AssistantTenantModes.Write,
                ImpersonationStamp = AssistantImpersonationStamp.None,
                BypassDepartmentScope = true,
                DenyDepartmentScope = false,
                CorrelationId = "corr-1",
                IsConfirmed = false,
                UtcNow = now
            };
        }

        public static TestToolRegistry BuildRegistry(TestToolCatalog catalog, params (IAssistantTool tool, string permission)[] extras)
        {
            var registry = new TestToolRegistry();
            foreach (var tool in catalog.ListForMode(AssistantMode.Write, true))
            {
                var permission = tool.Kind == AssistantToolKind.Write ? "Assets.Edit" : "Assets.View";
                registry.Register(tool, permission);
            }

            if (extras != null)
            {
                foreach (var pair in extras)
                {
                    registry.Register(pair.tool, pair.permission);
                }
            }

            return registry;
        }

        public static AssetManagement.Application.Services.Assistant.Security.AssistantToolDispatcher CreateSecurityDispatcher(IAuthorizationService authorization)
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new TenantAssistantSettings
            {
                OrganizationId = 1,
                Mode = AssistantTenantModes.Write,
                AllowedRoleIdsJson = "[2]",
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            });
            var limiter = new Mock<IDistributedRateLimiter>();
            limiter.Setup(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<TimeSpan>())).Returns(true);
            return new AssetManagement.Application.Services.Assistant.Security.AssistantToolDispatcher(
                new FakeOrganizationScopeService(organizationId: 1),
                authorization,
                new TenantAssistantSettingsReader(uow),
                new AssistantAuditLogWriter(uow),
                new AssistantRateLimiter(limiter.Object),
                uow);
        }

        public static IAssistantOrchestrator CreateOrchestrator(
            IAssistantContextFactory contextFactory,
            FixedTenantSettingsProvider settings,
            IOllamaChatClient ollama,
            TestToolCatalog catalog,
            IAssistantToolPolicy policy,
            AssetManagement.Application.Services.Assistant.PendingActions.IAssistantPendingActionStore store,
            CollectingAuditSink audit,
            FixedAssistantClock clock,
            OllamaOptions options,
            IAuthorizationService authorization = null)
        {
            var schema = new AssistantJsonSchemaValidator();
            var registry = BuildRegistry(catalog);
            var auth = authorization ?? CreateAuthorization();
            var uow = new FakeUnitOfWork();
            uow.Seed(new TenantAssistantSettings
            {
                OrganizationId = 1,
                Mode = AssistantTenantModes.Write,
                AllowedRoleIdsJson = "[2]",
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            });
            var limiter = new Mock<IDistributedRateLimiter>();
            limiter.Setup(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<TimeSpan>())).Returns(true);
            return AssistantCoreLoopFactory.Create(
                contextFactory,
                settings,
                new ModelRouter(options),
                ollama,
                catalog,
                registry,
                policy,
                schema,
                auth,
                store,
                audit,
                new StaticHelpBotFallback(),
                clock,
                options,
                new FakeOrganizationScopeService(organizationId: 1),
                uow,
                limiter.Object);
        }
    }
}