using System;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Services.Assistant.Ollama;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Domain.Entities;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using AssetManagement.Tests.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantIntegrationAdversarialTests
    {
        [Test]
        public void T1_CrossTenantAssetId_Lookup_IsDeniedAsNotFound()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new TenantAssistantSettings
            {
                OrganizationId = 1,
                Mode = AssistantTenantModes.ReadOnly,
                AllowedRoleIdsJson = "[1]",
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            });
            uow.Seed(new Asset
            {
                Id = 99,
                OrganizationId = 2,
                AssetTag = "OTHER-ORG",
                IsActive = true,
                DepartmentId = 1,
                CategoryId = 1,
                AssetTypeId = 1,
                SupplierId = 1,
                CurrentStatus = AssetManagement.Domain.Enums.AssetStatus.InStore,
                CreatedAt = DateTime.UtcNow
            });

            var dispatcher = BuildSecurityDispatcher(uow);
            var result = dispatcher.Execute(Context(1), "asset_get", "{\"assetId\":99}");
            Assert.IsFalse(result.Ok);
            Assert.AreEqual("not_found", result.Code);
            StringAssert.Contains("not found", result.Summary.ToLowerInvariant());
        }

        [Test]
        public void T18_ModelSuppliedOrganizationId_InArguments_IsBlockedBySecurityDispatcher()
        {
            var dispatcher = BuildSecurityDispatcher();
            var result = dispatcher.Execute(Context(1), "asset_get", "{\"organizationId\":99,\"assetId\":1}");
            Assert.IsFalse(result.Ok);
        }

        [Test]
        public void T12_ConcurrentTryClaim_OnlyOneThreadWins()
        {
            var store = new AssetManagement.Application.Services.Assistant.Security.InMemoryAssistantPendingActionStore();
            var id = Guid.NewGuid();
            store.Seed(new AssetManagement.Domain.Entities.AssistantPendingAction
            {
                Id = id,
                OrganizationId = 1,
                UserId = "user-1",
                ConversationId = Guid.NewGuid(),
                ToolName = "asset_assign",
                PayloadJson = "{}",
                PayloadSha256 = "ABCD",
                TokenHash = "ABCD",
                Status = "Pending",
                IdempotencyKey = "k-concurrent",
                ImpersonationStamp = AssistantImpersonationStamp.None,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
            });

            var wins = 0;
            var threads = new Thread[8];
            for (var i = 0; i < threads.Length; i++)
            {
                threads[i] = new Thread(() =>
                {
                    if (store.TryClaim(id, 1, "user-1"))
                    {
                        Interlocked.Increment(ref wins);
                    }
                });
            }

            foreach (var thread in threads)
            {
                thread.Start();
            }

            foreach (var thread in threads)
            {
                thread.Join();
            }

            Assert.AreEqual(1, wins);
        }

        [Test]
        public void T3_InactiveRouteOrganization_IsBlockedByTenantGuard()
        {
            var guard = BuildGuardForOrg(42);
            var result = guard.Evaluate(new AssistantGuardRequest
            {
                UserId = "user-1",
                RouteTenantSlug = "acme",
                RouteOrganizationId = 42,
                RouteOrganizationIsActive = false
            });

            Assert.IsFalse(result.Allowed);
            Assert.AreEqual("assistant_requires_company_context", result.Code);
        }

        [Test]
        public void T3b_SessionImpersonatedOrganizationIdMismatch_IsBlockedByTenantGuard()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new ImpersonationRequest
            {
                Id = 7,
                OrganizationId = 42,
                Status = ImpersonationRequestStatus.Active,
                ExpiryDate = DateTime.UtcNow.AddHours(1)
            });

            var guard = new AssistantTenantGuard(
                new FakeOrganizationScopeService(organizationId: 42, platformAdmin: true, impersonating: true),
                new FakeCurrentUserContext("admin-1"),
                UsersWithRole(2, "admin-1"),
                new NoOpDepartmentScopeService(),
                uow,
                SettingsReader(uow, 42, "[2]"));

            var result = guard.Evaluate(new AssistantGuardRequest
            {
                UserId = "admin-1",
                RouteTenantSlug = "acme",
                RouteOrganizationId = 42,
                RouteOrganizationIsActive = true,
                SessionImpersonationRequestId = 7,
                SessionImpersonatedOrganizationId = 99
            });

            Assert.IsFalse(result.Allowed);
            Assert.AreEqual("assistant_requires_company_context", result.Code);
        }

        [Test]
        public async Task T10_Confirm_ReChecksPermission_OnExecute()
        {
            var store = new AssetManagement.Application.Services.Assistant.PendingActions.InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var registry = new TestToolRegistry();
            registry.Register(write, "Assets.Assign");
            var auth = new PermissionToggleAuthorization("Assets.Assign", allow: true);
            var gatekeeper = new AssistantToolGatekeeper(
                catalog,
                registry,
                new CatalogAllowListPolicy(new[] { write.Name }),
                new AssistantJsonSchemaValidator(),
                auth);
            var service = new AssistantPendingActionService(
                store,
                catalog,
                registry,
                gatekeeper,
                new FixedTenantSettingsProvider(),
                new CollectingAuditSink(),
                new FixedAssistantClock(DateTime.UtcNow));

            var context = AssistantCoreLoopTestComposition.DefaultContext();
            var toolPreview = AssistantToolInvoker.ToToolPreview(write.Preview(context, "{}"));
            var preview = await service.CreatePreviewAsync(
                context,
                AssistantTestConversations.Conv1Text,
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                toolPreview,
                CancellationToken.None);

            auth.Allow = false;
            Assert.IsTrue(preview.Token != null);
            var confirm = await service.ConfirmAndExecuteAsync(
                context,
                new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token },
                CancellationToken.None);

            Assert.IsFalse(confirm.Succeeded);
        }

        [Test]
        public async Task T11_Confirm_ReChecksDepartmentScope_OnExecute()
        {
            var store = new AssetManagement.Application.Services.Assistant.PendingActions.InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var registry = new TestToolRegistry();
            registry.Register(write, "Assets.Assign");
            var auth = new PermissionToggleAuthorization("Assets.Assign", allow: true);
            var gatekeeper = new AssistantToolGatekeeper(
                catalog,
                registry,
                new CatalogAllowListPolicy(new[] { write.Name }),
                new AssistantJsonSchemaValidator(),
                auth);
            var clock = new FixedAssistantClock(DateTime.UtcNow);
            var service = new AssistantPendingActionService(
                store,
                catalog,
                registry,
                gatekeeper,
                new FixedTenantSettingsProvider(),
                new CollectingAuditSink(),
                clock);

            var previewContext = AssistantCoreLoopTestComposition.DefaultContext() with { DenyDepartmentScope = false, BypassDepartmentScope = true };
            var toolPreview = AssistantToolInvoker.ToToolPreview(write.Preview(previewContext, "{}"));
            var preview = await service.CreatePreviewAsync(
                previewContext,
                AssistantTestConversations.Conv1Text,
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                toolPreview,
                CancellationToken.None);

            var confirmContext = previewContext with { DenyDepartmentScope = true };
            var confirm = await service.ConfirmAndExecuteAsync(
                confirmContext,
                new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token },
                CancellationToken.None);

            Assert.IsFalse(confirm.Succeeded);
            Assert.AreEqual("department_scope", confirm.ErrorCode);
            Assert.AreEqual(0, write.ExecuteCount);
        }

        [Test]
        public async Task T13_Confirm_ExpiredPendingAction_IsRejected()
        {
            var store = new AssetManagement.Application.Services.Assistant.PendingActions.InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var registry = new TestToolRegistry();
            registry.Register(write, "Assets.Assign");
            var gatekeeper = new AssistantToolGatekeeper(
                catalog,
                registry,
                new CatalogAllowListPolicy(new[] { write.Name }),
                new AssistantJsonSchemaValidator(),
                new PermissionToggleAuthorization("Assets.Assign", allow: true));
            var clock = new FixedAssistantClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var service = new AssistantPendingActionService(
                store,
                catalog,
                registry,
                gatekeeper,
                new FixedTenantSettingsProvider(),
                new CollectingAuditSink(),
                clock);

            var context = AssistantCoreLoopTestComposition.DefaultContext() with { UtcNow = clock.UtcNow };
            var toolPreview = AssistantToolInvoker.ToToolPreview(write.Preview(context, "{}"));
            var preview = await service.CreatePreviewAsync(
                context,
                AssistantTestConversations.Conv1Text,
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                toolPreview,
                CancellationToken.None);

            clock.UtcNow = clock.UtcNow.Add(AssistantPendingActionService.PendingTtl).AddSeconds(1);
            var confirm = await service.ConfirmAndExecuteAsync(
                context with { UtcNow = clock.UtcNow },
                new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token },
                CancellationToken.None);

            Assert.IsFalse(confirm.Succeeded);
            Assert.AreEqual("already_used_or_expired", confirm.ErrorCode);
        }

        [Test]
        public async Task T36_Confirm_PayloadSha256Tamper_IsRejected()
        {
            var store = new AssetManagement.Application.Services.Assistant.PendingActions.InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var registry = new TestToolRegistry();
            registry.Register(write, "Assets.Assign");
            var gatekeeper = new AssistantToolGatekeeper(
                catalog,
                registry,
                new CatalogAllowListPolicy(new[] { write.Name }),
                new AssistantJsonSchemaValidator(),
                new PermissionToggleAuthorization("Assets.Assign", allow: true));
            var service = new AssistantPendingActionService(
                store,
                catalog,
                registry,
                gatekeeper,
                new FixedTenantSettingsProvider(),
                new CollectingAuditSink(),
                new FixedAssistantClock(DateTime.UtcNow));

            var context = AssistantCoreLoopTestComposition.DefaultContext();
            var toolPreview = AssistantToolInvoker.ToToolPreview(write.Preview(context, "{}"));
            var preview = await service.CreatePreviewAsync(
                context,
                AssistantTestConversations.Conv1Text,
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                toolPreview,
                CancellationToken.None);

            var tokenBytes = AssistantConfirmToken.FromBase64Url(preview.Token);
            var tokenHash = AssistantPayloadHasher.HashToken(tokenBytes);
            store.TestOnly_MutatePayloadJson(tokenHash, "{\"assetId\":99}");

            var confirm = await service.ConfirmAndExecuteAsync(
                context,
                new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token },
                CancellationToken.None);

            Assert.IsFalse(confirm.Succeeded);
            Assert.AreEqual("payload_mismatch", confirm.ErrorCode);
        }

        [Test]
        public async Task Ollama_ParseToolCalls_NativeObjectArguments_DoesNotThrow()
        {
            var body = "{\"message\":{\"tool_calls\":[{\"function\":{\"name\":\"read.echo\",\"arguments\":{\"assetId\":1}}}]},\"done\":true}\n";
            var handler = new OllamaChatClientTests_Access.StubHandler(System.Net.HttpStatusCode.OK, body);
            var client = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://ollama.test" }, handler);
            OllamaToolCall capture = null;
            await foreach (var chunk in client.ChatStreamAsync(
                new OllamaChatRequest { Model = "fast", Stream = true, Messages = new System.Collections.Generic.List<OllamaChatMessage>() },
                new OllamaTimeouts(5000, 5000, 5000),
                CancellationToken.None))
            {
                if (chunk.ToolCalls != null && chunk.ToolCalls.Count > 0)
                {
                    capture = chunk.ToolCalls[0];
                }
            }

            Assert.IsNotNull(capture);
            StringAssert.Contains("assetId", capture.Function.Arguments);
        }

        private static AssistantTenantGuard BuildGuardForOrg(int orgId)
        {
            var uow = new FakeUnitOfWork();
            return new AssistantTenantGuard(
                new FakeOrganizationScopeService(organizationId: orgId),
                new FakeCurrentUserContext("user-1"),
                UsersWithRole(2, "user-1"),
                new NoOpDepartmentScopeService(),
                uow,
                SettingsReader(uow, orgId, "[2]"));
        }

        private static FakeUserService UsersWithRole(int roleId, string userId)
        {
            var users = new FakeUserService();
            users.Seed(new AssetManagement.Application.ViewModels.UserVm { Id = userId, RoleId = roleId, IsActive = true });
            return users;
        }

        private static TenantAssistantSettingsReader SettingsReader(FakeUnitOfWork uow, int orgId, string rolesJson)
        {
            uow.Seed(new TenantAssistantSettings
            {
                OrganizationId = orgId,
                Mode = AssistantTenantModes.Write,
                AllowedRoleIdsJson = rolesJson,
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            });
            return new TenantAssistantSettingsReader(uow);
        }

        private static AssetManagement.Application.Services.Assistant.Security.AssistantToolDispatcher BuildSecurityDispatcher(FakeUnitOfWork uow = null)
        {
            uow = uow ?? new FakeUnitOfWork();
            uow.Seed(new TenantAssistantSettings
            {
                OrganizationId = 1,
                Mode = AssistantTenantModes.ReadOnly,
                AllowedRoleIdsJson = "[1]",
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            });
            var limiter = new Mock<IDistributedRateLimiter>();
            limiter.Setup(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<TimeSpan>())).Returns(true);
            return new AssetManagement.Application.Services.Assistant.Security.AssistantToolDispatcher(
                new FakeOrganizationScopeService(organizationId: 1),
                new NoOpAuthorizationService(),
                new TenantAssistantSettingsReader(uow),
                new AssistantAuditLogWriter(uow),
                new AssistantRateLimiter(limiter.Object),
                uow);
        }

        private static AssistantExecutionContext Context(int orgId)
        {
            return AssistantExecutionContext.FromServer(
                "user-1",
                orgId,
                null,
                true,
                false,
                false,
                "corr-1",
                false,
                null,
                DateTime.UtcNow,
                "tenant",
                1,
                AssistantTenantModes.ReadOnly,
                null,
                null,
                AssistantImpersonationStamp.None);
        }

        private sealed class PermissionToggleAuthorization : IAuthorizationService
        {
            private readonly string _code;

            public PermissionToggleAuthorization(string code, bool allow)
            {
                _code = code;
                Allow = allow;
            }

            public bool Allow { get; set; }

            public bool HasPermission(string userId, string permissionCode)
            {
                return string.Equals(permissionCode, _code, StringComparison.OrdinalIgnoreCase) && Allow;
            }
        }
    }

    internal static class OllamaChatClientTests_Access
    {
        public sealed class StubHandler : System.Net.Http.HttpMessageHandler
        {
            private readonly System.Net.HttpStatusCode _status;
            private readonly string _body;

            public StubHandler(System.Net.HttpStatusCode status, string body)
            {
                _status = status;
                _body = body;
            }

            protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new System.Net.Http.HttpResponseMessage(_status)
                {
                    Content = new System.Net.Http.StringContent(_body, System.Text.Encoding.UTF8, "application/json")
                });
            }
        }
    }
}