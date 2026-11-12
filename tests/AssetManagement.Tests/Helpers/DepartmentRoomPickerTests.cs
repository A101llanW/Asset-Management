using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;
using AssetManagement.Web.Controllers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Helpers
{
    /// <summary>
    /// Linked Department + Room type-ahead boxes on Bulk Label Print and the Asset Register (Allan, 2026-11-12 12:58 EAT).
    /// The Department box has no rooms and is indented like the Departments screen; the Room box lists only rooms of the
    /// chosen department; Room empty = the whole department; a room picked first fills its department.
    /// Fixture follows Test-WF (org 13): a deeper sub-department, a room straight under a department, a root-level room,
    /// Year 7 with its homerooms group under Academics, and an inactive branch. Other companies' units are never passed in
    /// (DepartmentService.GetAll is company- and scope-filtered), so 9999 stands for another company's room.
    /// </summary>
    [TestFixture]
    public class DepartmentRoomPickerTests
    {
        private const int Academics = 1456;
        private const int Science = 1484;
        private const int Physics = 1490;
        private const int PhysicsLab = 1491;
        private const int BiologyLab = 254;
        private const int Examinations = 1517;
        private const int Administration = 250;
        private const int Finance = 247;
        private const int Bursar = 248;
        private const int Wellness = 274;
        private const int Year7 = 305;
        private const int Year7Homerooms = 2689;
        private const int Room7A = 275;
        private const int Room7B = 276;
        private const int OldIt = 299;
        private const int OldLab = 300;
        private const int ForeignRoom = 9999;
        // 2026-11-12 14:05 EAT (Allan): classes are rooms. A Year with real Class units (other tenants / live may still have
        // them; Test-WF's classes were converted to rooms under "Grade N homerooms"), and a room inside a class.
        private const int Year8 = 2801;
        private const int Class8A = 2811;
        private const int Class8B = 2812;
        private const int Store8A = 2813;
        private const int OldYear = 2820;
        private const int OldClass = 2821;

        private static DepartmentVm D(int id, string name, string code, DepartmentKind kind, int? parentId = null, bool active = true)
        {
            return new DepartmentVm { Id = id, Name = name, Code = code, DepartmentKind = kind, ParentDepartmentId = parentId, IsActive = active };
        }

        private static List<DepartmentVm> TestWf()
        {
            return new List<DepartmentVm>
            {
                D(Academics, "Academics", "ACADEMICS", DepartmentKind.Administrative),
                D(Science, "Science", "SCIENCE", DepartmentKind.SubDepartment, Academics),
                D(BiologyLab, "Biology Lab", "BIOLAB", DepartmentKind.Room, Science),
                D(Physics, "Physics", "PHYSICS", DepartmentKind.SubDepartment, Science),
                D(PhysicsLab, "Physics Lab", "PHYLAB", DepartmentKind.Room, Physics),
                D(Examinations, "Examinations", "EXAMS", DepartmentKind.Room, Academics),
                D(Administration, "Administration", "ADMIN", DepartmentKind.Administrative),
                D(Finance, "Finance", "FIN", DepartmentKind.SubDepartment, Administration),
                D(Bursar, "Bursar office", "BURSAR", DepartmentKind.Room, Finance),
                D(Wellness, "wellness", "WELLNESS", DepartmentKind.Room),
                D(Year7, "Grade 7", "G07", DepartmentKind.Grade),
                D(Year7Homerooms, "Grade 7 homerooms", "ACADEMIC-GRADE7HR", DepartmentKind.SubDepartment, Academics),
                D(Room7A, "Grade 7A", "G07A", DepartmentKind.Room, Year7Homerooms),
                D(Room7B, "Grade 7B", "G07B", DepartmentKind.Room, Year7Homerooms),
                D(OldIt, "Old IT", "OLDIT", DepartmentKind.Administrative, null, false),
                D(OldLab, "Old lab", "OLDLAB", DepartmentKind.Room, OldIt),
                D(Year8, "Grade 8", "G08", DepartmentKind.Grade),
                D(Class8A, "8A", "G08A", DepartmentKind.Class, Year8),
                D(Class8B, "8B", "G08B", DepartmentKind.Class, Year8),
                D(Store8A, "8A store", "G08AST", DepartmentKind.Room, Class8A),
                D(OldYear, "Grade 17", "G17", DepartmentKind.Grade, null, false),
                D(OldClass, "17C", "G17C", DepartmentKind.Class, OldYear, false)
            };
        }

        private static DepartmentRoomOptionVm Dept(DepartmentRoomOptionsVm options, int id)
        {
            return options.Departments.Single(x => x.Id == id);
        }

        private static DepartmentRoomOptionVm Room(DepartmentRoomOptionsVm options, int id)
        {
            return options.Rooms.Single(x => x.Id == id);
        }

        // ---- options ----

        [Test]
        public void DepartmentBox_HasNoRooms_AndIsIndentedLikeTheDepartmentsScreen()
        {
            var options = DepartmentRoomPicker.Build(TestWf());

            CollectionAssert.IsEmpty(options.Departments.Where(x => x.Kind == "Room"), "rooms are not in the Department box");
            CollectionAssert.DoesNotContain(options.Departments.Select(x => x.Id).ToList(), BiologyLab);
            Assert.AreEqual(0, Dept(options, Academics).Depth);
            Assert.AreEqual(1, Dept(options, Science).Depth);
            Assert.AreEqual(Academics, Dept(options, Science).ParentId);
            Assert.AreEqual(2, Dept(options, Physics).Depth);
            Assert.AreEqual(Science, Dept(options, Physics).ParentId);
            Assert.AreEqual("Sub-department", Dept(options, Science).Kind);

            // Tree order: a sub-department comes right after its parent (before the next top-level department).
            var ids = options.Departments.Select(x => x.Id).ToList();
            Assert.Less(ids.IndexOf(Academics), ids.IndexOf(Science));
            Assert.Less(ids.IndexOf(Science), ids.IndexOf(Physics));
            Assert.Less(ids.IndexOf(Physics), ids.IndexOf(Administration));
            Assert.Less(ids.IndexOf(Administration), ids.IndexOf(Finance));
        }

        [Test]
        public void DepartmentBox_HidesTheHomeroomsGroup_AndInactiveUnits()
        {
            var options = DepartmentRoomPicker.Build(TestWf());
            var ids = options.Departments.Select(x => x.Id).ToList();
            CollectionAssert.DoesNotContain(ids, Year7Homerooms, "homerooms rooms are shown under the Year");
            CollectionAssert.DoesNotContain(ids, OldIt);
            CollectionAssert.DoesNotContain(options.Rooms.Select(x => x.Id).ToList(), OldLab, "rooms under an inactive department are hidden");
            CollectionAssert.Contains(ids, Year7);
        }

        [Test]
        public void RoomBox_ListsOnlyRooms_WithTheDepartmentARoomFirstPickFills()
        {
            var options = DepartmentRoomPicker.Build(TestWf());

            CollectionAssert.AreEquivalent(
                new[] { BiologyLab, PhysicsLab, Examinations, Bursar, Wellness, Room7A, Room7B, Class8A, Class8B, Store8A },
                options.Rooms.Select(x => x.Id).ToList());
            Assert.AreEqual(Science, Room(options, BiologyLab).DepartmentId, "nearest department above the room");
            Assert.AreEqual(Physics, Room(options, PhysicsLab).DepartmentId);
            Assert.AreEqual(Academics, Room(options, Examinations).DepartmentId, "a room straight under a department");
            Assert.AreEqual(Year7, Room(options, Room7A).DepartmentId, "a homerooms room fills its Year");
            Assert.IsNull(Room(options, Wellness).DepartmentId, "a top-level room has no department to fill");
        }

        [Test]
        public void RoomBox_AncestorIds_MatchWhatRoomEmptyCovers()
        {
            var options = DepartmentRoomPicker.Build(TestWf());

            CollectionAssert.AreEquivalent(new[] { Physics, Science, Academics }, Room(options, PhysicsLab).AncestorIds);
            CollectionAssert.AreEquivalent(new[] { Academics, Year7 }, Room(options, Room7A).AncestorIds,
                "stored parent chain (Academics) and the displayed Year; the hidden homerooms group is left out");
            CollectionAssert.IsEmpty(Room(options, Wellness).AncestorIds);

            // Every room the Room box lists for Academics is inside the Bulk Label Print "Room empty" subtree for Academics.
            var subtree = PrintCandidateQuery.ResolveDepartmentIds(Academics, true, TestWf());
            foreach (var room in options.Rooms.Where(r => r.AncestorIds.Contains(Academics)))
            {
                CollectionAssert.Contains(subtree, room.Id, room.Name);
            }
        }

        [Test]
        public void ClassesAreRooms_DepartmentBoxHasYearsNotClasses_RoomBoxHasTheClasses()
        {
            var options = DepartmentRoomPicker.Build(TestWf());
            var deptIds = options.Departments.Select(x => x.Id).ToList();

            CollectionAssert.Contains(deptIds, Year8);
            Assert.AreEqual("Year", Dept(options, Year8).Kind);
            Assert.AreEqual("Year 8", Dept(options, Year8).Name, "Grade is shown as Year");
            Assert.AreEqual(0, Dept(options, Year8).Depth);
            CollectionAssert.IsEmpty(options.Departments.Where(x => x.Kind == "Class"), "classes are not in the Department box");
            CollectionAssert.DoesNotContain(deptIds, Class8A);
            CollectionAssert.DoesNotContain(deptIds, OldYear, "inactive Year hidden");

            Assert.AreEqual("Class", Room(options, Class8A).Kind);
            Assert.AreEqual(Year8, Room(options, Class8A).DepartmentId, "a class picked first fills its Year");
            Assert.AreEqual(Year8, Room(options, Class8B).DepartmentId);
            Assert.AreEqual(Year8, Room(options, Store8A).DepartmentId, "a room inside a class fills the Year, not the class");
            CollectionAssert.AreEquivalent(new[] { Class8A, Year8 }, Room(options, Store8A).AncestorIds);
            CollectionAssert.DoesNotContain(options.Rooms.Select(x => x.Id).ToList(), OldClass, "class of an inactive Year hidden");

            // The Room list for Year 8 (rooms whose AncestorIds contain it) = what Room empty on Year 8 covers.
            var yearRooms = options.Rooms.Where(r => r.AncestorIds.Contains(Year8)).Select(r => r.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { Class8A, Class8B, Store8A }, yearRooms);
            var subtree = PrintCandidateQuery.ResolveDepartmentIds(Year8, true, TestWf());
            CollectionAssert.IsSubsetOf(yearRooms, subtree);
        }

        [Test]
        public void ClassesAreRooms_ClassFilter_ReturnsThatClass_OnBothPages()
        {
            var units = TestWf();
            Assert.IsTrue(DepartmentRoomPicker.IsRoomUnder(Class8B, Year8, units));
            Assert.IsTrue(DepartmentRoomPicker.IsVisibleRoom(Class8B, units));
            Assert.IsFalse(DepartmentRoomPicker.IsRoomUnder(Class8B, Academics, units));
            Assert.IsFalse(DepartmentRoomPicker.IsVisibleRoom(Year8, units), "a Year is not a room");

            bool noMatch;
            CollectionAssert.AreEqual(new[] { Class8B }, PrintCandidateQuery.ResolveRoomIds(Year8, Class8B, units, out noMatch));
            Assert.IsFalse(noMatch);
            CollectionAssert.AreEqual(new[] { Class8A, Store8A }, PrintCandidateQuery.ResolveRoomIds(Year8, Class8A, units, out noMatch),
                "a class covers itself and a room inside it");
            CollectionAssert.AreEqual(new[] { Class8B }, PrintCandidateQuery.ResolveRoomIds(null, Class8B, units, out noMatch), "class first");
            PrintCandidateQuery.ResolveRoomIds(Academics, Class8B, units, out noMatch);
            Assert.IsTrue(noMatch, "class not under the chosen department: nothing, never widened");

            var register = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Year8, FilterRoomId = Class8B, IncludeSubUnits = true }, units);
            Assert.IsFalse(register.UnitFilterRejected);
            Assert.AreEqual(Class8B, register.FilterRoomId);
            CollectionAssert.AreEqual(new[] { Class8B }, register.UnitDepartmentIds);

            var classFirst = AssetUnitFilter.Apply(new AssetFilterVm { FilterRoomId = Class8A, IncludeSubUnits = true }, units);
            Assert.IsFalse(classFirst.UnitFilterRejected);
            Assert.AreEqual(Year8, classFirst.DepartmentId, "deep link with only the class fills its Year");
            CollectionAssert.AreEquivalent(new[] { Class8A, Store8A }, classFirst.UnitDepartmentIds);

            var year = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Year8, IncludeSubUnits = true }, units);
            CollectionAssert.IsSubsetOf(new[] { Year8, Class8A, Class8B, Store8A }, year.UnitDepartmentIds, "Room empty = the whole Year");

            var foreignYear = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Class8B, IncludeSubUnits = true }, units);
            Assert.IsTrue(foreignYear.UnitFilterRejected);
            Assert.IsNull(foreignYear.FilterRoomId);
        }

        [Test]
        public void ClassesAreRooms_PrintCandidates_ClassPicked_FiltersToThatClass()
        {
            var assets = new Mock<IAssetService>();
            AssetFilterVm seen = null;
            assets.Setup(a => a.GetAssetListPage(It.IsAny<AssetFilterVm>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .Callback<AssetFilterVm, string, string, int, int>((f, s, d, p, n) => seen = f)
                .Returns(new AssetListPageVm { TotalCount = 3 });
            var controller = new AssetScanController(assets.Object, Departments().Object);

            controller.PrintCandidates(Year8, null, null, roomId: Class8B);
            Assert.AreEqual(Class8B, seen.DepartmentId);
            Assert.IsNull(seen.DepartmentIds, "only the class, not the whole Year");

            controller.PrintCandidates(null, null, null, roomId: Class8A);
            Assert.IsNull(seen.DepartmentId);
            CollectionAssert.AreEquivalent(new[] { Class8A, Store8A }, seen.DepartmentIds);

            controller.PrintCandidates(Year8, null, null);
            CollectionAssert.IsSubsetOf(new[] { Year8, Class8A, Class8B, Store8A }, seen.DepartmentIds, "Room empty = the whole Year");
        }

        [Test]
        public void Options_AreCompanyScoped_OnlyTheGivenUnitsAppear()
        {
            var scoped = TestWf().Where(x => x.Id != Administration && x.Id != Finance && x.Id != Bursar).ToList();
            var options = DepartmentRoomPicker.Build(scoped);

            CollectionAssert.DoesNotContain(options.Departments.Select(x => x.Id).ToList(), Administration);
            CollectionAssert.DoesNotContain(options.Rooms.Select(x => x.Id).ToList(), Bursar);
            CollectionAssert.DoesNotContain(options.Rooms.Select(x => x.Id).ToList(), ForeignRoom);

            var empty = DepartmentRoomPicker.Build(null);
            Assert.AreEqual(0, empty.Departments.Count);
            Assert.AreEqual(0, empty.Rooms.Count);
        }

        // ---- room under department ----

        [Test]
        public void IsRoomUnder_AnyDepth_AndHomeroomsUnderTheirYear()
        {
            var units = TestWf();
            Assert.IsTrue(DepartmentRoomPicker.IsRoomUnder(PhysicsLab, Academics, units));
            Assert.IsTrue(DepartmentRoomPicker.IsRoomUnder(PhysicsLab, Science, units));
            Assert.IsTrue(DepartmentRoomPicker.IsRoomUnder(Room7A, Year7, units));
            Assert.IsTrue(DepartmentRoomPicker.IsRoomUnder(Examinations, Academics, units));
            Assert.IsFalse(DepartmentRoomPicker.IsRoomUnder(PhysicsLab, Administration, units));
            Assert.IsFalse(DepartmentRoomPicker.IsRoomUnder(Science, Academics, units), "only rooms and classes count");
            Assert.IsFalse(DepartmentRoomPicker.IsRoomUnder(ForeignRoom, Academics, units), "another company's room");
            Assert.IsFalse(DepartmentRoomPicker.IsRoomUnder(BiologyLab, 8888, units), "unknown department");
        }

        // ---- Bulk Label Print server filter ----

        [Test]
        public void ResolveRoomIds_NoRoom_LeavesTheDepartmentFilter()
        {
            bool noMatch;
            Assert.IsNull(PrintCandidateQuery.ResolveRoomIds(Academics, null, TestWf(), out noMatch));
            Assert.IsFalse(noMatch);
            Assert.IsNull(PrintCandidateQuery.ResolveRoomIds(Academics, 0, TestWf(), out noMatch));
            Assert.IsFalse(noMatch);
        }

        [Test]
        public void ResolveRoomIds_RoomUnderTheDepartment_IsThatRoomOnly()
        {
            bool noMatch;
            CollectionAssert.AreEqual(new[] { PhysicsLab }, PrintCandidateQuery.ResolveRoomIds(Academics, PhysicsLab, TestWf(), out noMatch));
            Assert.IsFalse(noMatch);
            CollectionAssert.AreEqual(new[] { Room7A }, PrintCandidateQuery.ResolveRoomIds(Year7, Room7A, TestWf(), out noMatch));
            CollectionAssert.AreEqual(new[] { Wellness }, PrintCandidateQuery.ResolveRoomIds(null, Wellness, TestWf(), out noMatch), "room with no department");
            Assert.IsFalse(noMatch);
        }

        [Test]
        public void ResolveRoomIds_ForeignOrMismatchedRoom_MatchesNothing_NeverWidens()
        {
            bool noMatch;
            CollectionAssert.IsEmpty(PrintCandidateQuery.ResolveRoomIds(Administration, BiologyLab, TestWf(), out noMatch));
            Assert.IsTrue(noMatch, "room outside the chosen department");
            PrintCandidateQuery.ResolveRoomIds(null, ForeignRoom, TestWf(), out noMatch);
            Assert.IsTrue(noMatch, "another company's room");
            PrintCandidateQuery.ResolveRoomIds(null, Science, TestWf(), out noMatch);
            Assert.IsTrue(noMatch, "a sub-department is not a room");
            PrintCandidateQuery.ResolveRoomIds(null, BiologyLab, null, out noMatch);
            Assert.IsTrue(noMatch, "no scoped list = nothing");
        }

        private static Mock<IDepartmentService> Departments()
        {
            var departments = new Mock<IDepartmentService>();
            departments.Setup(d => d.GetAll()).Returns(TestWf());
            return departments;
        }

        private static object Prop(object data, string name)
        {
            return data.GetType().GetProperty(name).GetValue(data, null);
        }

        [Test]
        public void PrintCandidates_RoomPicked_FiltersToThatRoom()
        {
            var assets = new Mock<IAssetService>();
            AssetFilterVm seen = null;
            assets.Setup(a => a.GetAssetListPage(It.IsAny<AssetFilterVm>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .Callback<AssetFilterVm, string, string, int, int>((f, s, d, p, n) => seen = f)
                .Returns(new AssetListPageVm { TotalCount = 4 });

            new AssetScanController(assets.Object, Departments().Object).PrintCandidates(Science, null, null, roomId: BiologyLab);

            Assert.AreEqual(BiologyLab, seen.DepartmentId);
            Assert.IsNull(seen.DepartmentIds, "only the room, not the whole department");
            Assert.IsFalse(seen.OrganizationWide);
        }

        [Test]
        public void PrintCandidates_RoomEmpty_IsTheWholeDepartment()
        {
            var assets = new Mock<IAssetService>();
            AssetFilterVm seen = null;
            assets.Setup(a => a.GetAssetListPage(It.IsAny<AssetFilterVm>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .Callback<AssetFilterVm, string, string, int, int>((f, s, d, p, n) => seen = f)
                .Returns(new AssetListPageVm());

            new AssetScanController(assets.Object, Departments().Object).PrintCandidates(Academics, null, null);

            CollectionAssert.IsSubsetOf(new[] { Academics, Science, Physics, BiologyLab, PhysicsLab, Examinations, Room7A, Room7B }, seen.DepartmentIds);
            CollectionAssert.DoesNotContain(seen.DepartmentIds, Bursar);
        }

        [Test]
        public void PrintCandidates_ForeignOrMismatchedRoom_ReturnsNothing_WithoutQuerying()
        {
            var assets = new Mock<IAssetService>(MockBehavior.Strict);
            var controller = new AssetScanController(assets.Object, Departments().Object);

            var foreign = controller.PrintCandidates(null, null, null, roomId: ForeignRoom).Data;
            Assert.AreEqual(0, Prop(foreign, "TotalCount"));
            Assert.AreEqual(false, Prop(foreign, "HasMore"));
            Assert.AreEqual(0, ((Array)Prop(foreign, "Assets")).Length);

            var mismatched = controller.PrintCandidates(Administration, null, null, roomId: BiologyLab).Data;
            Assert.AreEqual(0, Prop(mismatched, "TotalCount"));
            assets.Verify(a => a.GetAssetListPage(It.IsAny<AssetFilterVm>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never());
        }

        // ---- Asset Register server filter (same query parameters as the Nov 9 popup) ----

        [Test]
        public void Register_RoomAnyDepthUnderTheDepartment_IsAccepted()
        {
            var filter = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = PhysicsLab, IncludeSubUnits = true }, TestWf());
            Assert.IsFalse(filter.UnitFilterRejected);
            CollectionAssert.AreEqual(new[] { PhysicsLab }, filter.UnitDepartmentIds);

            var sub = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Physics, FilterRoomId = PhysicsLab, IncludeSubUnits = true }, TestWf());
            Assert.IsFalse(sub.UnitFilterRejected, "the Department box can hold a sub-department");
            CollectionAssert.AreEqual(new[] { PhysicsLab }, sub.UnitDepartmentIds);
        }

        [Test]
        public void Register_YearWithHomeroomsRoom_IsAccepted_AndYearAloneCoversItsHomerooms()
        {
            var room = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Year7, FilterRoomId = Room7A, IncludeSubUnits = true }, TestWf());
            Assert.IsFalse(room.UnitFilterRejected);
            CollectionAssert.AreEqual(new[] { Room7A }, room.UnitDepartmentIds);

            var year = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Year7, IncludeSubUnits = true }, TestWf());
            CollectionAssert.IsSubsetOf(new[] { Year7, Year7Homerooms, Room7A, Room7B }, year.UnitDepartmentIds,
                "Room empty on a Year = the rooms its Room list shows");
        }

        [Test]
        public void Register_RoomOutsideTheDepartment_IsDropped()
        {
            var filter = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Administration, FilterRoomId = BiologyLab, IncludeSubUnits = true }, TestWf());
            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.FilterRoomId);
            CollectionAssert.DoesNotContain(filter.UnitDepartmentIds, BiologyLab);
        }

        // ---- views, scripts, project ----

        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, Path.Combine(parts));
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }

            Assert.Inconclusive("Repo file not found: " + Path.Combine(parts));
            return null;
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(RepoFile(parts)).Replace("\r\n", "\n");
        }

        [Test]
        public void SharedPartial_TextBoxesDoNotPost_AndJsonIsHtmlSafe()
        {
            var partial = Read("src", "AssetManagement.Web", "Views", "Shared", "_DepartmentRoomPicker.cshtml");
            StringAssert.DoesNotContain(" name=\"", partial, "only the page's hidden inputs post");
            StringAssert.Contains("StringEscapeHandling.EscapeHtml", partial);
            foreach (var marker in new[] { "data-am-deptroom-dept-text", "data-am-deptroom-room-text", "data-am-deptroom-clear=\"department\"", "data-am-deptroom-clear=\"room\"", "data-am-deptroom-data" })
            {
                StringAssert.Contains(marker, partial);
            }
        }

        [Test]
        public void BulkPrintPanel_UsesTheTwoBoxes_NotTheMixedDropdown()
        {
            var panel = Read("src", "AssetManagement.Web", "Views", "AssetLabels", "_BulkPrintPanel.cshtml");
            StringAssert.DoesNotContain("<select class=\"form-select form-select-sm\" id=\"amScanBatchDepartment\"", panel);
            StringAssert.DoesNotContain("DepartmentOptions", panel.Replace("DepartmentRoomOptions", string.Empty));
            StringAssert.Contains("@Html.Partial(\"_DepartmentRoomPicker\"", panel);
            StringAssert.Contains("<input type=\"hidden\" data-am-scan-batch-dept value=\"\" />", panel);
            StringAssert.Contains("<input type=\"hidden\" data-am-scan-batch-room value=\"\" />", panel);

            var page = Read("src", "AssetManagement.Web", "Views", "AssetLabels", "BulkPrint.cshtml");
            StringAssert.Contains("~/Scripts/app/dept-room-picker.js", page);
            Assert.Less(page.IndexOf("dept-room-picker.js", StringComparison.Ordinal), page.IndexOf("asset-scan-batch-print.js", StringComparison.Ordinal));

            var js = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-scan-batch-print.js");
            StringAssert.Contains("\"roomId=\"", js);
            StringAssert.Contains("AmDeptRoomPicker.bind", js);
            StringAssert.Contains("loadCandidates({ page: 1 })", js.Substring(js.IndexOf("function initDeptRoomPicker", StringComparison.Ordinal)), "a change reloads page 1 (auto-load)");
        }

        [Test]
        public void AssetRegister_UsesTheTwoBoxes_AndReloadsLive()
        {
            var view = Read("src", "AssetManagement.Web", "Views", "Assets", "Index.cshtml");
            StringAssert.Contains("@Html.Partial(\"_DepartmentRoomPicker\"", view);
            StringAssert.DoesNotContain("_AssetUnitFilterModal", view);
            StringAssert.DoesNotContain("data-am-unit-filter-open", view);
            StringAssert.Contains("~/Scripts/app/dept-room-picker.js", view);
            StringAssert.Contains("~/Scripts/app/asset-dept-room-filter.js", view);
            StringAssert.Contains("name=\"DepartmentId\" id=\"amUnitFilterDepartmentId\" data-live-filter-watch", view);

            var live = Read("src", "AssetManagement.Web", "Scripts", "app", "live-filter.js");
            StringAssert.Contains("data-live-filter-watch", live);

            var filter = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-dept-room-filter.js");
            foreach (var id in new[] { "amUnitFilterDepartmentId", "amUnitFilterSubDepartmentId", "amUnitFilterRoomId", "amUnitFilterIncludeSubUnits" })
            {
                StringAssert.Contains(id, filter);
            }

            StringAssert.Contains("dispatchEvent(new Event(\"change\", { bubbles: true }))", filter);
        }

        [Test]
        public void LiveFilterLayout_ConsumesScriptsAndModalsSections_SoLiveRequestsDoNotFail()
        {
            // The register (and other list pages) define @section scripts / modals; the chrome-free live layout must consume
            // them or every X-Live-Filter request fails with HTTP 500 and the page falls back to a full reload.
            var layout = Read("src", "AssetManagement.Web", "Views", "Shared", "_LiveFilterLayout.cshtml");
            StringAssert.Contains("IsSectionDefined(section)", layout);
            StringAssert.Contains("RenderSection(section, false).WriteTo(System.IO.TextWriter.Null);", layout);
            StringAssert.Contains("\"scripts\", \"modals\"", layout);
            StringAssert.Contains("@RenderBody()", layout);
            StringAssert.DoesNotContain("@RenderSection", layout, "section output is never written into the live response");

            var view = Read("src", "AssetManagement.Web", "Views", "Assets", "Index.cshtml");
            StringAssert.Contains("@section scripts", view, "the register defines a scripts section");
        }

        [Test]
        public void NewScripts_NeverContactAPrinter()
        {
            foreach (var file in new[] { "dept-room-picker.js", "asset-dept-room-filter.js" })
            {
                var text = Read("src", "AssetManagement.Web", "Scripts", "app", file);
                foreach (var forbidden in new[] { "9100", "9101", "BrowserPrint", "window.print", ".send(", "fetch(", "XMLHttpRequest", "^XA" })
                {
                    Assert.IsFalse(text.Contains(forbidden), file + " must not contain " + forbidden);
                }
            }
        }

        [Test]
        public void WebProject_PublishesTheNewFiles_AndDropsThePopup()
        {
            var csproj = Read("src", "AssetManagement.Web", "AssetManagement.Web.csproj");
            StringAssert.Contains("<Content Include=\"Scripts\\app\\dept-room-picker.js\" />", csproj);
            StringAssert.Contains("<Content Include=\"Scripts\\app\\asset-dept-room-filter.js\" />", csproj);
            StringAssert.Contains("<Content Include=\"Views\\Shared\\_DepartmentRoomPicker.cshtml\" />", csproj);
            StringAssert.Contains("<Compile Include=\"ViewModels\\DepartmentRoomPickerVm.cs\" />", csproj);
            StringAssert.DoesNotContain("asset-unit-filter.js", csproj);
            StringAssert.DoesNotContain("_AssetUnitFilterModal.cshtml", csproj);
        }

        [Test]
        public void JsTests_DeptRoomPicker()
        {
            var script = RepoFile("tests", "js", "dept-room-picker.test.js");
            var info = new ProcessStartInfo("node", "\"" + script + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            Process process;
            try
            {
                process = Process.Start(info);
            }
            catch (Win32Exception)
            {
                Assert.Ignore("node is not installed; run tests/js/dept-room-picker.test.js by hand.");
                return;
            }

            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            if (!process.WaitForExit(60000))
            {
                process.Kill();
                Assert.Fail("node tests timed out");
            }

            Console.WriteLine(output);
            Assert.AreEqual(0, process.ExitCode, output);
            StringAssert.Contains("failed=0", output);
        }
    }
}
