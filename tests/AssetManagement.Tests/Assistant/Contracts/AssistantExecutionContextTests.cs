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

        [Test]
        public void FromServer_defaults_impersonation_stamp_to_none()
        {
            var context = AssistantExecutionContext.FromServer(
                "user-1",
                1,
                null,
                false,
                false,
                false,
                "corr",
                false,
                null,
                DateTime.UtcNow);

            Assert.AreEqual(AssistantExecutionContext.NoImpersonationStamp, context.ImpersonationStamp);
        }

        [Test]
        public void FromServer_persists_tenant_and_impersonation_metadata()
        {
            var context = AssistantExecutionContext.FromServer(
                "user-1",
                9,
                null,
                true,
                false,
                false,
                "corr-2",
                false,
                null,
                DateTime.UtcNow,
                tenantSlug: "nanosoft",
                roleId: 3,
                tenantMode: "school",
                impersonatedByUserId: "admin-1",
                impersonationRequestId: 42,
                impersonationStamp: "stamp-abc");

            Assert.AreEqual("nanosoft", context.TenantSlug);
            Assert.AreEqual(3, context.RoleId);
            Assert.AreEqual("school", context.TenantMode);
            Assert.AreEqual("admin-1", context.ImpersonatedByUserId);
            Assert.AreEqual(42, context.ImpersonationRequestId);
            Assert.AreEqual("stamp-abc", context.ImpersonationStamp);
        }
    }
}