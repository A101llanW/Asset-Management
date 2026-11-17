using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Departments
{
    /// <summary>
    /// 2026-11-13 (Allan, tag-to-register phase 2): editable "Tag initials" (Department.AssetTagPrefix, migration 102) on
    /// the department / sub-department / room Edit screen. Departments.EditRoomCode (its own Roles-page right, not Departments.Edit or Settings.Manage) is required; A-Z, 0-9, single hyphens, 2-20
    /// characters, no trailing number group; unique among active units of the company (a section prefix match only warns);
    /// only NEW tags change; every change is audited. The Settings › Asset tags editor uses the same rules.
    /// </summary>
    [TestFixture]
    public class TagInitialsTests
    {
        [TestCase("art", "ART")]
        [TestCase(" art room ", "ART-ROOM")]
        [TestCase("lab_2b", "LAB-2B")]
        [TestCase("ACADEM-EXAMINAT", "ACADEM-EXAMINAT")]
        [TestCase("ART12", "ART12")]
        [TestCase("ABCDEFGHIJKLMNOPQRST", "ABCDEFGHIJKLMNOPQRST")]
        public void ValidateFormat_Accepts_AndUpperCases(string raw, string expected)
        {
            var check = AssetTagInitialsRules.ValidateFormat(raw);
            Assert.IsTrue(check.IsValid, check.Error);
            Assert.AreEqual(expected, check.Normalized);
        }

        [TestCase("A", "2 to 20 characters")]
        [TestCase("ABCDEFGHIJKLMNOPQRSTU", "2 to 20 characters")]
        [TestCase("ART!", "letters A-Z, digits 0-9 and single hyphens")]
        [TestCase("ÄRT", "letters A-Z, digits 0-9 and single hyphens")]
        [TestCase("ART--B", "single hyphens")]
        [TestCase("-ART", "single hyphens")]
        [TestCase("ART-", "single hyphens")]
        [TestCase("ART-12", "can't end with a number group")]
        [TestCase("123", "can't end with a number group")]
        public void ValidateFormat_Refuses_WithClearMessage(string raw, string expectedFragment)
        {
            var check = AssetTagInitialsRules.ValidateFormat(raw);
            Assert.IsFalse(check.IsValid);
            StringAssert.Contains(expectedFragment, check.Error);
        }

        [Test]
        public void ValidateFormat_BlankMeansInherit()
        {
            Assert.IsTrue(AssetTagInitialsRules.ValidateFormat("  ").IsValid);
            Assert.IsNull(AssetTagInitialsRules.ValidateFormat(null).Normalized);
        }

        [Test]
        public void Duplicate_AmongActiveUnitsOfTheCompany_IsRefused_InactiveAndOtherCompanyAreNot()
        {
            var units = new List<Department>
            {
                Unit(1, "Art room", DepartmentKind.Room, "art", org: 1),
                Unit(2, "Old store", DepartmentKind.Room, "STORE", org: 1, active: false),
                Unit(3, "Other school art", DepartmentKind.Room, "LAB", org: 2),
                Unit(4, "Music room", DepartmentKind.Room, null, org: 1)
            };

            var dup = AssetTagInitialsRules.Evaluate(4, 1, "Art", units, null, null);
            Assert.IsFalse(dup.IsValid);
            Assert.AreEqual("Tag initials ART are already used by room Art room. Pick different initials.", dup.Error);

            Assert.IsTrue(AssetTagInitialsRules.Evaluate(4, 1, "STORE", units, null, null).IsValid, "inactive unit's old initials may be reused");
            Assert.IsTrue(AssetTagInitialsRules.Evaluate(4, 1, "LAB", units, null, null).IsValid, "other company never clashes");
            Assert.IsTrue(AssetTagInitialsRules.Evaluate(1, 1, "ART", units, null, null).IsValid, "a unit never clashes with itself");
        }

        [Test]
        public void SectionPrefixMatch_OnlyWarns()
        {
            var sections = new Dictionary<DepartmentSection, string> { { DepartmentSection.Prep, "PP" } };
            var check = AssetTagInitialsRules.Evaluate(4, 1, "pp", new List<Department>(), "NIS", sections);
            Assert.IsTrue(check.IsValid);
            StringAssert.Contains("Prep", check.Warning);
            StringAssert.Contains("share one number series", check.Warning);

            var tenant = AssetTagInitialsRules.Evaluate(4, 1, "NIS", new List<Department>(), "NIS", sections);
            Assert.IsTrue(tenant.IsValid);
            StringAssert.Contains("company-wide", tenant.Warning);
        }

        [Test]
        public void Save_WithoutEditRoomCode_IsRefused_AndNothingChanges()
        {
            var uow = Seed();
            var audit = new CapturingAuditWriter();
            var service = CreateService(uow, audit);

            var ex = Assert.Throws<BusinessException>(() => service.SaveTagInitials(11, "SCI-LAB", callerCanEditRoomCode: false));

            StringAssert.Contains("Departments.EditRoomCode", ex.Message);
            Assert.IsNull(uow.Repository<Department>().GetById(11).AssetTagPrefix);
            Assert.AreEqual(0, audit.Rows.Count);
        }

        [Test]
        public void Save_ChangesOnlyTheInitials_ExistingTagsNeverChange_AndIsAudited()
        {
            var uow = Seed();
            var audit = new CapturingAuditWriter();
            var service = CreateService(uow, audit);
            var tagsBefore = uow.Repository<Asset>().GetAll().Select(x => x.Id + "=" + x.AssetTag).ToList();

            var result = service.SaveTagInitials(11, "sci lab", callerCanEditRoomCode: true);

            Assert.AreEqual("SCI-LAB", result.Normalized);
            Assert.AreEqual("SCI-LAB", uow.Repository<Department>().GetById(11).AssetTagPrefix);
            CollectionAssert.AreEqual(tagsBefore, uow.Repository<Asset>().GetAll().Select(x => x.Id + "=" + x.AssetTag).ToList(), "existing tags untouched");

            Assert.AreEqual(1, audit.Rows.Count);
            var row = audit.Rows[0];
            Assert.AreEqual("Departments.TagInitialsChanged", row.Action);
            Assert.AreEqual("Department", row.EntityType);
            Assert.AreEqual("11", row.EntityId);
            StringAssert.StartsWith("initials=(inherit)", row.OldValues);
            StringAssert.StartsWith("initials=SCI-LAB", row.NewValues);
            StringAssert.Contains("effective=SCI-LAB", row.NewValues);

            // unchanged value: no write, no audit row
            service.SaveTagInitials(11, "SCI-LAB", callerCanEditRoomCode: true);
            Assert.AreEqual(1, audit.Rows.Count);

            // a room that already has initials cannot be cleared
            var clearRoom = Assert.Throws<BusinessException>(() => service.SaveTagInitials(11, "", callerCanEditRoomCode: true));
            StringAssert.Contains("can't be cleared", clearRoom.Message);
            Assert.AreEqual("SCI-LAB", uow.Repository<Department>().GetById(11).AssetTagPrefix);
            Assert.AreEqual(1, audit.Rows.Count);

            // a department (not a room) can still be cleared back to inherit
            uow.Seed(Unit(20, "Facilities", DepartmentKind.Administrative, "FAC", org: 1));
            service.SaveTagInitials(20, "", callerCanEditRoomCode: true);
            Assert.IsNull(uow.Repository<Department>().GetById(20).AssetTagPrefix);
            Assert.AreEqual(2, audit.Rows.Count);
            StringAssert.StartsWith("initials=(inherit)", audit.Rows[1].NewValues);
        }

        [Test]
        public void Save_DuplicateOrInvalid_IsRefused_WithoutWriting()
        {
            var uow = Seed();
            var audit = new CapturingAuditWriter();
            var service = CreateService(uow, audit);

            var dup = Assert.Throws<BusinessException>(() => service.SaveTagInitials(11, "ART", true));
            StringAssert.Contains("already used by room Art room", dup.Message);
            var bad = Assert.Throws<BusinessException>(() => service.SaveTagInitials(11, "SCI-9", true));
            StringAssert.Contains("number group", bad.Message);
            Assert.IsNull(uow.Repository<Department>().GetById(11).AssetTagPrefix);
            Assert.AreEqual(0, audit.Rows.Count);
        }

        [Test]
        public void Info_ShowsEffectivePrefix_AndNextTag()
        {
            var uow = Seed();
            var service = CreateService(uow, new CapturingAuditWriter());

            service.SaveTagInitials(11, "SCI-LAB", true);
            var info = service.GetTagInitialsInfo(11);

            Assert.AreEqual("SCI-LAB", info.Initials);
            Assert.AreEqual("SCI-LAB", info.EffectivePrefix);
            Assert.AreEqual("SCI-LAB-001", info.NextTagPreview);
        }

        [Test]
        public void Source_EditScreen_GatesOnEditRoomCode_AndSettingsEditorUsesSameRules()
        {
            var controller = ReadSource("src", "AssetManagement.Web", "Controllers", "DepartmentsController.cs");
            StringAssert.Contains("ResolveTagInitialsChange(model)", controller);
            StringAssert.Contains("if (!HasPermission(RoomCodeEditPermissions.Edit))", controller);
            StringAssert.Contains("SaveTagInitials(model.Id, initialsToSave.Value.Value, HasPermission(RoomCodeEditPermissions.Edit))", controller);
            StringAssert.Contains("ViewBag.CanEditTagInitials = HasPermission(RoomCodeEditPermissions.Edit)", controller);
            StringAssert.Contains("using AssetManagement.Application.Security;", controller);
            StringAssert.DoesNotContain("HasPermission(\"Settings.Manage\")", controller);
            StringAssert.DoesNotContain("HasPermission(\"Departments.Edit\")", controller);

            var view = ReadSource("src", "AssetManagement.Web", "Views", "Departments", "Edit.cshtml");
            StringAssert.Contains("Tag initials", view);
            StringAssert.Contains("AssetTagInitialsRules.NewTagsOnlyHint", view);
            StringAssert.Contains("readonly=\"readonly\"", view);
            StringAssert.Contains("Departments.EditRoomCode", view);
            StringAssert.DoesNotContain("Only administrators can change tag initials.", view);

            var settings = ReadSource("src", "AssetManagement.Web", "Controllers", "SettingsController.AssetTags.cs");
            StringAssert.Contains("ValidateChangedTagInitials(posted, departments);", settings);
            StringAssert.Contains("AssetTagInitialsRules.ValidateFormat(pair.Value)", settings);
            StringAssert.Contains("AssetTagInitialsRules.DuplicateMessage(", settings);

            Assert.AreEqual("Changing the code only affects new tags. Existing tags keep their current code.", AssetTagInitialsRules.NewTagsOnlyHint);

            var createView = ReadSource("src", "AssetManagement.Web", "Views", "Departments", "Create.cshtml");
            StringAssert.Contains("shared-tag-initials-row", createView);
            StringAssert.Contains("Required and unique in the company", createView);
            StringAssert.Contains("isRoom || isClassOne", createView);
            StringAssert.Contains("CheckTagInitialsForCreate(model.TagInitials)", controller);
        }

        [Test]
        public void RoomWithoutInitials_CanBeEditedWithoutAddingACode_ButCreateRequiresOne()
        {
            var uow = Seed();
            var service = CreateService(uow, new CapturingAuditWriter());

            var blankEdit = service.CheckTagInitials(11, "  ");
            Assert.IsTrue(blankEdit.IsValid, "existing room with no initials can be saved without adding a code");
            Assert.IsNull(blankEdit.Normalized);
            service.SaveTagInitials(11, "", true);
            Assert.IsNull(uow.Repository<Department>().GetById(11).AssetTagPrefix);

            var required = service.CheckTagInitialsForCreate(null);
            Assert.IsFalse(required.IsValid);
            Assert.AreEqual(AssetTagInitialsRules.RequiredOnCreateMessage, required.Error);
        }

        [Test]
        public void EvaluateRequiredOnCreate_UsesSameFormatRules()
        {
            var units = new List<Department> { Unit(12, "Art room", DepartmentKind.Room, "ENT-ART", org: 1) };
            Assert.AreEqual(AssetTagInitialsRules.RequiredOnCreateMessage,
                AssetTagInitialsRules.EvaluateRequiredOnCreate(1, "  ", units, null, null).Error);
            StringAssert.Contains("number group", AssetTagInitialsRules.EvaluateRequiredOnCreate(1, "ART-12", units, null, null).Error);
            StringAssert.Contains("already used by room Art room", AssetTagInitialsRules.EvaluateRequiredOnCreate(1, "ent-art", units, null, null).Error);

            var ok = AssetTagInitialsRules.EvaluateRequiredOnCreate(1, " mus room ", units, null, null);
            Assert.IsTrue(ok.IsValid, ok.Error);
            Assert.AreEqual("MUS-ROOM", ok.Normalized);
        }

        // ---- helpers ----

        private static DepartmentService CreateService(FakeUnitOfWork uow, IAuditWriter audit)
        {
            return new DepartmentService(uow, new NoOpDepartmentScopeService(), new FakeReferenceDataCache(), new FakeOrganizationScopeService(), audit);
        }

        private static FakeUnitOfWork Seed()
        {
            var uow = new FakeUnitOfWork();
            uow.Seed(Unit(10, "Academics", DepartmentKind.Administrative, null, org: 1));
            uow.Seed(Unit(11, "Science lab", DepartmentKind.Room, null, org: 1, parentId: 10));
            uow.Seed(Unit(12, "Art room", DepartmentKind.Room, "ART", org: 1, parentId: 10));
            uow.Seed(new Asset { Id = 100, OrganizationId = 1, AssetTag = "ACADEM-SCIENCEL-001", AssetName = "Microscope", DepartmentId = 11, IsActive = true, CurrentStatus = AssetStatus.InStore });
            uow.Seed(new Asset { Id = 101, OrganizationId = 1, AssetTag = "ENT-ART-023", AssetName = "Foldable chair", DepartmentId = 12, IsActive = true, CurrentStatus = AssetStatus.InStore });
            return uow;
        }

        private static Department Unit(int id, string name, DepartmentKind kind, string prefix, int org, bool active = true, int? parentId = null)
        {
            return new Department
            {
                Id = id,
                OrganizationId = org,
                Name = name,
                Code = name.Replace(" ", string.Empty).ToUpperInvariant(),
                DepartmentKind = kind,
                ParentDepartmentId = parentId,
                AssetTagPrefix = prefix,
                IsActive = active,
                CreatedAt = DateTime.UtcNow
            };
        }

        private static string ReadSource(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray())))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "repo root not found for " + string.Join("/", parts));
            return File.ReadAllText(Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray()));
        }

        private sealed class CapturingAuditWriter : IAuditWriter
        {
            public readonly List<Row> Rows = new List<Row>();

            public void Write(string action, string entityType, string entityId, string oldValues, string newValues)
            {
                Rows.Add(new Row { Action = action, EntityType = entityType, EntityId = entityId, OldValues = oldValues, NewValues = newValues });
            }

            public sealed class Row
            {
                public string Action { get; set; }
                public string EntityType { get; set; }
                public string EntityId { get; set; }
                public string OldValues { get; set; }
                public string NewValues { get; set; }
            }
        }
    }
}
