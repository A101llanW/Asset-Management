using System.Linq;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Departments
{
    [TestFixture]
    public class DepartmentServiceCreateFlowTests
    {
        [Test]
        public void CreateFromWizard_CreatesSubDepartmentUnderAdministrativeParent()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department
            {
                Id = 5,
                Name = "Information Technology",
                Code = "IT",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative,
                IsRequisitionTarget = true
            });

            var service = CreateService(unitOfWork);
            var id = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeSubDepartment,
                ParentDepartmentId = 5,
                LockedParentDepartmentId = 5,
                Name = "Comp Lab - Senior"
            });

            var created = unitOfWork.Repository<Department>().GetById(id);
            Assert.AreEqual(DepartmentKind.SubDepartment, created.DepartmentKind);
            Assert.AreEqual(5, created.ParentDepartmentId);
            Assert.AreEqual("IT-COMPLABSEN", created.Code);
            Assert.IsFalse(unitOfWork.Repository<Department>().GetById(5).IsRequisitionTarget);
        }

        [Test]
        public void CreateFromWizard_CreatesIndependentRoom()
        {
            var unitOfWork = new FakeUnitOfWork();
            var service = CreateService(unitOfWork);

            var id = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeRoom,
                Name = "Visitor Room",
                Code = "VISITOR",
                TagInitials = "VIS-ROOM",
                IsRequisitionTarget = true
            });

            var created = unitOfWork.Repository<Department>().GetById(id);
            Assert.AreEqual(DepartmentKind.Room, created.DepartmentKind);
            Assert.IsFalse(created.ParentDepartmentId.HasValue);
            Assert.AreEqual("VISITOR", created.Code);
            Assert.AreEqual("VIS-ROOM", created.AssetTagPrefix);
        }

        [Test]
        public void CreateFromWizard_CreatesRoomUnderSubDepartment()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department
            {
                Id = 8,
                Name = "Comp Lab - Senior",
                Code = "IT-COMPLABSE",
                IsActive = true,
                DepartmentKind = DepartmentKind.SubDepartment,
                ParentDepartmentId = 5
            });

            var service = CreateService(unitOfWork);
            var id = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeRoom,
                ParentDepartmentId = 8,
                LockedParentDepartmentId = 8,
                Name = "Lab 1",
                TagInitials = "IT-LAB1"
            });

            var created = unitOfWork.Repository<Department>().GetById(id);
            Assert.AreEqual(DepartmentKind.Room, created.DepartmentKind);
            Assert.AreEqual(8, created.ParentDepartmentId);
            Assert.AreEqual("ITCOMPLABS-LAB1", created.Code);
            Assert.AreEqual("IT-LAB1", created.AssetTagPrefix);
        }

        [Test]
        public void CreateFromWizard_CreatesRoomUnderAdministrativeParent()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department
            {
                Id = 5,
                Name = "Facilities",
                Code = "FAC",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative,
                IsRequisitionTarget = true
            });

            var service = CreateService(unitOfWork);
            var id = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeRoom,
                ParentDepartmentId = 5,
                LockedParentDepartmentId = 5,
                Name = "Store Room",
                TagInitials = "fac store"
            });

            var created = unitOfWork.Repository<Department>().GetById(id);
            Assert.AreEqual(DepartmentKind.Room, created.DepartmentKind);
            Assert.AreEqual(5, created.ParentDepartmentId);
            Assert.AreEqual("FAC-STOREROOM", created.Code);
            Assert.AreEqual("FAC-STORE", created.AssetTagPrefix);
        }

        [Test]
        public void CreateFromWizard_RejectsTamperedLockedParent()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department
            {
                Id = 5,
                Name = "IT",
                Code = "IT",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative
            });

            var service = CreateService(unitOfWork);
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeSubDepartment,
                ParentDepartmentId = 99,
                LockedParentDepartmentId = 5,
                Name = "Should Fail"
            }));
        }

        [Test]
        public void CreateFromWizard_RoomWithoutTagInitials_IsRefused()
        {
            var unitOfWork = new FakeUnitOfWork();
            var service = CreateService(unitOfWork);
            var ex = Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeRoom,
                Name = "Visitor Room",
                Code = "VISITOR"
            }));
            StringAssert.Contains("required when creating a room", ex.Message);
            Assert.AreEqual(0, unitOfWork.Repository<Department>().GetAll().Count());
        }

        [Test]
        public void CreateFromWizard_RoomRejectsInvalidOrDuplicateTagInitials()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department
            {
                Id = 5,
                Name = "Art room",
                Code = "ARTROOM",
                IsActive = true,
                DepartmentKind = DepartmentKind.Room,
                AssetTagPrefix = "ENT-ART",
                OrganizationId = 1
            });
            var service = CreateService(unitOfWork);

            var invalid = Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeRoom,
                Name = "Store",
                Code = "STORE",
                TagInitials = "ART-12"
            }));
            StringAssert.Contains("number group", invalid.Message);

            var dup = Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentService.SetupModeRoom,
                Name = "Store",
                Code = "STORE",
                TagInitials = "ent-art"
            }));
            StringAssert.Contains("already used by room Art room", dup.Message);
            Assert.IsNull(unitOfWork.Repository<Department>().GetAll().FirstOrDefault(x => x.Name == "Store"));
        }

        [Test]
        public void BuildRoomCode_CapsAtTwentyCharacters()
        {
            // QA3-2: these produced 21-character codes that DepartmentVm could not save.
            Assert.AreEqual("ITQAPR14R-QAPR14REPR", SchoolDepartmentCodeHelper.BuildRoomCode("IT-QAPR14REPR", "QA-PR14-Reprove Room 561499"));
            Assert.AreEqual("FACOFFICE-BOARDROOM1", SchoolDepartmentCodeHelper.BuildRoomCode("FAC-OFFICESERV", "Boardroom 1"));
            Assert.LessOrEqual(SchoolDepartmentCodeHelper.BuildRoomCode("ABCDEFGHIJKLMNOP", "QRSTUVWXYZ0123").Length, 20);
        }

        [Test]
        public void MakeUniqueCode_AddsSuffixWithinLimit()
        {
            var taken = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
            {
                "FACOFFICE-BOARDROOM1",
                "FACOFFICE-BOARDROOM2"
            };
            Assert.AreEqual("FACOFFICE-BOARDROOM", SchoolDepartmentCodeHelper.MakeUniqueCode("FACOFFICE-BOARDROOM", taken.Contains));
            var next = SchoolDepartmentCodeHelper.MakeUniqueCode("FACOFFICE-BOARDROOM1", taken.Contains);
            Assert.AreEqual("FACOFFICE-BOARDROOM3", next);
            Assert.LessOrEqual(next.Length, 20);
        }

        [Test]
        public void BuildRoomCode_CombinesParentAndRoomName()
        {
            Assert.AreEqual("ITCOMPLABS-LAB1", SchoolDepartmentCodeHelper.BuildRoomCode("IT-COMPLABSE", "Lab 1"));
        }

        private static DepartmentService CreateService(FakeUnitOfWork unitOfWork)
        {
            return new DepartmentService(
                unitOfWork,
                new PermissiveDepartmentScopeService(),
                new FakeReferenceDataCache(),
                new FakeOrganizationScopeService(),
                new NoOpAuditWriter(),
                null,
                new FakeCurrentUserContext("test-user"),
                new NoOpAuthorizationService());
        }
    }
}
