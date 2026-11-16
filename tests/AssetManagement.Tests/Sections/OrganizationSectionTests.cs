using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Sections
{
    /// <summary>
    /// Migration 116 (Allan 2026-11-16): company-managed sections. CRUD + uniqueness + deactivate-in-use, zero sections,
    /// the Section Head approval stage (head-only vs deputy, never anyone else, blocked with a reason), the per-head
    /// visibility flags and the sub-type name rule. No printing anywhere.
    /// </summary>
    [TestFixture]
    public class OrganizationSectionTests
    {
        private sealed class CapturingAuditWriter : IAuditWriter
        {
            public readonly List<string[]> Entries = new List<string[]>();

            public void Write(string action, string entityType, string entityId, string oldValues, string newValues)
            {
                Entries.Add(new[] { action, entityType, entityId, oldValues, newValues });
            }
        }

        private static FakeUserService Users()
        {
            var users = new FakeUserService();
            users.Seed(new UserVm { Id = "head", FirstName = "Hana", LastName = "Head", IsActive = true });
            users.Seed(new UserVm { Id = "deputy", FirstName = "Dan", LastName = "Deputy", IsActive = true });
            users.Seed(new UserVm { Id = "hod", FirstName = "Hod", LastName = "Person", IsActive = true, RoleId = 8, DepartmentId = 10 });
            users.Seed(new UserVm { Id = "gone", FirstName = "Old", LastName = "Staff", IsActive = false });
            return users;
        }

        private static OrganizationSectionService Service(FakeUnitOfWork unitOfWork, IAuditWriter audit = null, FakeUserService users = null)
        {
            return new OrganizationSectionService(unitOfWork, new FakeOrganizationScopeService(), users ?? Users(), audit);
        }

        private static OrganizationSection Section(int id, string name, string code, int order, int? parent = null, string head = null, string deputy = null)
        {
            return new OrganizationSection
            {
                Id = id,
                OrganizationId = 1,
                Name = name,
                Code = code,
                DisplayOrder = order,
                ParentSectionId = parent,
                HeadUserId = head,
                DeputyHeadUserId = deputy,
                IsActive = true
            };
        }

        // NIS-like: KG(1), Prep(2), Senior(3) with O levels(4) / A levels(5).
        private static FakeUnitOfWork School()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(Section(1, "KG", "KG", 1));
            unitOfWork.Seed(Section(2, "Prep", "PREP", 2, null, "head", "deputy"));
            unitOfWork.Seed(Section(3, "Senior School", "SENIOR", 3, null, "head", "deputy"));
            unitOfWork.Seed(Section(4, "O levels", "OLEVEL", 1, 3));
            unitOfWork.Seed(Section(5, "A levels", "ALEVEL", 2, 3));
            return unitOfWork;
        }

        // ---- CRUD, uniqueness, audit ----

        [Test]
        public void Create_SavesTheSection_Audits_AndAddsTheTwoSectionHeadStageRolesOnce()
        {
            var unitOfWork = new FakeUnitOfWork();
            var audit = new CapturingAuditWriter();
            var service = Service(unitOfWork, audit);

            var id = service.Save(new OrganizationSectionEditVm { Code = " kg ", Name = "  KG  ", DisplayOrder = 1, TagPrefix = "kg", HeadUserId = "head" });
            service.Save(new OrganizationSectionEditVm { Code = "PREP", Name = "Prep", DisplayOrder = 2 });

            var saved = unitOfWork.Repository<OrganizationSection>().GetById(id);
            Assert.AreEqual("KG", saved.Code);
            Assert.AreEqual("KG", saved.Name);
            Assert.AreEqual(1, saved.OrganizationId);
            Assert.AreEqual("head", saved.HeadUserId);
            Assert.IsNotNull(saved.TagPrefix);
            Assert.AreEqual(2, audit.Entries.Count(x => x[0] == "Sections.Create" && x[1] == "OrganizationSection"));
            var roles = unitOfWork.Repository<Role>().GetAll().Select(x => x.Name).ToList();
            Assert.AreEqual(1, roles.Count(x => x == SectionApprovalRules.SectionHeadRoleName));
            Assert.AreEqual(1, roles.Count(x => x == SectionApprovalRules.SectionHeadAllRequestsRoleName));
        }

        [Test]
        public void Save_RejectsDuplicateNameOrCode_InTheSameCompany_CaseInsensitive()
        {
            var unitOfWork = School();
            var service = Service(unitOfWork);

            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "NEW", Name = "prep" }));
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "kg", Name = "Kindergarten" }));
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "", Name = "Middle School" }));
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "MID", Name = " " }));
            Assert.AreEqual(5, unitOfWork.Repository<OrganizationSection>().GetAll().Count());
        }

        [Test]
        public void Validate_OtherCompanysSectionsDoNotClash()
        {
            var candidate = Section(0, "Prep", "PREP", 1);
            var other = Section(9, "Prep", "PREP", 1);
            other.OrganizationId = 2;
            Assert.AreEqual(0, SectionRules.Validate(candidate, new[] { other }).Count);
        }

        [Test]
        public void SubGroups_AreOneLevelDeep_AndASectionCannotParentItself()
        {
            var service = Service(School());

            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "X", Name = "Too deep", ParentSectionId = 4 }), "parent is already a sub-group");
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Id = 3, Code = "SENIOR", Name = "Senior School", ParentSectionId = 3 }), "own parent");
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Id = 3, Code = "SENIOR", Name = "Senior School", ParentSectionId = 2 }), "has sub-groups");
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "X", Name = "Lost", ParentSectionId = 99 }), "unknown parent");
            Assert.DoesNotThrow(() => service.Save(new OrganizationSectionEditVm { Code = "IB", Name = "IB", ParentSectionId = 3 }));
        }

        [Test]
        public void Save_HeadAndDeputyMustBeActiveAndDifferent()
        {
            var service = Service(new FakeUnitOfWork());

            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "A", Name = "A", HeadUserId = "gone" }));
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "A", Name = "A", HeadUserId = "nobody" }));
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "A", Name = "A", HeadUserId = "head", DeputyHeadUserId = "HEAD" }));
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Code = "A", Name = "A", TagPrefix = "P P!" }));
        }

        [Test]
        public void Edit_Audits_OldAndNew()
        {
            var unitOfWork = School();
            var audit = new CapturingAuditWriter();
            Service(unitOfWork, audit).Save(new OrganizationSectionEditVm { Id = 1, Code = "KG", Name = "Early Years", DisplayOrder = 1, HeadSeesAllAssets = true });

            Assert.AreEqual("Early Years", unitOfWork.Repository<OrganizationSection>().GetById(1).Name);
            var entry = audit.Entries.Single(x => x[0] == "Sections.Edit");
            StringAssert.Contains("Name=KG", entry[3]);
            StringAssert.Contains("Name=Early Years", entry[4]);
            StringAssert.Contains("HeadSeesAll=True", entry[4]);
        }

        [Test]
        public void Save_ForAnotherCompanysSectionId_IsRefused()
        {
            var unitOfWork = new FakeUnitOfWork();
            var service = new OrganizationSectionService(unitOfWork, new FakeOrganizationScopeService(organizationId: 1), Users());
            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Id = 77, Code = "X", Name = "X" }));
            Assert.Throws<BusinessException>(() => service.SetActive(77, false));
        }

        // ---- Deactivate while in use ----

        [Test]
        public void Deactivate_IsBlockedByAnActiveUnit_AnAsset_AnOpenRequisition_OrAnActiveSubGroup()
        {
            var unitOfWork = School();
            unitOfWork.Seed(new Department { Id = 10, Name = "KG", Code = "KG", DepartmentKind = DepartmentKind.Grade, SectionId = 1, IsActive = true });
            var service = Service(unitOfWork);

            var ex = Assert.Throws<BusinessException>(() => service.SetActive(1, false));
            StringAssert.Contains("1 active unit", ex.Message);
            ex = Assert.Throws<BusinessException>(() => service.SetActive(3, false));
            StringAssert.Contains("sub-group", ex.Message);

            unitOfWork.Repository<Department>().GetById(10).IsActive = false;
            unitOfWork.Seed(new Asset { Id = 1, DepartmentId = 10, IsActive = true, AssetTag = "KG-1" });
            ex = Assert.Throws<BusinessException>(() => service.SetActive(1, false));
            StringAssert.Contains("1 asset", ex.Message);

            unitOfWork.Repository<Asset>().GetById(1).IsActive = false;
            unitOfWork.Seed(new PurchaseRequest { Id = 1, DepartmentId = 10, IsActive = true, ApprovalStatus = ApprovalStatus.Pending });
            ex = Assert.Throws<BusinessException>(() => service.SetActive(1, false));
            StringAssert.Contains("1 open requisition", ex.Message);

            unitOfWork.Repository<PurchaseRequest>().GetById(1).ApprovalStatus = ApprovalStatus.Approved;
            Assert.DoesNotThrow(() => service.SetActive(1, false));
            Assert.IsFalse(unitOfWork.Repository<OrganizationSection>().GetById(1).IsActive);
        }

        [Test]
        public void Deactivate_ThroughEdit_IsBlockedTheSameWay_AndAnUnusedSectionCanBeDeactivatedAndReactivated()
        {
            var unitOfWork = School();
            unitOfWork.Seed(new Department { Id = 11, Name = "Year 10", Code = "G10", DepartmentKind = DepartmentKind.Grade, SectionId = 4, IsActive = true });
            var audit = new CapturingAuditWriter();
            var service = Service(unitOfWork, audit);

            Assert.Throws<BusinessException>(() => service.Save(new OrganizationSectionEditVm { Id = 4, Code = "OLEVEL", Name = "O levels", ParentSectionId = 3, IsActive = false }));
            service.SetActive(5, false);
            Assert.Throws<BusinessException>(() => service.SetActive(3, false), "Senior still has O levels with a unit");
            service.SetActive(5, true);
            Assert.IsTrue(unitOfWork.Repository<OrganizationSection>().GetById(5).IsActive);
            Assert.IsTrue(audit.Entries.Any(x => x[0] == "Sections.Deactivate" && x[2] == "5"));
            Assert.IsTrue(audit.Entries.Any(x => x[0] == "Sections.Activate" && x[2] == "5"));
        }

        [Test]
        public void Reactivate_SubGroup_NeedsAnActiveParent()
        {
            var unitOfWork = School();
            var sections = unitOfWork.Repository<OrganizationSection>();
            sections.GetById(4).IsActive = false;
            sections.GetById(5).IsActive = false;
            var service = Service(unitOfWork);
            service.SetActive(3, false);

            Assert.Throws<BusinessException>(() => service.SetActive(4, true));
        }

        [Test]
        public void AssignUnits_MovesTheUnitsAndOptionallyTheirChildren_AndAuditsEachChange()
        {
            var unitOfWork = School();
            unitOfWork.Seed(new Department { Id = 10, Name = "Year 2", Code = "G02", DepartmentKind = DepartmentKind.Grade, IsActive = true });
            unitOfWork.Seed(new Department { Id = 11, Name = "2 Red", Code = "G02R", ParentDepartmentId = 10, DepartmentKind = DepartmentKind.Class, IsActive = true });
            var audit = new CapturingAuditWriter();
            var service = Service(unitOfWork, audit);

            Assert.AreEqual(2, service.AssignUnits(new SectionAssignVm { SectionId = 2, DepartmentIds = new List<int> { 10 }, IncludeChildren = true }));
            Assert.AreEqual(2, unitOfWork.Repository<Department>().GetById(11).SectionId);
            Assert.AreEqual(2, audit.Entries.Count(x => x[0] == "Departments.Section"));
            Assert.AreEqual(0, service.AssignUnits(new SectionAssignVm { SectionId = 2, DepartmentIds = new List<int> { 10 }, IncludeChildren = true }), "no-op is not audited");

            Assert.AreEqual(1, service.AssignUnits(new SectionAssignVm { SectionId = null, DepartmentIds = new List<int> { 10 }, IncludeChildren = false }), "school-wide");
            Assert.IsNull(unitOfWork.Repository<Department>().GetById(10).SectionId);
            Assert.Throws<BusinessException>(() => service.AssignUnits(new SectionAssignVm { SectionId = 99, DepartmentIds = new List<int> { 10 } }));
            Assert.Throws<BusinessException>(() => service.AssignUnits(new SectionAssignVm { SectionId = 2, DepartmentIds = new List<int> { 999 } }));
        }

        // ---- Zero sections ----

        [Test]
        public void ZeroSections_EmptyCatalog_NoSectionUi_StageDropped_NoPrefixes_NoVisibility()
        {
            var catalog = OrganizationSectionService.LoadCatalog(new FakeUnitOfWork());

            Assert.IsFalse(catalog.HasActiveSections);
            Assert.AreEqual(0, catalog.Ordered(false).Count);
            Assert.IsNull(catalog.Label(1));
            Assert.AreEqual(SectionCatalog.NoSectionLabel, catalog.LabelOrNone(null));
            Assert.AreEqual(0, AssetTagPrefixResolver.GetSectionPrefixes(catalog).Count);
            Assert.AreEqual(0, SectionVisibilityRules.VisibleSectionIds(catalog, "head").Count);

            List<int> roles;
            List<string> users;
            SectionApprovalRules.FilterStagesForRequest(new List<int> { 50, 8 }, null, id => id == 50 ? SectionApprovalRules.SectionHeadRoleName : "Department Head", false, false, out roles, out users);
            CollectionAssert.AreEqual(new[] { 8 }, roles, "a unit with no section skips the Section Head stage");
        }

        [Test]
        public void OnlyInactiveSections_CountAsZeroSectionsForTheUi()
        {
            var unitOfWork = School();
            foreach (var s in unitOfWork.Repository<OrganizationSection>().GetAll())
            {
                s.IsActive = false;
            }

            Assert.IsFalse(OrganizationSectionService.LoadCatalog(unitOfWork).HasActiveSections);
        }

        // ---- Section Head approval ----

        private static SectionCatalog Catalog(Action<OrganizationSection> prep = null)
        {
            var unitOfWork = School();
            if (prep != null)
            {
                prep(unitOfWork.Repository<OrganizationSection>().GetById(2));
            }

            return OrganizationSectionService.LoadCatalog(unitOfWork);
        }

        private static readonly Func<string, bool> AllActive = id => id != "gone";

        [Test]
        public void Approver_IsTheHead_WhenAvailable()
        {
            var result = SectionApprovalRules.Resolve(2, Catalog(), AllActive);
            CollectionAssert.AreEqual(new[] { "head" }, result.UserIds);
            Assert.IsFalse(result.IsBlocked);
        }

        [Test]
        public void HeadOnly_HeadAway_StaysBlocked_DeputyIsNotUsed()
        {
            var result = SectionApprovalRules.Resolve(2, Catalog(s => { s.HeadIsAway = true; s.DeputyMayApproveWhenHeadAway = false; }), AllActive);
            Assert.IsTrue(result.IsBlocked);
            Assert.AreEqual(0, result.UserIds.Count);
            StringAssert.Contains("head-only", result.BlockedReason);
        }

        [Test]
        public void DeputyAllowed_HeadAwayOrInactiveOrMissing_GoesToTheDeputyOnly()
        {
            CollectionAssert.AreEqual(new[] { "deputy" }, SectionApprovalRules.Resolve(2, Catalog(s => { s.HeadIsAway = true; s.DeputyMayApproveWhenHeadAway = true; }), AllActive).UserIds);
            CollectionAssert.AreEqual(new[] { "deputy" }, SectionApprovalRules.Resolve(2, Catalog(s => { s.HeadUserId = "gone"; s.DeputyMayApproveWhenHeadAway = true; }), AllActive).UserIds);
            CollectionAssert.AreEqual(new[] { "deputy" }, SectionApprovalRules.Resolve(2, Catalog(s => { s.HeadUserId = null; s.DeputyMayApproveWhenHeadAway = true; }), AllActive).UserIds);
            CollectionAssert.AreEqual(new[] { "head" }, SectionApprovalRules.Resolve(2, Catalog(s => s.DeputyMayApproveWhenHeadAway = true), AllActive).UserIds, "head present = head only, never both");
        }

        [Test]
        public void NoEligibleApprover_IsBlockedWithAVisibleReason()
        {
            var noOne = SectionApprovalRules.Resolve(2, Catalog(s => { s.HeadUserId = null; s.DeputyHeadUserId = null; s.DeputyMayApproveWhenHeadAway = true; }), AllActive);
            Assert.IsTrue(noOne.IsBlocked);
            StringAssert.Contains("Prep", noOne.BlockedReason);
            StringAssert.Contains("Settings > Sections", noOne.BlockedReason);

            var deputyGone = SectionApprovalRules.Resolve(2, Catalog(s => { s.HeadIsAway = true; s.DeputyHeadUserId = "gone"; s.DeputyMayApproveWhenHeadAway = true; }), AllActive);
            Assert.IsTrue(deputyGone.IsBlocked);
            StringAssert.Contains("deputy is inactive", deputyGone.BlockedReason);

            var noSection = SectionApprovalRules.Resolve(null, Catalog(), AllActive);
            Assert.IsTrue(noSection.IsBlocked);
            StringAssert.Contains("not in any section", noSection.BlockedReason);
        }

        [Test]
        public void SubGroupWithoutHeads_UsesTheParentSectionsHead()
        {
            var result = SectionApprovalRules.Resolve(4, Catalog(), AllActive);
            Assert.AreEqual(3, result.ApproverSectionId);
            CollectionAssert.AreEqual(new[] { "head" }, result.UserIds);
        }

        [Test]
        public void FilterStages_PersonRequests_DropTheRoomsOnlyStage_KeepTheInclPersonStage_NeverLeaveNoStage()
        {
            Func<int, string> names = id => id == 50 ? SectionApprovalRules.SectionHeadRoleName : id == 51 ? SectionApprovalRules.SectionHeadAllRequestsRoleName : "Procurement Officer";
            List<int> roles;
            List<string> users;

            SectionApprovalRules.FilterStagesForRequest(new List<int> { 50, 9 }, new List<string> { null, "named" }, names, true, true, out roles, out users);
            CollectionAssert.AreEqual(new[] { 9 }, roles);
            CollectionAssert.AreEqual(new[] { "named" }, users);

            SectionApprovalRules.FilterStagesForRequest(new List<int> { 51, 9 }, null, names, true, true, out roles, out users);
            CollectionAssert.AreEqual(new[] { 51, 9 }, roles);
            Assert.IsNull(users);

            SectionApprovalRules.FilterStagesForRequest(new List<int> { 50, 9 }, null, names, true, false, out roles, out users);
            CollectionAssert.AreEqual(new[] { 50, 9 }, roles, "room request in a section keeps the stage");

            SectionApprovalRules.FilterStagesForRequest(new List<int> { 50 }, null, names, false, false, out roles, out users);
            CollectionAssert.AreEqual(new[] { 50 }, roles, "never turned into 'no approval needed'");
        }

        private static FakeUnitOfWork ApprovalWorld(Action<OrganizationSection> prep = null)
        {
            var unitOfWork = School();
            if (prep != null)
            {
                prep(unitOfWork.Repository<OrganizationSection>().GetById(2));
            }

            unitOfWork.Seed(new Department { Id = 10, Name = "Academics", DepartmentKind = DepartmentKind.Administrative, IsActive = true, OrganizationId = 1 });
            unitOfWork.Seed(new Department { Id = 41, Name = "Prep Library", ParentDepartmentId = 10, DepartmentKind = DepartmentKind.Room, SectionId = 2, IsActive = true, IsRequisitionTarget = true, OrganizationId = 1 });
            unitOfWork.Seed(new Department { Id = 42, Name = "Prep Store", ParentDepartmentId = 41, DepartmentKind = DepartmentKind.Room, IsActive = true, IsRequisitionTarget = true, OrganizationId = 1 });
            unitOfWork.Seed(new Role { Id = 8, Name = "Department Head", IsActive = true, OrganizationId = 1 });
            unitOfWork.Seed(new Role { Id = 50, Name = SectionApprovalRules.SectionHeadRoleName, IsActive = true, OrganizationId = 1 });
            return unitOfWork;
        }

        [Test]
        public void SectionStage_Resolver_GoesToTheHead_EvenWithANamedPersonOrRoleHolders_AndInheritsTheSectionUpTheChain()
        {
            var unitOfWork = ApprovalWorld();
            var scope = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), 50, "hod", 41);
            Assert.AreEqual(StageApproverScopeKind.SectionHead, scope.Kind);
            Assert.IsTrue(scope.IsSectionStage);
            CollectionAssert.AreEqual(new[] { "head" }, scope.UserIds);

            var child = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), 50, null, 42);
            CollectionAssert.AreEqual(new[] { "head" }, child.UserIds, "a room with no section of its own uses its parent's section");
        }

        [Test]
        public void SectionStage_OnlyTheHeadMayApprove_NotTheHodAdminsOrTheRequester()
        {
            var unitOfWork = ApprovalWorld();
            var scope = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), 50, null, 41);

            Assert.DoesNotThrow(() => ApprovalWorkflowHelper.EnsureUserCanApprove(unitOfWork, null, null, false, 50, null, "requester", "head", ApprovalProcessCodes.Purchase, scope));
            Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(unitOfWork, null, 8, false, 50, null, "requester", "hod", ApprovalProcessCodes.Purchase, scope));
            Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(unitOfWork, null, 1, true, 50, null, "requester", "admin", ApprovalProcessCodes.Purchase, scope), "admin bypass does not apply");
            Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(unitOfWork, null, null, false, 50, null, "requester", "deputy", ApprovalProcessCodes.Purchase, scope), "deputy while the head is available");
            Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(unitOfWork, null, null, false, 50, null, "head", "head", ApprovalProcessCodes.Purchase, scope), "own request");

            Assert.IsTrue(ApprovalWorkflowHelper.CanUserActOnStage(unitOfWork, "requester", "head", false, null, 50, null, scope));
            Assert.IsFalse(ApprovalWorkflowHelper.CanUserActOnStage(unitOfWork, "requester", "hod", false, 8, 50, null, scope));
            Assert.IsFalse(ApprovalWorkflowHelper.CanUserActOnStage(unitOfWork, "requester", "admin", true, 1, 50, null, scope));
            Assert.IsFalse(ApprovalWorkflowHelper.CanUserActOnStage(unitOfWork, "head", "head", true, null, 50, null, scope));
        }

        [Test]
        public void SectionStage_Blocked_NobodyCanAct_AndTheReasonIsShown()
        {
            var unitOfWork = ApprovalWorld(s => { s.HeadIsAway = true; s.DeputyMayApproveWhenHeadAway = false; });
            var scope = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), 50, null, 41);

            Assert.IsNotNull(scope.BlockedReason);
            var ex = Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(unitOfWork, null, 1, true, 50, null, "requester", "deputy", ApprovalProcessCodes.Purchase, scope));
            Assert.AreEqual(scope.BlockedReason, ex.Message);
            foreach (var user in new[] { "head", "deputy", "hod", "admin" })
            {
                Assert.IsFalse(ApprovalWorkflowHelper.CanUserActOnStage(unitOfWork, "requester", user, true, 1, 50, null, scope), user);
            }
        }

        [Test]
        public void SectionStage_DeputyAllowedAndHeadAway_DeputyApproves_HeadDoesNot()
        {
            var unitOfWork = ApprovalWorld(s => { s.HeadIsAway = true; s.DeputyMayApproveWhenHeadAway = true; });
            var scope = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), 50, null, 41);

            Assert.IsTrue(ApprovalWorkflowHelper.CanUserActOnStage(unitOfWork, "requester", "deputy", false, null, 50, null, scope));
            Assert.IsFalse(ApprovalWorkflowHelper.CanUserActOnStage(unitOfWork, "requester", "head", false, null, 50, null, scope));
        }

        [Test]
        public void OtherStageRoles_AreNotAffected()
        {
            var unitOfWork = ApprovalWorld();
            var scope = StageApproverScopeResolver.ResolveFor(unitOfWork, Users(), 8, null, 41);
            Assert.AreNotEqual(StageApproverScopeKind.SectionHead, scope.Kind);
            Assert.IsFalse(scope.IsSectionStage);
        }

        [TestCase("Section Head", true, false)]
        [TestCase("section head ", true, false)]
        [TestCase("Section Head (incl. person requests)", true, true)]
        [TestCase("Department Head", false, false)]
        [TestCase(null, false, false)]
        public void SectionStageRoleNames(string name, bool isStage, bool person)
        {
            Assert.AreEqual(isStage, SectionApprovalRules.IsSectionStageRoleName(name));
            Assert.AreEqual(person, SectionApprovalRules.AppliesToPersonRequests(name));
        }

        // ---- Visibility flags ----

        [Test]
        public void Visibility_FlagsOff_NoWholeSection_FlagsOn_SectionAndItsSubGroups()
        {
            var unitOfWork = School();
            var sections = unitOfWork.Repository<OrganizationSection>();
            Assert.AreEqual(0, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "head").Count, "off by default");

            sections.GetById(3).HeadSeesAllAssets = true;
            CollectionAssert.AreEquivalent(new[] { 3, 4, 5 }, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "head"));
            Assert.AreEqual(0, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "deputy").Count, "deputy has its own flag");

            sections.GetById(2).DeputySeesAllAssets = true;
            CollectionAssert.AreEquivalent(new[] { 2 }, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "DEPUTY"));

            sections.GetById(5).IsActive = false;
            CollectionAssert.AreEquivalent(new[] { 3, 4 }, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "head"), "inactive sub-group not included");
            Assert.AreEqual(0, SectionVisibilityRules.VisibleSectionIds(OrganizationSectionService.LoadCatalog(unitOfWork), "hod").Count);
        }

        private static DepartmentScopeService Scope(FakeUnitOfWork unitOfWork, string userId)
        {
            var currentUser = new Mock<ICurrentUserContext>();
            currentUser.Setup(x => x.UserId).Returns(userId);
            var userService = new Mock<IUserService>();
            userService.Setup(x => x.GetById(userId)).Returns(new UserVm { Id = userId, DepartmentId = 99, IsActive = true });
            var authorization = new Mock<IAuthorizationService>();
            authorization.Setup(x => x.HasPermission(It.IsAny<string>(), It.IsAny<string>())).Returns(false);
            return new DepartmentScopeService(unitOfWork, currentUser.Object, userService.Object, new FakeOrganizationScopeService(companyAdmin: false), authorization.Object);
        }

        [Test]
        public void DepartmentScope_HeadSeesTheWholeSectionOnlyWithTheFlagOn()
        {
            var unitOfWork = School();
            unitOfWork.Seed(new Department { Id = 99, Name = "Head office", DepartmentKind = DepartmentKind.Administrative, IsActive = true });
            unitOfWork.Seed(new Department { Id = 20, Name = "Year 10", DepartmentKind = DepartmentKind.Grade, SectionId = 4, IsActive = true });
            unitOfWork.Seed(new Department { Id = 21, Name = "Year 3", DepartmentKind = DepartmentKind.Grade, SectionId = 2, IsActive = true });

            var off = Scope(unitOfWork, "head");
            Assert.IsNull(off.SectionScopeUserId);
            Assert.Throws<BusinessException>(() => off.EnsureCanAccessDepartmentId(20));

            unitOfWork.Repository<OrganizationSection>().GetById(3).HeadSeesAllAssets = true;
            var on = Scope(unitOfWork, "head");
            Assert.AreEqual("head", on.SectionScopeUserId);
            CollectionAssert.AreEquivalent(new[] { 20 }, on.SectionScopeDepartmentIds);
            Assert.DoesNotThrow(() => on.EnsureCanAccessDepartmentId(20));
            Assert.Throws<BusinessException>(() => on.EnsureCanAccessDepartmentId(21), "Prep is another section");

            var hod = Scope(unitOfWork, "hod");
            Assert.IsNull(hod.SectionScopeUserId);
        }

        [Test]
        public void ScopeSql_OnlyWidensForTheHeadOrDeputyWithTheirFlag_InTheSameCompany()
        {
            var sql = AssetManagement.Infrastructure.Queries.SqlQueryHelper.SectionScopeSql;
            StringAssert.Contains("@SectionScopeUserId IS NOT NULL", sql);
            StringAssert.Contains("ss.[HeadSeesAllAssets] = 1 AND ss.[HeadUserId] = @SectionScopeUserId", sql);
            StringAssert.Contains("ss.[DeputySeesAllAssets] = 1 AND ss.[DeputyHeadUserId] = @SectionScopeUserId", sql);
            StringAssert.Contains("ss.[OrganizationId] = dss.[OrganizationId]", sql);
            StringAssert.Contains("ss.[IsActive] = 1", sql);
        }

        // ---- Sub-type names ----

        [TestCase("Prep chair", "Prep")]
        [TestCase("Chair (KG)", "KG")]
        [TestCase("Senior School desk", "Senior School")]
        [TestCase("Chair - OLEVEL", "O levels")]
        [TestCase("Preparation table", null)]
        [TestCase("Kgx stool", null)]
        [TestCase("Student chair", null)]
        public void SubTypeName_MayNotContainASectionNameOrCode(string name, string clash)
        {
            Assert.AreEqual(clash, SectionRules.FindSectionNameInSubTypeName(name, School().Repository<OrganizationSection>().GetAll()));
        }

        // ---- Catalog ----

        [Test]
        public void Catalog_LabelsSubGroups_ResolvesLegacyTokens_AndInheritsTagPrefixes()
        {
            var unitOfWork = School();
            unitOfWork.Repository<OrganizationSection>().GetById(3).TagPrefix = "SS";
            var catalog = OrganizationSectionService.LoadCatalog(unitOfWork);

            Assert.AreEqual("Senior School / O levels", catalog.Label(4));
            Assert.AreEqual(3, catalog.TopLevel(5).Id);
            CollectionAssert.AreEquivalent(new[] { 3, 4, 5 }, catalog.ExpandIds(3));
            CollectionAssert.AreEquivalent(new[] { 4 }, catalog.ExpandIds(4));
            Assert.AreEqual("SS", catalog.TagPrefixFor(4));
            Assert.AreEqual(2, catalog.ResolveToken("Prep"), "old ?Section=Prep links keep working");
            Assert.AreEqual(2, catalog.ResolveToken("prep"));
            Assert.AreEqual(1, catalog.ResolveToken("KG"));
            Assert.IsNull(catalog.ResolveToken("Nope"));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, catalog.Ordered(false).Select(x => x.Id).ToArray(), "parents then their sub-groups");
        }

        [Test]
        public void Catalog_IgnoresOtherCompanysRows_WhenGivenThem()
        {
            var unitOfWork = School();
            var other = Section(9, "Other Prep", "OPREP", 1);
            other.OrganizationId = 2;
            unitOfWork.Seed(other);
            var catalog = new SectionCatalog(unitOfWork.Repository<OrganizationSection>().GetAll().Where(x => x.OrganizationId == 1));
            Assert.IsNull(catalog.Get(9));
        }

        // ---- No "Grade" in rendered views ----

        [Test]
        public void Views_ShowNoGradeText_OnlyYear()
        {
            var root = RepositoryRoot();
            var visibleGrade = new Regex(@"(?<![.\w'""\-@#])(?<!var )grades?\b(?![\w'""(=\-.])", RegexOptions.IgnoreCase);
            var hits = new List<string>();
            foreach (var file in Directory.GetFiles(Path.Combine(root, "src", "AssetManagement.Web", "Views"), "*.cshtml", SearchOption.AllDirectories))
            {
                var text = Regex.Replace(File.ReadAllText(file), @"@\*.*?\*@", string.Empty, RegexOptions.Singleline);
                var lines = text.Split('\n');
                for (var i = 0; i < lines.Length; i++)
                {
                    if (!lines[i].Trim().StartsWith("//") && visibleGrade.IsMatch(lines[i]))
                    {
                        hits.Add(Path.GetFileName(file) + ":" + (i + 1) + ": " + lines[i].Trim());
                    }
                }
            }

            CollectionAssert.IsEmpty(hits);
        }

        [TestCase("Grade 5", "Year 5")]
        [TestCase("Grade 10 homerooms", "Year 10 homerooms")]
        [TestCase("grade 3", "Year 3")]
        public void GradeDisplay_ShowsYear(string stored, string shown)
        {
            Assert.AreEqual(shown, GradeDisplay.ToYear(stored));
        }

        [Test]
        public void SectionsController_IsSettingsManageGuarded_PostsHaveAntiForgery_AndNeverPrints()
        {
            var type = typeof(AssetManagement.Web.Controllers.SectionsController);
            Assert.IsTrue(type.GetCustomAttributesData().Any(x => x.Constructor.DeclaringType.Name == "PermissionAuthorizeAttribute" && (string)x.ConstructorArguments[0].Value == "Settings.Manage"));
            var posts = type.GetMethods().Where(m => m.GetCustomAttributesData().Any(a => a.Constructor.DeclaringType.Name == "HttpPostAttribute")).ToList();
            Assert.GreaterOrEqual(posts.Count, 4);
            foreach (var post in posts)
            {
                Assert.IsTrue(post.GetCustomAttributesData().Any(a => a.Constructor.DeclaringType.Name == "ValidateAntiForgeryTokenAttribute"), post.Name);
            }

            foreach (var file in Directory.GetFiles(Path.Combine(RepositoryRoot(), "src", "AssetManagement.Web", "Views", "Sections"), "*.cshtml")
                .Concat(new[] { Path.Combine(RepositoryRoot(), "src", "AssetManagement.Web", "Controllers", "SectionsController.cs") }))
            {
                Assert.IsFalse(Regex.IsMatch(File.ReadAllText(file), @"9100|9101|BrowserPrint|window\.print", RegexOptions.IgnoreCase), file);
            }
        }

        private static string RepositoryRoot()
        {
            var fromEnvironment = Environment.GetEnvironmentVariable("CODEXASSET_ROOT");
            if (!string.IsNullOrWhiteSpace(fromEnvironment) && Directory.Exists(Path.Combine(fromEnvironment, "src", "AssetManagement.Application")))
            {
                return fromEnvironment;
            }

            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "src", "AssetManagement.Application")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            Assert.Inconclusive("Repository root not found.");
            return null;
        }
    }
}
