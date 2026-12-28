using System;
using AssetManagement.Application.Contracts.Assistant;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Contracts
{
    [TestFixture]
    public class AssistantExecutionContextTests
    {
        [Test]
        public void FromServer_rejects_blank_user()
        {
            Assert.Throws<ArgumentException>(() => AssistantExecutionContext.FromServer(
                "",
                1,
                null,
                false,
                false,
                false,
                "corr",
                false,
                null,
                DateTime.UtcNow));
        }

        [Test]
        public void FromServer_rejects_non_positive_organization()
        {
            Assert.Throws<ArgumentException>(() => AssistantExecutionContext.FromServer(
                "user-1",
                0,
                null,
                false,
                false,
                false,
                "corr",
                false,
                null,
                DateTime.UtcNow));
        }

        [Test]
        public void FromServer_stores_organization_independently_of_tool_json()
        {
            var context = AssistantExecutionContext.FromServer(
                "user-1",
                42,
                10,
                false,
                false,
                true,
                "corr",
                true,
                "key-1",
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            Assert.AreEqual(42, context.OrganizationId);
            Assert.AreEqual("user-1", context.UserId);
            Assert.IsTrue(context.IsConfirmed);
            Assert.AreEqual("key-1", context.IdempotencyKey);
        }
    }
}