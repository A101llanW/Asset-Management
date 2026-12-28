using System;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Domain.Entities;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantPendingActionClaimTests
    {
        [Test]
        public void T12_DoubleClaim_OnlyFirstSucceeds()
        {
            var store = new InMemoryAssistantPendingActionStore();
            var id = Guid.NewGuid();
            store.Seed(new AssistantPendingAction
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
                IdempotencyKey = "k1",
                ImpersonationStamp = AssistantImpersonationStamp.None,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
            });

            Assert.IsTrue(store.TryClaim(id, 1, "user-1"));
            Assert.IsFalse(store.TryClaim(id, 1, "user-1"));
        }

        [Test]
        public void T15_T16_WrongUserOrOrg_ClaimFails()
        {
            var store = new InMemoryAssistantPendingActionStore();
            var id = Guid.NewGuid();
            store.Seed(new AssistantPendingAction
            {
                Id = id,
                OrganizationId = 1,
                UserId = "user-a",
                ConversationId = Guid.NewGuid(),
                ToolName = "asset_return",
                PayloadJson = "{}",
                PayloadSha256 = "ABCD",
                TokenHash = "ABCD",
                Status = "Pending",
                IdempotencyKey = "k2",
                ImpersonationStamp = AssistantImpersonationStamp.None,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
            });

            Assert.IsFalse(store.TryClaim(id, 1, "user-b"));
            Assert.IsFalse(store.TryClaim(id, 2, "user-a"));
        }

        [Test]
        public void T14_ExpiredPending_ClaimFails()
        {
            var store = new InMemoryAssistantPendingActionStore();
            var id = Guid.NewGuid();
            store.Seed(new AssistantPendingAction
            {
                Id = id,
                OrganizationId = 1,
                UserId = "user-1",
                ConversationId = Guid.NewGuid(),
                ToolName = "asset_return",
                PayloadJson = "{}",
                PayloadSha256 = "ABCD",
                TokenHash = "ABCD",
                Status = "Pending",
                IdempotencyKey = "k3",
                ImpersonationStamp = AssistantImpersonationStamp.None,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1)
            });

            Assert.IsFalse(store.TryClaim(id, 1, "user-1"));
        }
    }
}