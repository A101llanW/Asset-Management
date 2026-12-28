using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.PendingActions;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using Moq;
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
            var service = BuildService(store, catalog, write);

            var context = AssistantCoreLoopTestComposition.DefaultContext();
            var toolPreview = AssistantToolInvoker.ToToolPreview(write.Preview(context, "{}"));
            var preview = await service.CreatePreviewAsync(
                context,
                AssistantTestConversations.Conv1Text,
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                toolPreview,
                CancellationToken.None);

            var confirm = await service.ConfirmAndExecuteAsync(
                context,
                new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token },
                CancellationToken.None);

            Assert.IsTrue(confirm.Succeeded);
            Assert.AreEqual(1, write.ExecuteCount);
        }

        [Test]
        public async Task Confirm_SecondUse_FailsAfterAtomicClaim()
        {
            var store = new InMemoryAssistantPendingActionStore();
            var catalog = new TestToolCatalog();
            var write = new StubWriteTool();
            catalog.Register(write);
            var service = BuildService(store, catalog, write);

            var context = AssistantCoreLoopTestComposition.DefaultContext();
            var toolPreview = AssistantToolInvoker.ToToolPreview(write.Preview(context, "{}"));
            var preview = await service.CreatePreviewAsync(
                context,
                AssistantTestConversations.Conv1Text,
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                toolPreview,
                CancellationToken.None);

            var first = await service.ConfirmAndExecuteAsync(context, new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token }, CancellationToken.None);
            var second = await service.ConfirmAndExecuteAsync(context, new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token }, CancellationToken.None);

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

            var context = AssistantCoreLoopTestComposition.DefaultContext() with { UtcNow = clock.UtcNow };
            var toolPreview = AssistantToolInvoker.ToToolPreview(write.Preview(context, "{}"));
            var preview = await service.CreatePreviewAsync(
                context,
                AssistantTestConversations.Conv1Text,
                new AssistantToolCall { Name = write.Name, ArgumentsJson = "{}" },
                toolPreview,
                CancellationToken.None);

            clock.UtcNow = clock.UtcNow.AddMinutes(10);
            context = context with { UtcNow = clock.UtcNow };
            var confirm = await service.ConfirmAndExecuteAsync(context, new AssistantConfirmRequest { ConversationId = AssistantTestConversations.Conv1Text, Token = preview.Token }, CancellationToken.None);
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
            var auth = AssistantCoreLoopTestComposition.CreateAuthorization();
            var registry = new TestToolRegistry();
            registry.Register(write, "Assets.Edit");
            var gatekeeper = new AssistantToolGatekeeper(catalog, registry, policy, new AssistantJsonSchemaValidator(), auth);
            return new AssistantPendingActionService(store, catalog, registry, gatekeeper, settings, new CollectingAuditSink(), clock);
        }
    }
}