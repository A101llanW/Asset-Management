using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.Services.Approvals;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Sections
{
    /// <summary>
    /// Allan 2026-11-16 answers on the Sections build:
    /// 1. Sections are not departments; the Section Head step is optional and off by default. A request is held for a
    ///    section head ONLY when that stage is placed in the flow being evaluated and nobody is eligible.
    /// 2. Sub-groups (O levels / A levels) are grouping and filtering only: no head, deputy, approval, visibility or tag
    ///    prefix of their own; everything resolves to the parent section (Senior School).
    /// </summary>
    [TestFixture]
    public class SectionSubGroupAndOptionalStageTests
    {
        private const int SectionHeadRole = 50;
        private const int ProcurementRole = 9;

        private static FakeUserService Users()
        {
            var users = new FakeUserService();
            users.Seed(new UserVm { Id = "head", FirstName = "Hana", LastName = "Head", IsActive = true });
            users.Seed(new UserVm { Id = "deputy", FirstName = "Dan", LastName = "Deputy", IsActive = true });
            users.Seed(new UserVm { Id = "sub", FirstName = "Sub", LastName = "Head", IsActive = true });
            users.Seed(new UserVm { Id = "buyer", FirstName = "Bo", LastName = "Buyer", IsActive = true, RoleId = ProcurementRole });
            return users;
        }

        private static OrganizationSection Section(int id, string name, string code, int? parent = null, string head = null, string deputy = null)
        {
            return new OrganizationSection { Id = id, OrganizationId = 1, Name = name, Code = code, DisplayOrder = id, ParentSectionId = parent, HeadUserId = head, DeputyHeadUserId = deputy, IsActive = true };
        }

        /// <summary>Prep(2) with NO head or deputy; Senior School(3) with head/deputy; O levels(4) under Senior School.</summary>
        private static FakeUnitOfWork World()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(Section(2, "Prep", "PREP"));
            unitOfWork.Seed(Section(3, "Senior School", "SENIOR", null, "head", "deputy"));
            unitOfWork.Seed(Section(4, "O levels", "OLEVEL", 3));
            unitOfWork.Seed(new Department { Id = 10, Name = "Academics", DepartmentKind = DepartmentKind.Administrative, IsActive = true, OrganizationId = 1 });
            unitOfWork.Seed(new Department { Id = 41, Name = "Prep Library", ParentDepartmentId = 10, DepartmentKind = DepartmentKind.Room, SectionId = 2, IsActive = true, IsRequisitionTarget = true, OrganizationId = 1 });
            unitOfWork.Seed(new Department { Id = 51, Name = "Year 10A", ParentDepartmentId = 10, DepartmentKind = DepartmentKind.Room, SectionId = 4, IsActive = true, IsRequisitionTarget = true, OrganizationId = 1 });
            unitOfWork.Seed(new Role { Id = ProcurementRole, Name = "Procurement Officer", IsActive = true, OrganizationId = 1 });
            unitOfWork.Seed(new Role { Id = SectionHeadRole, Name = SectionApprovalRules.SectionHeadRoleName, IsActive = true, OrganizationId = 1 });
            return unitOfWork;
        }

        private static string RoleName(FakeUnitOfWork unitOfWork, int id)
        {
            var role = unitOfWork.Repository<Role>().GetById(id);
            return role == null ? null : role.Name;
        }

        /// <summary>The flow as a new request snapshots it, then the scope of every stage: the reasons that would hold it.</summary>
        private static List<string> BlockedReasons(FakeUnitOfWork unitOfWork, IList<int> flow, int departmentId)
        {
            List<int> roles;
            List<string> users;
            SectionApprovalRules.FilterStagesForRequest(flow, null, id => RoleName(unitOfWork, id), true, false, out roles, out users);
            return roles
                .Select(r => StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), r, null, departmentId))
                .Where(s => s.IsSectionStage && s.BlockedReason != null)
                .Select(s => s.BlockedReason)
                .ToList();
        }

        // ---- 1. Optional stage, off by default ----

        [Test]
        public void StepNotInTheFlow_NoHeadSet_RequestIsNotBlocked()
        {
            var unitOfWork = World();
            CollectionAssert.IsEmpty(BlockedReasons(unitOfWork, new List<int> { ProcurementRole }, 41), "Prep has no head, but the flow has no Section Head stage");

            var scope = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), ProcurementRole, null, 41);
            Assert.IsFalse(scope.IsSectionStage);
            Assert.IsNull(scope.BlockedReason);
        }

        [Test]
        public void StepInTheFlow_NoHeadSet_RequestIsBlockedWithAVisibleReason()
        {
            var reasons = BlockedReasons(World(), new List<int> { SectionHeadRole, ProcurementRole }, 41);
            Assert.AreEqual(1, reasons.Count);
            StringAssert.Contains("Prep", reasons[0]);
            StringAssert.Contains("has no head set", reasons[0]);
            StringAssert.Contains("Settings > Sections", reasons[0]);
        }

        [Test]
        public void CreatingSections_AddsTheStageRolesOnly_AndPlacesNoStageInAnyFlow()
        {
            var unitOfWork = new FakeUnitOfWork();
            var service = new OrganizationSectionService(unitOfWork, new FakeOrganizationScopeService(), Users());
            service.Save(new OrganizationSectionEditVm { Code = "PREP", Name = "Prep", DisplayOrder = 1, IsActive = true });

            CollectionAssert.IsEmpty(unitOfWork.Repository<DepartmentApprovalStage>().GetAll(), "no approval stage is created");
            Assert.IsFalse(unitOfWork.Repository<Department>().GetAll().Any(), "a section is not a department");
            Assert.AreEqual(2, unitOfWork.Repository<Role>().GetAll().Count(x => SectionApprovalRules.IsSectionStageRoleName(x.Name)));
        }

        // ---- 2. Sub-groups are grouping / filtering only ----

        [Test]
        public void SubGroup_ApprovalAlwaysResolvesToTheParentSection_EvenIfOwnValuesWereStored()
        {
            var unitOfWork = World();
            var olevel = unitOfWork.Repository<OrganizationSection>().GetById(4);
            olevel.HeadUserId = "sub";   // legacy / hand-edited data must not give the sub-group its own approver
            olevel.DeputyMayApproveWhenHeadAway = true;
            var result = SectionApprovalRules.Resolve(4, OrganizationSectionService.LoadCatalog(unitOfWork), id => true);
            Assert.AreEqual(3, result.ApproverSectionId);
            CollectionAssert.AreEqual(new[] { "head" }, result.UserIds);

            var scope = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), SectionHeadRole, null, 51);
            CollectionAssert.AreEqual(new[] { "head" }, scope.UserIds, "a room in O levels is approved by the Senior School head");
        }

        [Test]
        public void SubGroup_HeadAwayStrictness_ComesFromTheParent()
        {
            var unitOfWork = World();
            var senior = unitOfWork.Repository<OrganizationSection>().GetById(3);
            senior.HeadIsAway = true;
            senior.DeputyMayApproveWhenHeadAway = true;
            CollectionAssert.AreEqual(new[] { "deputy" }, SectionApprovalRules.Resolve(4, OrganizationSectionService.LoadCatalog(unitOfWork), id => true).UserIds);

            senior.DeputyMayApproveWhenHeadAway = false;
            var strict = SectionApprovalRules.Resolve(4, OrganizationSectionService.LoadCatalog(unitOfWork), id => true);
            Assert.IsTrue(strict.IsBlocked);
            StringAssert.Contains("Senior School", strict.BlockedReason);
        }

        [Test]
        public void SubGroup_VisibilityComesFromTheParentOnly()
        {
            var unitOfWork = World();
            var sections = unitOfWork.Repository<OrganizationSection>();
            sections.GetById(4).HeadUserId = "sub";
            sections.GetById(4).HeadSeesAllAssets = true;
            Assert.AreEqual(0, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "sub").Count, "a sub-group's own flag is ignored");

            sections.GetById(3).HeadSeesAllAssets = true;
            CollectionAssert.AreEquivalent(new[] { 3, 4 }, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "head"));
        }

        [Test]
        public void SubGroup_ScopeSql_IgnoresTheSubGroupsOwnColumns()
        {
            var sql = AssetManagement.Infrastructure.Queries.SqlQueryHelper.SectionScopeSql;
            StringAssert.Contains("ss.[ParentSectionId] IS NULL AND ((ss.[HeadSeesAllAssets] = 1", sql);
            StringAssert.Contains("sp.[Id] IS NOT NULL AND ((sp.[HeadSeesAllAssets] = 1", sql);
        }

        [Test]
        public void SubGroup_SharesTheParentTagPrefix_NeverItsOwn()
        {
            var unitOfWork = World();
            var sections = unitOfWork.Repository<OrganizationSection>();
            sections.GetById(3).TagPrefix = "SS";
            sections.GetById(4).TagPrefix = "OL";
            var catalog = OrganizationSectionService.LoadCatalog(unitOfWork);
            Assert.AreEqual("SS", catalog.TagPrefixFor(4));
            Assert.AreEqual("SS", catalog.TagPrefixFor(3));

            sections.GetById(3).TagPrefix = null;
            Assert.IsNull(OrganizationSectionService.LoadCatalog(unitOfWork).TagPrefixFor(4));
        }

        [Test]
        public void SubGroup_Save_DropsHeadDeputyApprovalVisibilityAndPrefix()
        {
            var unitOfWork = World();
            var service = new OrganizationSectionService(unitOfWork, new FakeOrganizationScopeService(), Users());
            var id = service.Save(new OrganizationSectionEditVm
            {
                Code = "ALEVEL", Name = "A levels", DisplayOrder = 2, IsActive = true, ParentSectionId = 3,
                HeadUserId = "sub", DeputyHeadUserId = "deputy", TagPrefix = "AL",
                HeadSeesAllAssets = true, DeputySeesAllAssets = true, DeputyMayApproveWhenHeadAway = true, HeadIsAway = true
            });

            var saved = unitOfWork.Repository<OrganizationSection>().GetById(id);
            Assert.AreEqual(3, saved.ParentSectionId);
            Assert.IsFalse(SectionRules.HasOwnSettings(saved), "nothing of its own is stored");

            // Turning a top-level section with settings into a sub-group clears them too.
            unitOfWork.Seed(Section(6, "Middle School", "MIDDLE", null, "head", "deputy"));
            service.Save(new OrganizationSectionEditVm { Id = 6, Code = "MIDDLE", Name = "Middle School", DisplayOrder = 6, IsActive = true, ParentSectionId = 3, HeadUserId = "head", DeputyHeadUserId = "deputy" });
            Assert.IsFalse(SectionRules.HasOwnSettings(unitOfWork.Repository<OrganizationSection>().GetById(6)));
        }

        [Test]
        public void SubGroup_Validate_RejectsOwnSettings_TopLevelMayHaveThem()
        {
            var existing = new[] { Section(3, "Senior School", "SENIOR", null, "head", "deputy") };
            var withHead = Section(0, "A levels", "ALEVEL", 3, "head");
            CollectionAssert.Contains(SectionRules.Validate(withHead, existing).ToList(), SectionRules.SubGroupOwnSettingsMessage);

            var withPrefix = Section(0, "A levels", "ALEVEL", 3);
            withPrefix.TagPrefix = "AL";
            CollectionAssert.Contains(SectionRules.Validate(withPrefix, existing).ToList(), SectionRules.SubGroupOwnSettingsMessage);

            var withFlag = Section(0, "A levels", "ALEVEL", 3);
            withFlag.HeadSeesAllAssets = true;
            CollectionAssert.Contains(SectionRules.Validate(withFlag, existing).ToList(), SectionRules.SubGroupOwnSettingsMessage);

            CollectionAssert.IsEmpty(SectionRules.Validate(Section(0, "A levels", "ALEVEL", 3), existing).ToList());
            var top = Section(0, "Middle School", "MIDDLE", null, "head", "deputy");
            top.TagPrefix = "MS";
            CollectionAssert.DoesNotContain(SectionRules.Validate(top, existing).ToList(), SectionRules.SubGroupOwnSettingsMessage);
        }

        [Test]
        public void SectionsViews_HideOwnSettingsForSubGroups()
        {
            var root = System.AppDomain.CurrentDomain.BaseDirectory;
            var dir = new System.IO.DirectoryInfo(root);
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "src", "AssetManagement.Web")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "repository root");
            var web = System.IO.Path.Combine(dir.FullName, "src", "AssetManagement.Web");
            var edit = System.IO.File.ReadAllText(System.IO.Path.Combine(web, "Views", "Sections", "Edit.cshtml"));
            StringAssert.Contains("data-am-section-own-settings @(isSubGroup ? \"hidden\" : null)", edit);
            StringAssert.Contains("section-edit.js", edit);
            var index = System.IO.File.ReadAllText(System.IO.Path.Combine(web, "Views", "Sections", "Index.cshtml"));
            StringAssert.Contains("data-am-subgroup-uses-parent", index);
            StringAssert.Contains("optional, off by default", index);
            Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(web, "Scripts", "app", "section-edit.js")));
            StringAssert.Contains("section-edit.js", System.IO.File.ReadAllText(System.IO.Path.Combine(web, "AssetManagement.Web.csproj")));
        }
    }
}
