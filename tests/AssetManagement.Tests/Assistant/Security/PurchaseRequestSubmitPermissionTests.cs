using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class PurchaseRequestSubmitPermissionTests
    {
        [Test]
        public void T33_SubmitBatch_WithoutPurchasesCreate_Throws()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new Department { Id = 10, Name = "Science", IsActive = true, IsRequisitionTarget = true });

            var service = new PurchaseRequestService(
                uow,
                new NoOpAuditWriter(),
                new FakeUserService(),
                new NoOpDepartmentScopeService(),
                new FakeOrganizationScopeService(organizationId: 1, companyAdmin: true),
                new NoOpOutboxWriter(),
                new NoOpWebhookService(),
                new FakeApprovalWorkflowEngine(uow, new NoOpAuditWriter()),
                new FakeOperationsQueryRepository(),
                new DenyAllAuthorizationService());

            Assert.Throws<AssetManagement.Application.DTOs.BusinessException>(() => service.SubmitBatch(
                new PurchaseRequestCreateVm
                {
                    DepartmentId = 10,
                    ItemDescription = "Chairs",
                    Justification = "Need",
                    Quantity = 1,
                    Currency = "KES"
                },
                "tenant-admin"));
        }

        [Test]
        public void T33_SubmitBatch_WithNullAuthorization_Throws()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(new Department { Id = 10, Name = "Science", IsActive = true, IsRequisitionTarget = true });

            var service = new PurchaseRequestService(
                uow,
                new NoOpAuditWriter(),
                new FakeUserService(),
                new NoOpDepartmentScopeService(),
                new FakeOrganizationScopeService(organizationId: 1),
                new NoOpOutboxWriter(),
                new NoOpWebhookService(),
                new FakeApprovalWorkflowEngine(uow, new NoOpAuditWriter()),
                new FakeOperationsQueryRepository(),
                authorizationService: null);

            Assert.Throws<AssetManagement.Application.DTOs.BusinessException>(() => service.SubmitBatch(
                new PurchaseRequestCreateVm
                {
                    DepartmentId = 10,
                    ItemDescription = "Chairs",
                    Justification = "Need",
                    Quantity = 1,
                    Currency = "KES"
                },
                "user-1"));
        }
    }
}