using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantContextFactoryTests
    {
        [Test]
        public void Create_UsesServerOrganizationId()
        {
            var orgScope = new Mock<IOrganizationScopeService>();
            orgScope.Setup(x => x.GetCurrentOrganizationId()).Returns(42);

            var users = new Mock<IUserAccountQueryRepository>();
            users.Setup(x => x.GetRoleIdByUserId("user-1")).Returns(7);

            var auth = new Mock<IAuthorizationService>();
            auth.Setup(x => x.HasPermission("user-1", "Assets.View")).Returns(true);

            var identity = new FixedServerIdentity { ImpersonatedByUserId = "admin-1", ImpersonationStamp = "stamp-1" };

            var factory = new AssistantContextFactory(
                new FakeCurrentUserContext("user-1"),
                orgScope.Object,
                users.Object,
                identity,
                auth.Object);

            var context = factory.Create();
            Assert.AreEqual(42, context.OrganizationId);
            Assert.AreEqual("user-1", context.UserId);
            Assert.AreEqual(7, context.RoleId);
            Assert.AreEqual("admin-1", context.ImpersonatedByUserId);
            Assert.AreEqual("stamp-1", context.ImpersonationStamp);
            Assert.IsTrue(context.HasPermission("Assets.View"));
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
                Mock.Of<IAuthorizationService>());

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