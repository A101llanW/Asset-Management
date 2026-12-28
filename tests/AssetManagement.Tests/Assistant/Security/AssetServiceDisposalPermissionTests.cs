using AssetManagement.Application.DTOs;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssetServiceDisposalPermissionTests
    {
        [Test]
        public void T32_RequestDisposal_WithoutDisposePermission_Throws()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new Asset { Id = 2, AssetTag = "A-2", IsActive = true, CurrentStatus = AssetStatus.InStore, DepartmentId = 5 });

            var service = TestServiceFactory.CreateAssetService(
                uow,
                departmentScope: new StrictDepartmentScopeService(5),
                authorization: new DenyAllAuthorizationService());

            Assert.Throws<BusinessException>(() => service.RequestDisposal(new AssetDisposalRequestVm
            {
                AssetId = 2,
                DisposalReason = "EOL",
                DisposalMethod = DisposalMethod.WriteOff
            }, "user-1"));
        }

        [Test]
        public void T39_ImmediateDisposalBlocked_WhenAssistantDisallowsWriteOff()
        {
            var uow = new FakeUnitOfWork();
            var asset = new Asset
            {
                Id = 3,
                AssetTag = "A-3",
                IsActive = true,
                CurrentStatus = AssetStatus.InStore,
                DepartmentId = 1,
                RequireDisposalApproval = false
            };
            uow.Seed(asset);

            var service = TestServiceFactory.CreateAssetService(uow, authorization: new NoOpAuthorizationService());
            Assert.Throws<BusinessException>(() => service.RequestDisposal(
                new AssetDisposalRequestVm
                {
                    AssetId = 3,
                    DisposalReason = "EOL",
                    DisposalMethod = DisposalMethod.WriteOff
                },
                "user-1",
                false));

            Assert.AreEqual(AssetStatus.InStore, uow.Repository<Asset>().GetById(3).CurrentStatus);
        }
    }
}