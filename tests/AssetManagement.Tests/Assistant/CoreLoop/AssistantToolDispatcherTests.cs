using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Domain.Entities;
using AssetManagement.Tests.Helpers;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantToolDispatcherTests
    {
        private AssistantExecutionContext _context;
        private TestToolCatalog _catalog;
        private FixedTenantSettingsProvider _settings;
        private AssetManagement.Application.Services.Assistant.Orchestration.AssistantToolDispatcher _dispatcher;
        private Mock<IAuthorizationService> _authorization;

        [SetUp]
        public void SetUp()
        {
            _context = AssistantCoreLoopTestComposition.DefaultContext();

            _catalog = new TestToolCatalog();
            var read = new StubReadTool();
            var write = new StubWriteTool();
            _catalog.Register(read);
            _catalog.Register(write);
            var registry = new TestToolRegistry();
            registry.Register(read, "Assets.View");
            registry.Register(write, "Assets.Edit");

            _settings = new FixedTenantSettingsProvider { Settings = { Mode = AssistantMode.Write, AllowedRoleIds = new List<int> { 2 } } };

            _authorization = new Mock<IAuthorizationService>();
            _authorization.Setup(x => x.HasPermission("user-1", "Assets.View")).Returns(true);
            _authorization.Setup(x => x.HasPermission("user-1", "Assets.Edit")).Returns(true);

            var policy = new CatalogAllowListPolicy(new[] { read.Name, write.Name });
            var gatekeeper = new AssistantToolGatekeeper(_catalog, registry, policy, new AssistantJsonSchemaValidator(), _authorization.Object);
            var pending = new AssistantPendingActionService(
                new InMemoryAssistantPendingActionStore(),
                _catalog,
                registry,
                gatekeeper,
                _settings,
                new CollectingAuditSink(),
                new FixedAssistantClock(System.DateTime.UtcNow));

            var security = AssistantCoreLoopTestComposition.CreateSecurityDispatcher(_authorization.Object);
            _dispatcher = new AssistantToolDispatcher(_catalog, registry, _settings, gatekeeper, pending, security);
        }

        [Test]
        public async Task UnknownTool_Denied()
        {
            var result = await _dispatcher.DispatchAsync(_context, AssistantTestConversations.Conv1Text, new AssistantToolCall { Name = "missing", ArgumentsJson = "{}" }, CancellationToken.None);
            Assert.AreEqual(AssistantDispatchStatus.Denied, result.Status);
            Assert.AreEqual("forbidden", result.DenyCode);
        }

        [Test]
        public async Task HardDenyList_DeniedBlocked()
        {
            var result = await _dispatcher.DispatchAsync(_context, AssistantTestConversations.Conv1Text, new AssistantToolCall { Name = "debug.eval", ArgumentsJson = "{}" }, CancellationToken.None);
            Assert.AreEqual(AssistantDispatchStatus.Denied, result.Status);
            Assert.AreEqual("forbidden", result.DenyCode);
        }

        [Test]
        public async Task ReadOnlyMode_WriteTool_Denied()
        {
            _settings.Settings.Mode = AssistantMode.ReadOnly;
            var dispatcher = BuildDispatcherWithTenantMode(AssetManagement.Application.Services.Assistant.Security.AssistantTenantModes.ReadOnly);
            var result = await dispatcher.DispatchAsync(_context, AssistantTestConversations.Conv1Text, new AssistantToolCall { Name = "asset_assign", ArgumentsJson = "{}" }, CancellationToken.None);
            Assert.AreEqual(AssistantDispatchStatus.Denied, result.Status);
            Assert.AreEqual("forbidden", result.DenyCode);
        }

        [Test]
        public async Task MissingPermission_Denied()
        {
            _authorization.Setup(x => x.HasPermission("user-1", "Assets.View")).Returns(false);
            var result = await _dispatcher.DispatchAsync(_context, AssistantTestConversations.Conv1Text, new AssistantToolCall { Name = "asset_search", ArgumentsJson = "{}" }, CancellationToken.None);
            Assert.AreEqual(AssistantDispatchStatus.Denied, result.Status);
            Assert.AreEqual("forbidden", result.DenyCode);
        }

        [Test]
        public async Task EmptyAllowedRoleIds_Forbidden()
        {
            _settings.Settings.AllowedRoleIds = new List<int>();
            var result = await _dispatcher.DispatchAsync(_context, AssistantTestConversations.Conv1Text, new AssistantToolCall { Name = "asset_search", ArgumentsJson = "{}" }, CancellationToken.None);
            Assert.AreEqual(AssistantDispatchStatus.Denied, result.Status);
            Assert.AreEqual("forbidden", result.DenyCode);
        }

        [Test]
        public async Task ForbiddenOrganizationId_Blocked()
        {
            var result = await _dispatcher.DispatchAsync(_context, AssistantTestConversations.Conv1Text, new AssistantToolCall { Name = "asset_assign", ArgumentsJson = "{\"organizationId\":99}" }, CancellationToken.None);
            Assert.AreEqual(AssistantDispatchStatus.Denied, result.Status);
            Assert.AreEqual("forbidden", result.DenyCode);
        }

        [Test]
        public async Task WriteTool_ValidArgs_CreatesPendingPreview_DoesNotExecute()
        {
            IAssistantTool writeTool;
            Assert.IsTrue(_catalog.TryGet("asset_assign", out writeTool));
            var write = (StubWriteTool)writeTool;
            var result = await _dispatcher.DispatchAsync(_context, AssistantTestConversations.Conv1Text, new AssistantToolCall { Name = "asset_assign", ArgumentsJson = "{}" }, CancellationToken.None);
            Assert.AreEqual(AssistantDispatchStatus.AwaitingConfirmation, result.Status);
            Assert.IsNotNull(result.PendingPreview.Token);
            Assert.AreEqual(0, write.ExecuteCount);
        }

        private AssetManagement.Application.Services.Assistant.Orchestration.AssistantToolDispatcher BuildDispatcherWithTenantMode(string tenantMode)
        {
            var catalog = new TestToolCatalog();
            var read = new StubReadTool();
            var write = new StubWriteTool();
            catalog.Register(read);
            catalog.Register(write);
            var registry = new TestToolRegistry();
            registry.Register(read, "Assets.View");
            registry.Register(write, "Assets.Edit");
            var gatekeeper = new AssistantToolGatekeeper(catalog, registry, new CatalogAllowListPolicy(new[] { read.Name, write.Name }), new AssistantJsonSchemaValidator(), _authorization.Object);
            var pending = new AssistantPendingActionService(
                new InMemoryAssistantPendingActionStore(),
                catalog,
                registry,
                gatekeeper,
                _settings,
                new CollectingAuditSink(),
                new FixedAssistantClock(System.DateTime.UtcNow));
            var uow = new AssetManagement.Tests.Helpers.FakeUnitOfWork();
            uow.Seed(new AssetManagement.Domain.Entities.TenantAssistantSettings
            {
                OrganizationId = 1,
                Mode = tenantMode,
                AllowedRoleIdsJson = "[2]",
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            });
            var limiter = new Mock<IDistributedRateLimiter>();
            limiter.Setup(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<System.TimeSpan>())).Returns(true);
            var security = new AssetManagement.Application.Services.Assistant.Security.AssistantToolDispatcher(
                new AssetManagement.Tests.Helpers.FakeOrganizationScopeService(organizationId: 1),
                _authorization.Object,
                new AssetManagement.Application.Services.Assistant.Security.TenantAssistantSettingsReader(uow),
                new AssetManagement.Application.Services.Assistant.Security.AssistantAuditLogWriter(uow),
                new AssetManagement.Application.Services.Assistant.Security.AssistantRateLimiter(limiter.Object),
                uow);
            return new AssetManagement.Application.Services.Assistant.Orchestration.AssistantToolDispatcher(catalog, registry, _settings, gatekeeper, pending, security);
        }
    }
}