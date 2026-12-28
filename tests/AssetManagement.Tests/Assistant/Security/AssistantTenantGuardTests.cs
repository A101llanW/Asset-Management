using System;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantTenantGuardTests
    {
        [Test]
        public void T2_PlatformAdminWithoutCompanyContext_IsBlocked()
        {
            var guard = BuildGuard(new FakeOrganizationScopeService(organizationId: null, platformAdmin: true));
            var result = guard.Evaluate(new AssistantGuardRequest
            {
                UserId = "admin-1",
                RouteTenantSlug = "nanosoft",
                RouteOrganizationId = 13,
                RouteOrganizationIsActive = true
            });

            Assert.IsFalse(result.Allowed);
            Assert.AreEqual(403, result.StatusCode);
            Assert.AreEqual("assistant_requires_company_context", result.Code);
        }

        [Test]
        public void T4_WrongTenantSlugOrgMismatch_IsBlocked()
        {
            var guard = BuildGuard(new FakeOrganizationScopeService(organizationId: 1));
            var result = guard.Evaluate(new AssistantGuardRequest
            {
                UserId = "user-a",
                RouteTenantSlug = "org-b",
                RouteOrganizationId = 99,
                RouteOrganizationIsActive = true
            });

            Assert.IsFalse(result.Allowed);
            Assert.AreEqual("assistant_requires_company_context", result.Code);
        }

        [Test]
        public void T5_ImpersonatingAdminWithActiveRequest_Allows()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new ImpersonationRequest
            {
                Id = 7,
                OrganizationId = 13,
                Status = ImpersonationRequestStatus.Active,
                ExpiryDate = DateTime.UtcNow.AddHours(1)
            });

            var guard = new AssistantTenantGuard(
                new FakeOrganizationScopeService(organizationId: 13, platformAdmin: true, impersonating: true),
                new FakeCurrentUserContext("admin-1"),
                UsersWithRole(5),
                new NoOpDepartmentScopeService(),
                uow,
                SettingsReader(uow, 13, "[5]"));

            var result = guard.Evaluate(new AssistantGuardRequest
            {
                UserId = "admin-1",
                RouteTenantSlug = "test-wf",
                RouteOrganizationId = 13,
                RouteOrganizationIsActive = true,
                SessionImpersonationRequestId = 7,
                SessionImpersonatedOrganizationId = 13
            });

            Assert.IsTrue(result.Allowed);
            Assert.AreEqual(13, result.Context.OrganizationId);
            Assert.AreEqual("admin-1", result.Context.ImpersonatedByUserId);
            Assert.AreNotEqual(AssistantImpersonationStamp.None, result.Context.ImpersonationStamp);
        }

        [Test]
        public void T9_StaleImpersonationRequest_IsBlocked()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new ImpersonationRequest
            {
                Id = 8,
                OrganizationId = 13,
                Status = ImpersonationRequestStatus.Active,
                ExpiryDate = DateTime.UtcNow.AddMinutes(-5)
            });

            var guard = BuildGuard(
                new FakeOrganizationScopeService(organizationId: 13, platformAdmin: true, impersonating: true),
                uow);

            var result = guard.Evaluate(new AssistantGuardRequest
            {
                UserId = "admin-1",
                RouteOrganizationId = 13,
                RouteOrganizationIsActive = true,
                SessionImpersonationRequestId = 8,
                SessionImpersonatedOrganizationId = 13
            });

            Assert.IsFalse(result.Allowed);
        }

        [Test]
        public void T38_ReadOnlyTenantWithRoleAllowed_PassesGuard()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new TenantAssistantSettings { OrganizationId = 1, Mode = AssistantTenantModes.ReadOnly, AllowedRoleIdsJson = "[2]" });
            var guard = BuildGuard(new FakeOrganizationScopeService(organizationId: 1), uow, UsersWithRole(2));
            var result = guard.Evaluate(RequestForOrg(1));
            Assert.IsTrue(result.Allowed);
            Assert.AreEqual(AssistantTenantModes.ReadOnly, result.Context.TenantMode);
        }

        private static AssistantTenantGuard BuildGuard(
            IOrganizationScopeService scope,
            FakeUnitOfWork uow = null,
            FakeUserService users = null)
        {
            uow = uow ?? new FakeUnitOfWork();
            return new AssistantTenantGuard(
                scope,
                new FakeCurrentUserContext("admin-1"),
                users ?? UsersWithRole(5),
                new NoOpDepartmentScopeService(),
                uow,
                SettingsReader(uow, 1, "[5]"));
        }

        private static FakeUserService UsersWithRole(int roleId)
        {
            var users = new FakeUserService();
            users.Seed(new UserVm { Id = "admin-1", RoleId = roleId, IsActive = true });
            return users;
        }

        private static TenantAssistantSettingsReader SettingsReader(FakeUnitOfWork uow, int orgId, string rolesJson)
        {
            uow.Seed(new TenantAssistantSettings
            {
                OrganizationId = orgId,
                Mode = AssistantTenantModes.ReadOnly,
                AllowedRoleIdsJson = rolesJson
            });
            return new TenantAssistantSettingsReader(uow);
        }

        private static AssistantGuardRequest RequestForOrg(int orgId)
        {
            return new AssistantGuardRequest
            {
                UserId = "admin-1",
                RouteTenantSlug = "tenant",
                RouteOrganizationId = orgId,
                RouteOrganizationIsActive = true
            };
        }
    }
}