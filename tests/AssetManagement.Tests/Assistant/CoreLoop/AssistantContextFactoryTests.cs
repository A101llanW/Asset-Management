using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Domain.Entities;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using AssetManagement.Tests.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantContextFactoryTests
    {
        [Test]
        public void Create_UsesTenantGuardContext_AndCanonicalFields()
        {
            var orgScope = new Mock<IOrganizationScopeService>();
            orgScope.Setup(x => x.GetCurrentOrganizationId()).Returns(42);
            orgScope.Setup(x => x.IsActualPlatformAdmin()).Returns(false);

            var dept = new Mock<IDepartmentScopeService>();
            dept.Setup(x => x.BypassesDepartmentScope).Returns(true);
            dept.Setup(x => x.ScopedDepartmentId).Returns((int?)null);
            dept.Setup(x => x.IncludesClassDepartmentAssets).Returns(false);

            var identity = new FixedServerIdentity
            {
                ImpersonatedByUserId = "admin-1",
                ImpersonationRequestId = 99,
                ImpersonationStamp = "stamp-1",
                TenantSlug = "acme",
                RouteOrganizationIsActive = true,
                SessionImpersonatedOrganizationId = null
            };

            var guard = BuildGuard(orgScope.Object, dept.Object, userId: "user-1", orgId: 42, roleId: 7, AssistantTenantModes.ReadOnly);
            var factory = new AssistantContextFactory(
                new FakeCurrentUserContext("user-1"),
                orgScope.Object,
                identity,
                guard);

            var context = factory.Create();
            Assert.AreEqual(42, context.OrganizationId);
            Assert.AreEqual("user-1", context.UserId);
            Assert.AreEqual("acme", context.TenantSlug);
            Assert.AreEqual(7, context.RoleId);
            Assert.AreEqual(AssistantTenantModes.ReadOnly, context.TenantMode);
            Assert.IsTrue(context.BypassDepartmentScope);
            Assert.IsFalse(context.DenyDepartmentScope);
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
                new FixedServerIdentity(),
                BuildGuard(orgScope.Object, Mock.Of<IDepartmentScopeService>(), "user-1", 1, 2, AssistantTenantModes.Write));

            Assert.Throws<BusinessException>(() => factory.Create());
        }

        [Test]
        public void Create_InactiveRouteOrganization_Throws()
        {
            var orgScope = new Mock<IOrganizationScopeService>();
            orgScope.Setup(x => x.GetCurrentOrganizationId()).Returns(42);
            orgScope.Setup(x => x.IsActualPlatformAdmin()).Returns(false);

            var identity = new FixedServerIdentity
            {
                TenantSlug = "acme",
                RouteOrganizationIsActive = false
            };

            var factory = new AssistantContextFactory(
                new FakeCurrentUserContext("user-1"),
                orgScope.Object,
                identity,
                BuildGuard(orgScope.Object, Mock.Of<IDepartmentScopeService>(), "user-1", 42, 2, AssistantTenantModes.Write));

            var ex = Assert.Throws<BusinessException>(() => factory.Create());
            Assert.AreEqual("assistant_requires_company_context", ex.Message);
        }

        [Test]
        public void Create_SessionImpersonatedOrganizationIdMismatch_Throws()
        {
            var orgScope = new Mock<IOrganizationScopeService>();
            orgScope.Setup(x => x.GetCurrentOrganizationId()).Returns(42);
            orgScope.Setup(x => x.IsActualPlatformAdmin()).Returns(true);

            var identity = new FixedServerIdentity
            {
                TenantSlug = "acme",
                RouteOrganizationIsActive = true,
                ImpersonationRequestId = 7,
                SessionImpersonatedOrganizationId = 99
            };

            var uow = new FakeUnitOfWork();
            uow.Seed(new ImpersonationRequest
            {
                Id = 7,
                OrganizationId = 42,
                Status = ImpersonationRequestStatus.Active,
                ExpiryDate = System.DateTime.UtcNow.AddHours(1)
            });

            var guard = new AssistantTenantGuard(
                orgScope.Object,
                new FakeCurrentUserContext("admin-1"),
                UsersWithRole(2, "admin-1"),
                new NoOpDepartmentScopeService(),
                uow,
                SettingsReader(uow, 42, "[2]"));

            var factory = new AssistantContextFactory(
                new FakeCurrentUserContext("admin-1"),
                orgScope.Object,
                identity,
                guard);

            var ex = Assert.Throws<BusinessException>(() => factory.Create());
            Assert.AreEqual("assistant_requires_company_context", ex.Message);
        }

        private static AssistantTenantGuard BuildGuard(
            IOrganizationScopeService scope,
            IDepartmentScopeService departmentScope,
            string userId,
            int orgId,
            int roleId,
            string tenantMode)
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new TenantAssistantSettings
            {
                OrganizationId = orgId,
                Mode = tenantMode,
                AllowedRoleIdsJson = "[" + roleId + "]",
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            });

            return new AssistantTenantGuard(
                scope,
                new FakeCurrentUserContext(userId),
                UsersWithRole(roleId, userId),
                departmentScope,
                uow,
                new TenantAssistantSettingsReader(uow));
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
                AllowedRoleIdsJson = rolesJson
            });
            return new TenantAssistantSettingsReader(uow);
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