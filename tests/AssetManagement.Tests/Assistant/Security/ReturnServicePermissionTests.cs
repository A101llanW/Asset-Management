using AssetManagement.Application.DTOs;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class ReturnServicePermissionTests
    {
        [Test]
        public void T31_ReturnAsset_WithoutPermission_Throws()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new Asset
            {
                Id = 1,
                AssetTag = "A-1",
                IsActive = true,
                CurrentStatus = AssetStatus.Assigned,
                CurrentCustodianId = "cust-1",
                DepartmentId = 1
            });

            var service = new AssetManagement.Application.Services.ReturnService(
                uow,
                new NoOpAuditWriter(),
                new FakeUserService(),
                new NoOpWorkflowGuard(),
                new FakeCurrentUserContext("user-1"),
                new DenyAllAuthorizationService(),
                new NoOpDepartmentScopeService());

            Assert.Throws<BusinessException>(() => service.ReturnAsset(new AssetReturnVm
            {
                AssetId = 1,
                ReturnCondition = "Good",
                ReturnDate = System.DateTime.UtcNow
            }));
        }
    }
}