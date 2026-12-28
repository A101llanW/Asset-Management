using System;
using System.Collections.Generic;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assignments
{
    /// <summary>Company-level custodians (no home DepartmentId) in batch assign only.</summary>
    [TestFixture]
    public class BatchAssignOrgLevelCustodianTests
    {
        private const int ClassDept = 282;
        private const int OtherDept = 290;

        [Test]
        public void BatchAssign_AllowsOrgLevelCustodian_WhenPageDepartmentBlank()
        {
            var unitOfWork = new FakeUnitOfWork();
            SeedAssignableAsset(unitOfWork, 10, "AST-010", ClassDept);
            var users = SeedOrgLevelCustodian("admin-org");

            var service = TestServiceFactory.CreateAssignmentService(unitOfWork, users);
            var result = service.BatchAssign(new BatchAssignRequestVm
            {
                HandedOverById = "admin-1",
                ToDepartmentId = null,
                Items = new List<BatchAssignItemVm> { new BatchAssignItemVm { AssetId = 10, ToUserId = "admin-org" } }
            });

            Assert.AreEqual(1, result.ProcessedCount);
            Assert.AreEqual(0, result.SkippedCount);
            Assert.IsTrue(result.Rows[0].Success);

            var asset = unitOfWork.Repository<Asset>().GetById(10);
            Assert.AreEqual("admin-org", asset.CurrentCustodianId);
            Assert.AreEqual(ClassDept, asset.DepartmentId);
        }

        [Test]
        public void BatchAssign_AllowsOrgLevelCustodian_WhenPageDepartmentExplicit_KeepDefault()
        {
            var unitOfWork = new FakeUnitOfWork();
            SeedAssignableAsset(unitOfWork, 11, "AST-011", ClassDept);
            var users = SeedOrgLevelCustodian("admin-org");

            var service = TestServiceFactory.CreateAssignmentService(unitOfWork, users);
            var result = service.BatchAssign(new BatchAssignRequestVm
            {
                HandedOverById = "admin-1",
                ToDepartmentId = OtherDept,
                DepartmentDisposition = CrossDepartmentDisposition.Keep,
                Items = new List<BatchAssignItemVm> { new BatchAssignItemVm { AssetId = 11, ToUserId = "admin-org" } }
            });

            Assert.AreEqual(1, result.ProcessedCount);
            Assert.IsTrue(result.Rows[0].Success);
            Assert.AreEqual(ClassDept, unitOfWork.Repository<Asset>().GetById(11).DepartmentId);
        }

        [Test]
        public void BatchAssign_AllowsOrgLevelCustodian_WhenPageDepartmentExplicit_Move()
        {
            var unitOfWork = new FakeUnitOfWork();
            SeedAssignableAsset(unitOfWork, 12, "AST-012", ClassDept);
            var users = SeedOrgLevelCustodian("admin-org");

            var service = TestServiceFactory.CreateAssignmentService(unitOfWork, users);
            var result = service.BatchAssign(new BatchAssignRequestVm
            {
                HandedOverById = "admin-1",
                ToDepartmentId = OtherDept,
                DepartmentDisposition = CrossDepartmentDisposition.Move,
                Items = new List<BatchAssignItemVm> { new BatchAssignItemVm { AssetId = 12, ToUserId = "admin-org" } }
            });

            Assert.AreEqual(1, result.ProcessedCount);
            Assert.IsTrue(result.Rows[0].Success);
            Assert.AreEqual(OtherDept, unitOfWork.Repository<Asset>().GetById(12).DepartmentId);
        }

        [Test]
        public void BatchAssign_OrgLevelClassTeacher_StillAssigned_WhenExplicitPageDepartmentIsClass()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department
            {
                Id = ClassDept,
                Name = "Grade 9A",
                Code = "G9A",
                DepartmentKind = DepartmentKind.Class,
                ClassTeacherUserId = "teacher-pic",
                IsActive = true
            });
            SeedAssignableAsset(unitOfWork, 13, "AST-013", OtherDept);

            var users = new FakeUserService();
            users.Seed(new UserVm
            {
                Id = "teacher-pic",
                FirstName = "Class",
                LastName = "Teacher",
                DepartmentId = null,
                IsActive = true
            });

            var service = TestServiceFactory.CreateAssignmentService(unitOfWork, users);
            var result = service.BatchAssign(new BatchAssignRequestVm
            {
                HandedOverById = "admin-1",
                ToDepartmentId = ClassDept,
                Items = new List<BatchAssignItemVm> { new BatchAssignItemVm { AssetId = 13, ToUserId = "teacher-pic" } }
            });

            Assert.AreEqual(1, result.ProcessedCount);
            Assert.IsTrue(result.Rows[0].Success);
            Assert.AreEqual("teacher-pic", unitOfWork.Repository<Asset>().GetById(13).CurrentCustodianId);
        }

        [Test]
        public void BatchAssign_StillRejectsDepartmentalCustodianNotInTargetDepartment()
        {
            var unitOfWork = new FakeUnitOfWork();
            SeedAssignableAsset(unitOfWork, 14, "AST-014", ClassDept);

            var users = new FakeUserService();
            users.Seed(new UserVm
            {
                Id = "dept-user",
                FirstName = "Dept",
                LastName = "User",
                DepartmentId = ClassDept,
                IsActive = true
            });

            var service = TestServiceFactory.CreateAssignmentService(unitOfWork, users);
            var result = service.BatchAssign(new BatchAssignRequestVm
            {
                HandedOverById = "admin-1",
                ToDepartmentId = OtherDept,
                Items = new List<BatchAssignItemVm> { new BatchAssignItemVm { AssetId = 14, ToUserId = "dept-user" } }
            });

            Assert.AreEqual(0, result.ProcessedCount);
            Assert.AreEqual(1, result.SkippedCount);
            Assert.IsFalse(result.Rows[0].Success);
            StringAssert.Contains("does not belong", result.Rows[0].Message);
        }

        [Test]
        public void Assign_StillRejectsOrgLevelCustodian_WhenTargetDepartmentSet()
        {
            var unitOfWork = new FakeUnitOfWork();
            SeedAssignableAsset(unitOfWork, 15, "AST-015", ClassDept);
            var users = SeedOrgLevelCustodian("admin-org");
            var service = TestServiceFactory.CreateAssignmentService(unitOfWork, users);

            var ex = Assert.Throws<BusinessException>(() => service.Assign(new AssetAssignmentVm
            {
                AssetId = 15,
                ToUserId = "admin-org",
                ToDepartmentId = OtherDept,
                AssignmentType = AssignmentType.Permanent.ToString(),
                AssignedDate = DateTime.UtcNow,
                ConditionBeforeHandover = AssetCondition.Good.ToString(),
                HandedOverById = "admin-1"
            }));

            StringAssert.Contains("does not belong", ex.Message);
        }

        private static FakeUserService SeedOrgLevelCustodian(string userId)
        {
            var users = new FakeUserService();
            users.Seed(new UserVm
            {
                Id = userId,
                FirstName = "Org",
                LastName = "Admin",
                DepartmentId = null,
                IsActive = true
            });
            return users;
        }

        private static void SeedAssignableAsset(FakeUnitOfWork unitOfWork, int id, string tag, int departmentId)
        {
            unitOfWork.Seed(new Asset
            {
                Id = id,
                AssetTag = tag,
                AssetName = "Laptop",
                CategoryId = 1,
                AssetTypeId = 1,
                SupplierId = 1,
                DepartmentId = departmentId,
                Currency = "USD",
                AcquisitionCost = 1000,
                Condition = AssetCondition.Good,
                CurrentStatus = AssetStatus.InStore,
                IsActive = true,
                PurchaseDate = DateTime.UtcNow,
                DepreciationMethod = DepreciationMethod.StraightLine,
                DepreciationStartDate = DateTime.UtcNow,
                UsefulLifeMonths = 36,
                CreatedAt = DateTime.UtcNow
            });
        }
    }
}