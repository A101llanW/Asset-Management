using System;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Domain.Entities;
using AssetManagement.Tests.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantDispatcherGuardTests
    {
        [Test]
        public void T18_ModelSuppliedOrganizationId_IsBlocked()
        {
            var dispatcher = BuildDispatcher();
            var context = Context(1);
            var result = dispatcher.Execute(context, "asset_get", "{\"organizationId\":99,\"assetId\":1}");
            Assert.IsFalse(result.Ok);
        }

        [Test]
        public void T29_OrganizationWide_IsBlocked()
        {
            var dispatcher = BuildDispatcher();
            var result = dispatcher.Execute(Context(1), "asset_search", "{\"organizationWide\":true}");
            Assert.IsFalse(result.Ok);
        }

        [Test]
        public void T38_ReadOnlyMode_WriteTool_IsBlocked()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(Settings(1, AssistantTenantModes.ReadOnly));
            var dispatcher = BuildDispatcher(uow);
            var result = dispatcher.Execute(Context(1), "asset_assign", "{\"assetId\":1}");
            Assert.IsFalse(result.Ok);
            StringAssert.Contains("write", result.Summary.ToLowerInvariant());
        }

        [Test]
        public void T3_MissingOrganizationOnContext_IsBlocked()
        {
            var dispatcher = BuildDispatcher();
            var result = dispatcher.Execute(null, "asset_get", "{}");
            Assert.IsFalse(result.Ok);
        }

        private static AssistantToolDispatcher BuildDispatcher(FakeUnitOfWork uow = null)
        {
            uow = uow ?? new FakeUnitOfWork();
            uow.Seed(Settings(1, AssistantTenantModes.ReadOnly));

            var limiter = new Mock<IDistributedRateLimiter>();
            limiter.Setup(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<System.TimeSpan>())).Returns(true);

            return new AssistantToolDispatcher(
                new FakeOrganizationScopeService(organizationId: 1),
                new NoOpAuthorizationService(),
                new TenantAssistantSettingsReader(uow),
                new AssistantAuditLogWriter(uow),
                new AssistantRateLimiter(limiter.Object),
                uow);
        }

        private static TenantAssistantSettings Settings(int orgId, string mode)
        {
            return new TenantAssistantSettings
            {
                OrganizationId = orgId,
                Mode = mode,
                AllowedRoleIdsJson = "[1]",
                MaxTurnsPerHour = 30,
                MaxWritesPerDay = 10,
                MaxTurnsPerDay = 200
            };
        }

        private static AssistantExecutionContext Context(int orgId)
        {
            return new AssistantExecutionContext(
                "user-1",
                orgId,
                "tenant",
                1,
                AssistantTenantModes.ReadOnly,
                null,
                null,
                AssistantImpersonationStamp.None,
                null,
                BypassDepartmentScope: true,
                DenyDepartmentScope: false,
                IncludesClassDepartmentAssets: false,
                "corr-1",
                IsConfirmed: false,
                IdempotencyKey: null,
                UtcNow: DateTime.UtcNow);
        }
    }
}