using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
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
    /// <summary>
    /// Migration 116: company-managed sections on departments, Years, classes and rooms (Department.SectionId).
    /// Nothing is hard-coded: the tests seed their own sections; a company with none gets one school-wide tree.
    /// </summary>
    [TestFixture]
    public class DepartmentSectionTests
    {
        internal const int Kg = 1;
        internal const int Prep = 2;
        internal const int Senior = 3;

        private sealed class CapturingAuditWriter : IAuditWriter
        {
            public readonly List<string[]> Entries = new List<string[]>();

            public void Write(string action, string entityType, string entityId, string oldValues, string newValues)
            {
                Entries.Add(new[] { action, entityId, oldValues, newValues });
            }
        }

        internal static FakeUnitOfWork WithSections(FakeUnitOfWork unitOfWork = null)
        {
            unitOfWork = unitOfWork ?? new FakeUnitOfWork();
            unitOfWork.Seed(new OrganizationSection { Id = Kg, OrganizationId = 1, Code = "KG", Name = "KG", DisplayOrder = 1, IsActive = true });
            unitOfWork.Seed(new OrganizationSection { Id = Prep, OrganizationId = 1, Code = "PREP", Name = "Prep", DisplayOrder = 2, IsActive = true });
            unitOfWork.Seed(new OrganizationSection { Id = Senior, OrganizationId = 1, Code = "SENIOR", Name = "Senior School", DisplayOrder = 3, IsActive = true });
            return unitOfWork;
        }

        private static DepartmentService CreateService(FakeUnitOfWork unitOfWork, IAuditWriter audit = null)
        {
            return new DepartmentService(
                unitOfWork,
                new PermissiveDepartmentScopeService(),
                new FakeReferenceDataCache(),
                new FakeOrganizationScopeService(),
                audit,
                null,
                new FakeCurrentUserContext("test-user"),
                new NoOpAuthorizationService());
        }

        private static DepartmentVm Vm(int id, string name, string code, DepartmentKind kind, int? section = null, int? parent = null, int? sort = null)
        {
            return new DepartmentVm
            {
                Id = id,
                Name = name,
                Code = code,
                DepartmentKind = kind,
                ParentDepartmentId = parent,
                SectionId = section,
                SortOrder = sort,
                IsActive = true
            };
        }

        [Test]
        public void NewRows_HaveNoSection_SchoolWide()
        {
            Assert.IsNull(new Department().SectionId);
            Assert.IsNull(new Department().SortOrder);
        }

        [Test]
        public void GradeSortNumber_FromSortOrderElseYearCode()
        {
            Assert.AreEqual(0, DepartmentSectionHelper.ParseGradeNumber("G00"));
            Assert.AreEqual(10, DepartmentSectionHelper.ParseGradeNumber("g10"));
            Assert.IsNull(DepartmentSectionHelper.ParseGradeNumber("PREP"));
            Assert.IsNull(DepartmentSectionHelper.ParseGradeNumber("G001"));
            Assert.AreEqual(7, DepartmentSectionHelper.EffectiveSortNumber(7, "G03"), "explicit sort number wins");
            Assert.AreEqual(3, DepartmentSectionHelper.EffectiveSortNumber(null, "G03"));
            Assert.AreEqual(int.MaxValue, DepartmentSectionHelper.EffectiveSortNumber(null, "FORM1"));
        }

        [Test]
        public void ReportIntersect_AllOfSectionWhenNothingTicked_TickedOnesInSection_SentinelWhenEmpty()
        {
            Assert.AreEqual(new[] { 1, 2 }, DepartmentSectionHelper.IntersectForReport(new[] { 1, 2 }, null).ToArray());
            Assert.AreEqual(new[] { 1, 2 }, DepartmentSectionHelper.IntersectForReport(new[] { 1, 2 }, new List<int>()).ToArray());
            Assert.AreEqual(new[] { 2 }, DepartmentSectionHelper.IntersectForReport(new[] { 1, 2 }, new List<int> { 2, 9 }).ToArray());
            Assert.AreEqual(new[] { -1 }, DepartmentSectionHelper.IntersectForReport(new[] { 1, 2 }, new List<int> { 9 }).ToArray(), "ticked departments outside the section = no data, never 'all'");
            Assert.AreEqual(new[] { -1 }, DepartmentSectionHelper.IntersectForReport(new int[0], null).ToArray(), "empty section = no data, never 'all'");
        }

        // ---- Tree: grouped by the company's sections in its own order, then school-wide ----

        [Test]
        public void TreeSections_FollowTheCompanysSectionOrder_ThenSchoolWide()
        {
            var service = CreateService(WithSections());
            var departments = new List<DepartmentVm>
            {
                Vm(1, "Year 1", "G01", DepartmentKind.Grade),
                Vm(2, "Year 2", "G02", DepartmentKind.Grade, Prep),
                Vm(3, "KG", "KG", DepartmentKind.Grade, Kg),
                Vm(4, "2 Red", "G02R", DepartmentKind.Class, Prep, 2)
            };

            var sections = service.GetTreeSections(departments).ToList();

            Assert.AreEqual(new[] { "KG", "Year 2", "Year 1" }, sections.Select(x => x.Title).ToArray());
            Assert.AreEqual(new int?[] { Kg, Prep, null }, sections.Select(x => x.SectionGroupId).ToArray());
            Assert.AreEqual(new[] { "KG", "Prep", SectionCatalog.NoSectionLabel }, sections.Select(x => x.SectionGroupLabel).ToArray());
            Assert.AreEqual(new[] { 4 }, sections[1].Items[0].Children.Select(x => x.Id).ToArray(), "the Year shows its class");
        }

        [Test]
        public void TreeSections_RenamedAndReorderedSections_AreFollowed_NothingIsHardCoded()
        {
            var unitOfWork = WithSections();
            var kg = unitOfWork.Repository<OrganizationSection>().GetById(Kg);
            kg.Name = "Early Years";
            kg.DisplayOrder = 9;
            var service = CreateService(unitOfWork);

            var sections = service.GetTreeSections(new List<DepartmentVm>
            {
                Vm(2, "Year 2", "G02", DepartmentKind.Grade, Prep),
                Vm(3, "Nursery", "KG", DepartmentKind.Grade, Kg)
            }).ToList();

            Assert.AreEqual(new int?[] { Prep, Kg }, sections.Select(x => x.SectionGroupId).ToArray());
            Assert.AreEqual("Early Years", sections[1].SectionGroupLabel);
        }

        [Test]
        public void TreeSections_YearsSortNumerically_NotByTheOldHardCodedList_AndNonGCodesAreShown()
        {
            var service = CreateService(new FakeUnitOfWork());
            var departments = new List<DepartmentVm>
            {
                Vm(1, "Year 10", "G10", DepartmentKind.Grade),
                Vm(2, "Year 2", "G02", DepartmentKind.Grade),
                Vm(3, "Form 1", "FORM1", DepartmentKind.Grade, null, null, 5),
                Vm(4, "Zeta", "ZETA", DepartmentKind.Grade)
            };

            var titles = service.GetTreeSections(departments).Select(x => x.Title).ToArray();

            Assert.AreEqual(new[] { "Year 2", "Form 1", "Year 10", "Zeta" }, titles);
        }

        [Test]
        public void TreeSections_CompanyWithZeroSections_HasOneSchoolWideGroup_SoNothingChanges()
        {
            var service = CreateService(new FakeUnitOfWork());
            var departments = new List<DepartmentVm>
            {
                Vm(1, "Year 1", "G01", DepartmentKind.Grade),
                Vm(2, "1A", "G01A", DepartmentKind.Class, null, 1),
                Vm(5, "Finance", "FIN", DepartmentKind.Administrative),
                Vm(6, "Store", "STORE", DepartmentKind.Room, null, 5)
            };

            var sections = service.GetTreeSections(departments).ToList();

            Assert.AreEqual(new[] { "Year 1", "Administration" }, sections.Select(x => x.Title).ToArray());
            Assert.IsTrue(sections.All(x => x.SectionGroupId == null));
        }

        [Test]
        public void TreeSections_UnitPointingAtAnotherCompanysSection_IsShownSchoolWide()
        {
            // The catalog only holds the current company's sections; an unknown id is never trusted as a group.
            var service = CreateService(WithSections());
            var sections = service.GetTreeSections(new List<DepartmentVm> { Vm(1, "Year 1", "G01", DepartmentKind.Grade, 999) }).ToList();
            Assert.AreEqual(new int?[] { null }, sections.Select(x => x.SectionGroupId).ToArray());
        }

        [Test]
        public void TreeSections_SectionRoomsUnderASchoolWideAdminDepartment_AppearInTheirSectionOnly()
        {
            var service = CreateService(WithSections());
            var departments = new List<DepartmentVm>
            {
                Vm(5, "Operations", "OPS", DepartmentKind.Administrative),
                Vm(6, "Store", "STORE", DepartmentKind.Room, null, 5),
                Vm(7, "Prep Library", "PLIB", DepartmentKind.Room, Prep, 5)
            };

            var sections = service.GetTreeSections(departments).ToList();

            Assert.AreEqual(2, sections.Count);
            Assert.AreEqual(Prep, sections[0].SectionGroupId);
            Assert.AreEqual(new[] { 7 }, sections[0].Items[0].Children.Select(x => x.Id).ToArray());
            Assert.IsNull(sections[1].SectionGroupId);
            Assert.AreEqual(new[] { 6 }, sections[1].Items[0].Children.Select(x => x.Id).ToArray());
            Assert.AreEqual(5, sections[0].Items[0].Id);
            Assert.AreEqual(5, sections[1].Items[0].Id);
        }

        [Test]
        public void TreeSections_IndependentSectionRoom_GoesToThatSectionsOtherCard()
        {
            var service = CreateService(WithSections());
            var departments = new List<DepartmentVm>
            {
                Vm(7, "Prep Field", "PFIELD", DepartmentKind.Room, Prep),
                Vm(8, "Sports Field", "SFIELD", DepartmentKind.Room)
            };

            var sections = service.GetTreeSections(departments).ToList();

            Assert.AreEqual(2, sections.Count);
            Assert.AreEqual("Other", sections[0].Title);
            Assert.AreEqual(Prep, sections[0].SectionGroupId);
            Assert.AreEqual(new[] { 7 }, sections[0].Items.Select(x => x.Id).ToArray());
            Assert.AreEqual(new[] { 8 }, sections[1].Items.Select(x => x.Id).ToArray());
        }

        [Test]
        public void BuildTreeOptions_SectionOrderFirst_YearsBySortNumber()
        {
            var first = Vm(3, "KG", "KG", DepartmentKind.Grade, Kg);
            first.SectionSortKey = 0;
            var options = DepartmentTreeHelper.BuildTreeOptions(new List<DepartmentVm>
            {
                Vm(1, "Year 10", "G10", DepartmentKind.Grade),
                Vm(2, "Year 2", "G02", DepartmentKind.Grade),
                first
            }, false);

            Assert.AreEqual(new[] { 3, 2, 1 }, options.Select(x => x.Key).ToArray());
        }

        // ---- Create Year / Create Class ----

        [Test]
        public void CreateGrade_WithSectionAndSortNumber_AuditsTheSection()
        {
            var unitOfWork = WithSections();
            var audit = new CapturingAuditWriter();
            var service = CreateService(unitOfWork, audit);

            var id = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.Grade,
                Name = "KG",
                Code = "kg",
                SectionId = Kg,
                SortOrder = 0
            });

            var created = unitOfWork.Repository<Department>().GetById(id);
            Assert.AreEqual(DepartmentKind.Grade, created.DepartmentKind);
            Assert.AreEqual("KG", created.Code);
            Assert.AreEqual(Kg, created.SectionId);
            Assert.AreEqual(0, created.SortOrder);
            Assert.IsFalse(created.ParentDepartmentId.HasValue);
            Assert.IsTrue(audit.Entries.Any(x => x[0] == "Departments.Create" && x[3].Contains("SectionId=" + Kg)));
        }

        [Test]
        public void CreateGrade_DefaultsToSchoolWide()
        {
            var unitOfWork = WithSections();
            var id = CreateService(unitOfWork).CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.Grade,
                Name = "Form 1",
                Code = "FORM1"
            });

            Assert.IsNull(unitOfWork.Repository<Department>().GetById(id).SectionId);
        }

        [Test]
        public void Create_RejectsAnUnknownOrInactiveSection()
        {
            var unitOfWork = WithSections();
            unitOfWork.Repository<OrganizationSection>().GetById(Prep).IsActive = false;
            var service = CreateService(unitOfWork);

            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "Year 5", Code = "G05", SectionId = 999 }));
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "Year 5", Code = "G05", SectionId = Prep }));
            Assert.AreEqual(0, unitOfWork.Repository<Department>().GetAll().Count());
        }

        [Test]
        public void CreateGrade_RejectsMissingNameOrCode_DuplicateCode_DuplicateName_AndBadSortNumber()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department { Id = 1, Name = "Year 1", Code = "G01", DepartmentKind = DepartmentKind.Grade, IsActive = true });
            var service = CreateService(unitOfWork);

            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "", Code = "G05" }));
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "Year 5", Code = "" }));
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "Other", Code = "g01" }), "duplicate code");
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "year 1", Code = "G09" }), "duplicate year name");
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "Year 6", Code = "G06", SortOrder = 1000 }));
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Grade, Name = "Year 6", Code = "G06", SortOrder = -1 }));
            Assert.AreEqual(1, unitOfWork.Repository<Department>().GetAll().Count(), "nothing was created by the rejected calls");
        }

        [Test]
        public void CreateClass_TakesTheYearsSection_AndGeneratesACode()
        {
            var unitOfWork = WithSections();
            unitOfWork.Seed(new Department { Id = 2, Name = "Year 2", Code = "G02", DepartmentKind = DepartmentKind.Grade, SectionId = Prep, IsActive = true });
            var service = CreateService(unitOfWork);

            var id = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.Class,
                ParentDepartmentId = 2,
                Name = "Red",
                TagInitials = "PP-RED"
            });

            var created = unitOfWork.Repository<Department>().GetById(id);
            Assert.AreEqual(DepartmentKind.Class, created.DepartmentKind);
            Assert.AreEqual(2, created.ParentDepartmentId);
            Assert.AreEqual(Prep, created.SectionId);
            Assert.AreEqual("G02RED", created.Code);
            Assert.AreEqual("PP-RED", created.AssetTagPrefix);
        }

        [Test]
        public void CreateClass_MakesTheCodeUnique_AndRejectsDuplicateNameUnderTheSameYear()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department { Id = 1, Name = "Year 3", Code = "G03", DepartmentKind = DepartmentKind.Grade, IsActive = true });
            unitOfWork.Seed(new Department { Id = 10, Name = "3C", Code = "G03C", ParentDepartmentId = 1, DepartmentKind = DepartmentKind.Class, IsActive = true });
            var service = CreateService(unitOfWork);

            var id = service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Class, ParentDepartmentId = 1, Name = "C!", TagInitials = "YR3-CX" });
            var code = unitOfWork.Repository<Department>().GetById(id).Code;
            Assert.AreNotEqual("G03C", code);
            Assert.IsTrue(code.StartsWith("G03C"));
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Class, ParentDepartmentId = 1, Name = "3c" }));
        }

        [Test]
        public void CreateClass_RequiresAnActiveYear()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new Department { Id = 1, Name = "Old", Code = "G09", DepartmentKind = DepartmentKind.Grade, IsActive = false });
            unitOfWork.Seed(new Department { Id = 5, Name = "Finance", Code = "FIN", DepartmentKind = DepartmentKind.Administrative, IsActive = true });
            var service = CreateService(unitOfWork);

            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Class, Name = "A" }), "no year chosen");
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Class, ParentDepartmentId = 1, Name = "A" }), "inactive year");
            Assert.Throws<BusinessException>(() => service.CreateFromWizard(new DepartmentCreateVm { SetupMode = DepartmentSetupModes.Class, ParentDepartmentId = 5, Name = "A" }), "not a year");
        }

        [Test]
        public void BuildSingleClassCode_YearCodePlusLettersAndDigits_CappedAtTwenty()
        {
            Assert.AreEqual("G03C", DepartmentService.BuildSingleClassCode("G03", "C"));
            Assert.AreEqual("G03C", DepartmentService.BuildSingleClassCode("G03", "3C"), "leading year number is not repeated");
            Assert.AreEqual("G00RED", DepartmentService.BuildSingleClassCode("G00", "Red"));
            Assert.AreEqual(20, DepartmentService.BuildSingleClassCode("ABCDEFGHIJKLMNOP", "Very long class name").Length);
        }

        // ---- Section flows through the other create paths ----

        [Test]
        public void CreateNormalDepartment_AndIndependentRoom_UseTheChosenSection()
        {
            var unitOfWork = WithSections();
            var service = CreateService(unitOfWork);

            var roomId = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.Room,
                Name = "Prep Gala",
                Code = "GALA",
                TagInitials = "PP-GALA",
                SectionId = Prep
            });
            var deptId = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.Normal,
                Name = "Bursary",
                Code = "BURSARY"
            });

            Assert.AreEqual(Prep, unitOfWork.Repository<Department>().GetById(roomId).SectionId);
            Assert.IsNull(unitOfWork.Repository<Department>().GetById(deptId).SectionId, "school-wide by default (Bursary, Transport, Admin)");
        }

        [Test]
        public void CreateRoomAndSubDepartment_InheritTheParentsSection_WhenNoneChosen()
        {
            var unitOfWork = WithSections();
            unitOfWork.Seed(new Department { Id = 5, Name = "Prep Admin", Code = "PADM", DepartmentKind = DepartmentKind.Administrative, SectionId = Prep, IsActive = true });
            var service = CreateService(unitOfWork);

            var subId = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.SubDepartment,
                ParentDepartmentId = 5,
                LockedParentDepartmentId = 5,
                Name = "Resources"
            });
            var roomId = service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.Room,
                ParentDepartmentId = 5,
                LockedParentDepartmentId = 5,
                Name = "Store",
                TagInitials = "PP-STORE"
            });

            Assert.AreEqual(Prep, unitOfWork.Repository<Department>().GetById(subId).SectionId);
            Assert.AreEqual(Prep, unitOfWork.Repository<Department>().GetById(roomId).SectionId);
        }

        [Test]
        public void GradeWithStreamsWizard_UsesTheChosenSectionForYearAndClasses_AndNamesItYearN()
        {
            var unitOfWork = WithSections();
            var service = CreateService(unitOfWork);

            service.CreateFromWizard(new DepartmentCreateVm
            {
                SetupMode = DepartmentSetupModes.GradeStreams,
                GradeNumber = 1,
                SelectedStreams = "A,B",
                SectionId = Prep
            });

            var all = unitOfWork.Repository<Department>().GetAll().ToList();
            Assert.IsTrue(all.Count >= 3);
            Assert.IsTrue(all.All(x => x.SectionId == Prep));
            Assert.IsTrue(all.Any(x => x.DepartmentKind == DepartmentKind.Grade && x.Name == "Year 1"), "new Years are named Year N, never Grade N");
            Assert.IsFalse(all.Any(x => (x.Name ?? string.Empty).Contains("Grade") || (x.Description ?? string.Empty).Contains("Grade")));
        }

        // ---- Update ----

        [Test]
        public void Update_ChangingAYearsSection_MovesItsClassesThatWereInTheOldSection_AndAudits()
        {
            var unitOfWork = WithSections();
            var audit = new CapturingAuditWriter();
            unitOfWork.Seed(new Department { Id = 20, Name = "Year 2", Code = "G02", DepartmentKind = DepartmentKind.Grade, IsActive = true });
            unitOfWork.Seed(new Department { Id = 21, Name = "Red", Code = "G02R", ParentDepartmentId = 20, DepartmentKind = DepartmentKind.Class, IsActive = true });
            unitOfWork.Seed(new Department { Id = 22, Name = "Blue", Code = "G02B", ParentDepartmentId = 20, DepartmentKind = DepartmentKind.Class, IsActive = true, SectionId = Prep });
            var service = CreateService(unitOfWork, audit);

            service.Update(new DepartmentVm
            {
                Id = 20,
                Name = "Year 2",
                Code = "G02",
                DepartmentKind = DepartmentKind.Grade,
                IsActive = true,
                SectionId = Prep,
                SectionFieldPosted = true,
                SortOrder = 2,
                RequisitionFlowMode = RequisitionFlowMode.InheritParent
            });

            var repo = unitOfWork.Repository<Department>();
            Assert.AreEqual(Prep, repo.GetById(20).SectionId);
            Assert.AreEqual(2, repo.GetById(20).SortOrder);
            Assert.AreEqual(Prep, repo.GetById(21).SectionId, "class that was on the old section follows the Year");
            Assert.AreEqual(Prep, repo.GetById(22).SectionId);
            Assert.IsTrue(audit.Entries.Any(x => x[1] == "20" && (x[2] ?? string.Empty).Contains("SectionId=-") && (x[3] ?? string.Empty).Contains("SectionId=" + Prep)), "Year audit shows old and new section");
            Assert.IsTrue(audit.Entries.Any(x => x[1] == "21" && (x[3] ?? string.Empty).Contains("SectionId=" + Prep)), "follower class is audited too");
        }

        [Test]
        public void Update_ClassThatWasSetToADifferentSection_IsNotDraggedAlongByTheYear()
        {
            var unitOfWork = WithSections();
            unitOfWork.Seed(new Department { Id = 20, Name = "Year 1", Code = "G01", DepartmentKind = DepartmentKind.Grade, IsActive = true, SectionId = Prep });
            unitOfWork.Seed(new Department { Id = 21, Name = "Odd", Code = "G01O", ParentDepartmentId = 20, DepartmentKind = DepartmentKind.Class, IsActive = true, SectionId = Senior });
            var service = CreateService(unitOfWork);

            service.Update(new DepartmentVm
            {
                Id = 20,
                Name = "Year 1",
                Code = "G01",
                DepartmentKind = DepartmentKind.Grade,
                IsActive = true,
                SectionId = Kg,
                SectionFieldPosted = true,
                RequisitionFlowMode = RequisitionFlowMode.InheritParent
            });

            var repo = unitOfWork.Repository<Department>();
            Assert.AreEqual(Kg, repo.GetById(20).SectionId);
            Assert.AreEqual(Senior, repo.GetById(21).SectionId);
        }

        [Test]
        public void Update_WithoutTheSectionBox_LeavesTheStoredSectionAlone_WithTheBoxNullMeansSchoolWide()
        {
            var unitOfWork = WithSections();
            unitOfWork.Seed(new Department { Id = 7, Name = "Prep Field", Code = "PFIELD", DepartmentKind = DepartmentKind.Room, IsActive = true, SectionId = Prep, IsRequisitionTarget = true });
            var service = CreateService(unitOfWork);

            service.Update(new DepartmentVm
            {
                Id = 7,
                Name = "Prep Field 2",
                Code = "PFIELD",
                DepartmentKind = DepartmentKind.Room,
                IsActive = true,
                IsRequisitionTarget = true,
                SectionId = null,
                SectionFieldPosted = false,
                RequisitionFlowMode = RequisitionFlowMode.InheritParent
            });

            Assert.AreEqual(Prep, unitOfWork.Repository<Department>().GetById(7).SectionId);
            Assert.AreEqual("Prep Field 2", unitOfWork.Repository<Department>().GetById(7).Name);

            service.Update(new DepartmentVm
            {
                Id = 7,
                Name = "Field",
                Code = "PFIELD",
                DepartmentKind = DepartmentKind.Room,
                IsActive = true,
                IsRequisitionTarget = true,
                SectionId = null,
                SectionFieldPosted = true,
                RequisitionFlowMode = RequisitionFlowMode.InheritParent
            });
            Assert.IsNull(unitOfWork.Repository<Department>().GetById(7).SectionId, "shared rooms can be made school-wide");
        }

        [Test]
        public void MapDepartment_CarriesSectionLabelAndSortOrderToTheViewModel()
        {
            var unitOfWork = WithSections();
            unitOfWork.Seed(new Department { Id = 2, Name = "KG", Code = "KG", DepartmentKind = DepartmentKind.Grade, IsActive = true, SectionId = Kg, SortOrder = 0 });
            var vm = CreateService(unitOfWork).GetById(2);

            Assert.AreEqual(Kg, vm.SectionId);
            Assert.AreEqual(0, vm.SortOrder);
            var listed = CreateService(unitOfWork).GetAll().Single(x => x.Id == 2);
            Assert.AreEqual("KG", listed.SectionLabel);
            Assert.AreEqual(0, listed.SectionSortKey);
        }
    }
}
