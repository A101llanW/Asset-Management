using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantContextFactoryTests
    {
        [Test]
        public void Create_UsesServerOrganizationId_AndCanonicalFields()
        {
            var orgScope = new Mock<IOrganizationScopeService>();
            orgScope.Setup(x => x.GetCurrentOrganizationId()).Returns(42);

            var users = new Mock<IUserAccountQueryRepository>();
            users.Setup(x => x.GetRoleIdByUserId("user-1")).Returns(7);

            var dept = new Mock<IDepartmentScopeService>();
            dept.Setup(x => x.BypassesDepartmentScope).Returns(true);
            dept.Setup(x => x.ScopedDepartmentId).Returns((int?)null);
            dept.Setup(x => x.IncludesClassDepartmentAssets).Returns(false);

            var settings = new FixedTenantSettingsProvider { Settings = { Mode = AssistantMode.ReadOnly, AllowedRoleIds = new System.Collections.Generic.List<int> { 7 } } };
            var clock = new FixedAssistantClock(new System.DateTime(2026, 6, 1, 0, 0, 0, System.DateTimeKind.Utc));
            var identity = new FixedServerIdentity
            {
                ImpersonatedByUserId = "admin-1",
                ImpersonationRequestId = 99,
                ImpersonationStamp = "stamp-1",
                TenantSlug = "acme"
            };

            var factory = new AssistantContextFactory(
                new FakeCurrentUserContext("user-1"),
                orgScope.Object,
                users.Object,
                identity,
                dept.Object,
                settings,
                clock);

            var context = factory.Create();
            Assert.AreEqual(42, context.OrganizationId);
            Assert.AreEqual("user-1", context.UserId);
            Assert.AreEqual("acme", context.TenantSlug);
            Assert.AreEqual(7, context.RoleId);
            Assert.AreEqual(AssistantTenantModes.ReadOnly, context.TenantMode);
            Assert.AreEqual("admin-1", context.ImpersonatedByUserId);
            Assert.AreEqual(99, context.ImpersonationRequestId);
            Assert.AreEqual("stamp-1", context.ImpersonationStamp);
            Assert.IsTrue(context.BypassDepartmentScope);
            Assert.IsFalse(context.DenyDepartmentScope);
            Assert.AreEqual(clock.UtcNow, context.UtcNow);
            Assert.IsFalse(context.IsConfirmed);
        }

        [Test]
        public void Create_MissingOrganizationId_Throws()
        {
            var orgScope = new Mock<IOrganizationScopeService>();
            orgScope.Setup(x => x.GetCurrentOrganizationId()).Returns((int?)null);

            var factory = new AssistantContextFactory(
                new FakeCurrentUserContext("user-1"),
                orgScope.Object,
                Mock.Of<IUserAccountQueryRepository>(),
                new FixedServerIdentity(),
                Mock.Of<IDepartmentScopeService>(),
                new FixedTenantSettingsProvider(),
                new FixedAssistantClock(System.DateTime.UtcNow));

            Assert.Throws<BusinessException>(() => factory.Create());
        }
    }

    internal sealed class FakeCurrentUserContext : ICurrentUserContext
    {
        public FakeCurrentUserContext(string userId)
        {
            UserId = userId;
        }

        public string UserId { get; }

        public string UserName { get; set; }

        public string IPAddress { get; set; }
    }
}