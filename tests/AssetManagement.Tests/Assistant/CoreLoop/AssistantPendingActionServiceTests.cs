using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantPendingActionServiceTests
    {
        [Test]
        public async Task Confirm_Success_ExecutesOnce_AndWritesAudit()
        {
            var store = new InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var settings = new FixedTenantSettingsProvider();
            var audit = new CollectingAuditSink();
            var clock = new FixedAssistantClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var policy = new CatalogAllowListPolicy(new[] { write.Name });
            var gatekeeper = new AssistantToolGatekeeper(catalog, policy, new AssistantJsonSchemaValidator());
            var service = new AssistantPendingActionService(store, catalog, gatekeeper, settings, audit, clock);

            var context = BuildContext();
            var preview = await service.CreatePreviewAsync(
                context,
                "conv-1",
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                new AssistantToolPreview { Summary = "Will write", DetailsJson = write.PreviewDetails },
                CancellationToken.None);

            var confirm = await service.ConfirmAndExecuteAsync(
                context,
                new AssistantConfirmRequest { ConversationId = "conv-1", Token = preview.Token },
                CancellationToken.None);

            Assert.IsTrue(confirm.Succeeded);
            Assert.AreEqual(1, write.ExecuteCount);
            Assert.IsTrue(audit.Entries.Any(x => x.Action == "Execute"));
        }

        [Test]
        public async Task Confirm_SecondUse_FailsAfterAtomicClaim()
        {
            var store = new InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var service = BuildService(store, catalog, write);

            var context = BuildContext();
            var preview = await service.CreatePreviewAsync(
                context,
                "conv-1",
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                new AssistantToolPreview { Summary = "Will write", DetailsJson = write.PreviewDetails },
                CancellationToken.None);

            var first = await service.ConfirmAndExecuteAsync(context, new AssistantConfirmRequest { ConversationId = "conv-1", Token = preview.Token }, CancellationToken.None);
            var second = await service.ConfirmAndExecuteAsync(context, new AssistantConfirmRequest { ConversationId = "conv-1", Token = preview.Token }, CancellationToken.None);

            Assert.IsTrue(first.Succeeded);
            Assert.IsFalse(second.Succeeded);
            Assert.AreEqual("already_used_or_expired", second.ErrorCode);
            Assert.AreEqual(1, write.ExecuteCount);
        }

        [Test]
        public async Task Confirm_Expired_DoesNotClaim()
        {
            var store = new InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var clock = new FixedAssistantClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var service = BuildService(store, catalog, write, clock);

            var context = BuildContext();
            var preview = await service.CreatePreviewAsync(
                context,
                "conv-1",
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                new AssistantToolPreview { Summary = "Will write", DetailsJson = write.PreviewDetails },
                CancellationToken.None);

            clock.UtcNow = clock.UtcNow.AddMinutes(10);
            var confirm = await service.ConfirmAndExecuteAsync(context, new AssistantConfirmRequest { ConversationId = "conv-1", Token = preview.Token }, CancellationToken.None);
            Assert.IsFalse(confirm.Succeeded);
            Assert.AreEqual("already_used_or_expired", confirm.ErrorCode);
            Assert.AreEqual(0, write.ExecuteCount);
        }

        private static AssistantPendingActionService BuildService(
            InMemoryAssistantPendingActionStore store,
            TestToolCatalog catalog,
            StubWriteTool write,
            FixedAssistantClock clock = null)
        {
            clock = clock ?? new FixedAssistantClock(DateTime.UtcNow);
            var settings = new FixedTenantSettingsProvider();
            var policy = new CatalogAllowListPolicy(new[] { write.Name });
            var gatekeeper = new AssistantToolGatekeeper(catalog, policy, new AssistantJsonSchemaValidator());
            return new AssistantPendingActionService(store, catalog, gatekeeper, settings, new CollectingAuditSink(), clock);
        }

        private static AssistantExecutionContext BuildContext()
        {
            return new AssistantExecutionContext
            {
                UserId = "user-1",
                OrganizationId = 1,
                RoleId = 2,
                ImpersonationStamp = string.Empty,
                HasPermission = _ => true
            };
        }
    }
}