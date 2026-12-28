using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Ollama;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantOrchestratorTests
    {
        private FixedTenantSettingsProvider _settings;
        private TestToolCatalog _catalog;
        private OllamaOptions _options;
        private AssistantExecutionContext _executionContext;

        [SetUp]
        public void SetUp()
        {
            _settings = new FixedTenantSettingsProvider();
            _catalog = new TestToolCatalog();
            _catalog.Register(new StubReadTool());
            _catalog.Register(new StubWriteTool());
            _options = new OllamaOptions { FastTag = "fast", AgentTag = "agent" };
            _executionContext = AssistantCoreLoopTestComposition.DefaultContext();
        }

        [Test]
        public async Task ModeOff_EmitsFallbackThenHelpBotDone_DoesNotCallOllama()
        {
            _settings.Settings.Mode = AssistantMode.Off;
            var ollama = new ScriptOllamaClient(new[] { new OllamaChatChunk { ContentDelta = "never", Done = true } });
            var orchestrator = Build(ollama);
            var sse = new ListAssistantSseWriter();

            await orchestrator.RunTurnAsync(new AssistantTurnRequest { ConversationId = AssistantTestConversations.OrchestratorConvText, UserMessage = "help" }, sse, CancellationToken.None);

            Assert.IsTrue(sse.Events.Any(x => x.Event == "fallback"));
            Assert.IsTrue(sse.Events.Any(x => x.Event == "delta"));
            Assert.IsTrue(sse.Events.Any(x => x.Event == "done"));
        }

        [Test]
        public async Task EmptyAllowedRoleIds_Forbidden()
        {
            _settings.Settings.AllowedRoleIds = new List<int>();
            var orchestrator = Build(new ScriptOllamaClient(new OllamaChatChunk[0]));
            var sse = new ListAssistantSseWriter();

            await orchestrator.RunTurnAsync(new AssistantTurnRequest { ConversationId = AssistantTestConversations.OrchestratorConvText, UserMessage = "hi" }, sse, CancellationToken.None);

            Assert.IsTrue(sse.Events.Any(x => x.Event == "error" && x.DataJson.Contains("forbidden")));
        }

        [Test]
        public async Task OllamaUnreachable_EmitsFallbackThenHelpBotDone()
        {
            var handler = new ThrowingOllamaHandler();
            var ollama = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://bad" }, handler);
            var orchestrator = Build(ollama);
            var sse = new ListAssistantSseWriter();

            await orchestrator.RunTurnAsync(new AssistantTurnRequest { ConversationId = AssistantTestConversations.OrchestratorConvText, UserMessage = "help" }, sse, CancellationToken.None);

            Assert.IsTrue(sse.Events.Any(x => x.Event == "fallback" && x.DataJson.Contains("ollama_unreachable")));
        }

        [Test]
        public async Task WriteTool_EmitsConfirmRequired_AndStopsWithoutExecute()
        {
            var write = new StubWriteTool();
            _catalog = new TestToolCatalog();
            _catalog.Register(write);
            var chunks = new[]
            {
                new OllamaChatChunk
                {
                    ToolCalls = new List<OllamaToolCall>
                    {
                        new OllamaToolCall { Function = new OllamaFunction { Name = "asset_assign", Arguments = "{}" } }
                    },
                    Done = true
                }
            };
            var orchestrator = Build(new ScriptOllamaClient(chunks));
            var sse = new ListAssistantSseWriter();

            await orchestrator.RunTurnAsync(new AssistantTurnRequest { ConversationId = AssistantTestConversations.OrchestratorConvText, UserMessage = "do write" }, sse, CancellationToken.None);

            Assert.IsTrue(sse.Events.Any(x => x.Event == "confirm_required"));
            Assert.AreEqual(0, write.ExecuteCount);
        }

        [Test]
        public async Task MaxToolSteps_Five_ThenErrorMaxToolSteps()
        {
            var toolCalls = new List<OllamaToolCall>();
            for (var i = 0; i < 6; i++)
            {
                toolCalls.Add(new OllamaToolCall { Function = new OllamaFunction { Name = "asset_search", Arguments = "{}" } });
            }

            var chunks = new[] { new OllamaChatChunk { ToolCalls = toolCalls, Done = true } };
            var orchestrator = Build(new ScriptOllamaClient(chunks));
            var sse = new ListAssistantSseWriter();

            await orchestrator.RunTurnAsync(new AssistantTurnRequest { ConversationId = AssistantTestConversations.OrchestratorConvText, UserMessage = "tools" }, sse, CancellationToken.None);

            Assert.IsTrue(sse.Events.Any(x => x.Event == "error" && x.DataJson.Contains("max_tool_steps")));
        }

        [Test]
        public async Task FastOnly_DoesNotDispatchTools()
        {
            _settings.Settings.ModelTier = ModelTier.FastOnly;
            var read = new StubReadTool();
            _catalog = new TestToolCatalog();
            _catalog.Register(read);
            var chunks = new[]
            {
                new OllamaChatChunk
                {
                    ToolCalls = new List<OllamaToolCall>
                    {
                        new OllamaToolCall { Function = new OllamaFunction { Name = "asset_search", Arguments = "{}" } }
                    },
                    Done = true
                }
            };
            var orchestrator = Build(new ScriptOllamaClient(chunks));
            var sse = new ListAssistantSseWriter();

            await orchestrator.RunTurnAsync(new AssistantTurnRequest { ConversationId = AssistantTestConversations.OrchestratorConvText, UserMessage = "tools" }, sse, CancellationToken.None);

            Assert.IsFalse(sse.Events.Any(x => x.Event == "tool_start"));
            Assert.AreEqual(0, read.ExecuteCount);
        }

        private IAssistantOrchestrator Build(IOllamaChatClient ollama)
        {
            var contextFactory = new Mock<IAssistantContextFactory>();
            contextFactory.Setup(x => x.Create()).Returns(_executionContext);

            var policy = new CatalogAllowListPolicy(_catalog.ListForMode(AssistantMode.Write, true).Select(x => x.Name));
            return AssistantCoreLoopTestComposition.CreateOrchestrator(
                contextFactory.Object,
                _settings,
                ollama,
                _catalog,
                policy,
                new InMemoryAssistantPendingActionStore(),
                new CollectingAuditSink(),
                new FixedAssistantClock(System.DateTime.UtcNow),
                _options);
        }

        private sealed class ThrowingOllamaHandler : System.Net.Http.HttpMessageHandler
        {
            protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken cancellationToken)
            {
                throw new System.Net.Http.HttpRequestException("connection refused");
            }
        }
    }
}