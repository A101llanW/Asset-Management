using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssetAndDepartmentCreatePermissionTests
    {
        [Test]
        public void AssetCreate_WithoutPermission_Throws()
        {
            var uow = new FakeUnitOfWork();
            var service = TestServiceFactory.CreateAssetService(uow, authorization: new DenyAllAuthorizationService());
            Assert.Throws<BusinessException>(() => service.Create(new AssetCreateVm
            {
                AssetName = "Laptop",
                CategoryId = 1,
                AssetTypeId = 1,
                AssetSubTypeId = 1,
                PurchaseDate = System.DateTime.UtcNow,
                AcquisitionCost = 10,
                Currency = "KES",
                DepartmentId = 1
            }));
        }

        [Test]
        public void DepartmentCreate_WithoutPermission_Throws()
        {
            var uow = new FakeUnitOfWork();
            var service = new DepartmentService(
                unitOfWork: uow,
                departmentScope: new NoOpDepartmentScopeService(),
                referenceDataCache: new FakeReferenceDataCache(),
                organizationScope: new FakeOrganizationScopeService(),
                currentUser: new FakeCurrentUserContext("user-1"),
                authorizationService: new DenyAllAuthorizationService());

            Assert.Throws<BusinessException>(() => service.Create(new DepartmentVm
            {
                Name = "New Unit",
                Code = "NU",
                IsActive = true
            }));
        }
    }
}