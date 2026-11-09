using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Web.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// Asset Register department popup (Allan, 2026-11-09 15:51 EAT): Department -> Sub-department -> Room.
    /// The tree mirrors NIS (org 21): three core departments (Academics, Administration, Support), the Examinations room
    /// directly under Academics, sub-departments with rooms, and a Year. 9999 is another tenant's unit (not visible).
    /// </summary>
    [TestFixture]
    public class AssetUnitFilterTests
    {
        private const int Academics = 1492;
        private const int Administration = 1493;
        private const int Support = 1495;
        private const int Examinations = 1517;
        private const int Science = 1600;
        private const int Lab1 = 1700;
        private const int Lab2 = 1701;
        private const int Finance = 1601;
        private const int Bursar = 1702;
        private const int Grade10 = 1533;
        private const int ClosedSub = 1602;
        private const int ClosedRoom = 1703;
        private const int ForeignUnit = 9999;

        private static List<DepartmentVm> Units()
        {
            return new List<DepartmentVm>
            {
                Unit(Academics, "Academics", DepartmentKind.Administrative, null),
                Unit(Administration, "Administration", DepartmentKind.Administrative, null),
                Unit(Support, "Support", DepartmentKind.Administrative, null),
                Unit(Examinations, "Examinations", DepartmentKind.Room, Academics),
                Unit(Science, "Science", DepartmentKind.SubDepartment, Academics),
                Unit(Lab1, "Lab 1", DepartmentKind.Room, Science),
                Unit(Lab2, "Lab 2", DepartmentKind.Room, Science),
                Unit(Finance, "Finance", DepartmentKind.SubDepartment, Administration),
                Unit(Bursar, "Bursar office", DepartmentKind.Room, Finance),
                Unit(Grade10, "Grade 10", DepartmentKind.Grade, null),
                Unit(ClosedSub, "Old store", DepartmentKind.SubDepartment, Support, false),
                Unit(ClosedRoom, "Old store room", DepartmentKind.Room, ClosedSub)
            };
        }

        private static DepartmentVm Unit(int id, string name, DepartmentKind kind, int? parentId, bool active = true)
        {
            return new DepartmentVm { Id = id, Name = name, Code = "U" + id, DepartmentKind = kind, ParentDepartmentId = parentId, IsActive = active };
        }

        private static AssetFilterVm Apply(AssetFilterVm filter)
        {
            return AssetUnitFilter.Apply(filter, Units());
        }

        private static string Where(AssetFilterVm filter)
        {
            return AssetQueryService.BuildWhereClause(filter);
        }

        private static List<object> UnitParameterValues(AssetFilterVm filter)
        {
            using (var command = new SqlCommand())
            {
                AssetQueryService.AddFilterParameters(command, filter);
                return command.Parameters.Cast<SqlParameter>()
                    .Where(x => x.ParameterName.StartsWith("@FilterUnitIds", StringComparison.Ordinal))
                    .Select(x => x.Value)
                    .ToList();
            }
        }

        // ---- room / department / sub-department levels ----

        [Test]
        public void RoomLevel_ExaminationsRoom_ReturnsOnlyThatRoomsAssets()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Examinations, IncludeSubUnits = true });

            CollectionAssert.AreEqual(new[] { Examinations }, filter.UnitDepartmentIds);
            Assert.IsFalse(filter.UnitFilterRejected);
            var where = Where(filter);
            StringAssert.Contains("a.[DepartmentId] IN (@FilterUnitIds0)", where);
            StringAssert.DoesNotContain("@FilterDepartmentId", where, "the exact top-department match must not also apply");
            StringAssert.Contains("a.[OrganizationId] = @OrganizationId", where, "tenant boundary stays");
            CollectionAssert.AreEqual(new object[] { Examinations }, UnitParameterValues(filter));
            StringAssert.DoesNotContain(Examinations.ToString(), where, "ids are parameters, never inlined");
        }

        [Test]
        public void RoomLevel_RoomIsOnlyTheRoomEvenWhenIncludeBelowIsFalse()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Science, FilterRoomId = Lab2, IncludeSubUnits = false });
            CollectionAssert.AreEqual(new[] { Lab2 }, filter.UnitDepartmentIds);
        }

        [Test]
        public void RoomLevel_RoomUnderASubDepartment_PickedWithoutTheSubDepartment_FillsIt()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Lab1, IncludeSubUnits = true });

            Assert.AreEqual(Science, filter.SubDepartmentId);
            CollectionAssert.AreEqual(new[] { Lab1 }, filter.UnitDepartmentIds);
            Assert.IsFalse(filter.UnitFilterRejected);
        }

        [Test]
        public void DepartmentLevel_IncludesItsSubDepartmentsAndRooms()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, IncludeSubUnits = true });

            CollectionAssert.AreEquivalent(new[] { Academics, Examinations, Science, Lab1, Lab2 }, filter.UnitDepartmentIds);
            CollectionAssert.DoesNotContain(filter.UnitDepartmentIds, Bursar);
            StringAssert.Contains("a.[DepartmentId] IN (@FilterUnitIds0, @FilterUnitIds1, @FilterUnitIds2, @FilterUnitIds3, @FilterUnitIds4)", Where(filter));
            CollectionAssert.AreEquivalent(filter.UnitDepartmentIds.Cast<object>().ToList(), UnitParameterValues(filter));
        }

        [Test]
        public void DepartmentLevel_ThisUnitOnly_WhenIncludeBelowIsOff()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, IncludeSubUnits = false });
            CollectionAssert.AreEqual(new[] { Academics }, filter.UnitDepartmentIds);
            Assert.AreEqual(false, filter.IncludeSubUnits);
        }

        [Test]
        public void SubDepartmentLevel_IncludesItsRooms_AndDefaultsToIncludeBelow()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Science });

            CollectionAssert.AreEquivalent(new[] { Science, Lab1, Lab2 }, filter.UnitDepartmentIds);
            Assert.AreEqual(true, filter.IncludeSubUnits);
        }

        [Test]
        public void SubDepartmentLevel_ThisUnitOnly()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Science, IncludeSubUnits = false });
            CollectionAssert.AreEqual(new[] { Science }, filter.UnitDepartmentIds);
        }

        // ---- reset / back-compat ----

        [Test]
        public void ResetToAll_NoParameters_NoDepartmentPredicate()
        {
            var filter = Apply(new AssetFilterVm());

            Assert.IsNull(filter.UnitDepartmentIds);
            Assert.IsNull(filter.DepartmentId);
            Assert.IsFalse(filter.UnitFilterRejected);
            var where = Where(filter);
            StringAssert.DoesNotContain("@FilterUnitIds", where);
            StringAssert.DoesNotContain("@FilterDepartmentId", where);
            Assert.AreEqual(AssetUnitFilter.AllLabel, AssetUnitFilter.BuildLabel(filter, Units()));
        }

        [Test]
        public void ResetToAll_LeftoverIncludeFlagAlone_MeansAll()
        {
            var filter = Apply(new AssetFilterVm { IncludeSubUnits = true });
            Assert.IsNull(filter.UnitDepartmentIds);
            Assert.IsNull(filter.IncludeSubUnits);
            Assert.IsFalse(filter.UnitFilterRejected);
        }

        [Test]
        public void LegacyDepartmentIdOnly_KeepsTheOldExactMatch()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Examinations });

            Assert.IsFalse(AssetUnitFilter.HasUnitSelection(filter));
            Assert.IsNull(filter.UnitDepartmentIds);
            Assert.AreEqual(Examinations, filter.DepartmentId);
            StringAssert.Contains("a.[DepartmentId] = @FilterDepartmentId", Where(filter));
            StringAssert.DoesNotContain("@FilterUnitIds", Where(filter));
        }

        // ---- mismatched / other-tenant ids ----

        [Test]
        public void Mismatch_SubDepartmentOfAnotherDepartment_IsDropped_DepartmentKept()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Finance, IncludeSubUnits = true });

            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.SubDepartmentId);
            CollectionAssert.DoesNotContain(filter.UnitDepartmentIds, Finance);
            CollectionAssert.DoesNotContain(filter.UnitDepartmentIds, Bursar);
            CollectionAssert.Contains(filter.UnitDepartmentIds, Academics);
        }

        [Test]
        public void Mismatch_RoomOfAnotherDepartment_IsDropped()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Bursar, IncludeSubUnits = true });

            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.FilterRoomId);
            CollectionAssert.DoesNotContain(filter.UnitDepartmentIds, Bursar);
        }

        [Test]
        public void Mismatch_RoomNotUnderTheChosenSubDepartment_IsDropped()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Science, FilterRoomId = Examinations });

            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.FilterRoomId);
            CollectionAssert.AreEquivalent(new[] { Science, Lab1, Lab2 }, filter.UnitDepartmentIds);
        }

        [Test]
        public void Mismatch_ARoomPassedAsSubDepartment_IsDropped()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Examinations });
            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.SubDepartmentId);
        }

        [Test]
        public void Mismatch_ANonRoomPassedAsRoom_IsDropped()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Science });
            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.FilterRoomId);
        }

        [Test]
        public void ForeignOrganisationDepartment_IsRejected_AndNeverBecomesAFilterValue()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = ForeignUnit, IncludeSubUnits = true });

            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.DepartmentId);
            Assert.IsNull(filter.UnitDepartmentIds);
            var where = Where(filter);
            StringAssert.DoesNotContain("@FilterUnitIds", where);
            StringAssert.DoesNotContain("@FilterDepartmentId", where);
            StringAssert.Contains("a.[OrganizationId] = @OrganizationId", where);
        }

        [Test]
        public void ForeignOrganisationRoomOrSubDepartment_AloneOrUnderAValidDepartment_IsRejected()
        {
            var room = Apply(new AssetFilterVm { FilterRoomId = ForeignUnit });
            Assert.IsTrue(room.UnitFilterRejected);
            Assert.IsNull(room.UnitDepartmentIds);

            var sub = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = ForeignUnit });
            Assert.IsTrue(sub.UnitFilterRejected);
            Assert.IsNull(sub.SubDepartmentId);
            CollectionAssert.DoesNotContain(sub.UnitDepartmentIds, ForeignUnit);
        }

        [Test]
        public void ForeignDepartment_WithOwnSubDepartment_DropsBoth()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = ForeignUnit, SubDepartmentId = Science });
            Assert.IsTrue(filter.UnitFilterRejected);
            Assert.IsNull(filter.SubDepartmentId);
            Assert.IsNull(filter.UnitDepartmentIds);
        }

        [Test]
        public void ScopedUser_OnlySeesTheirOwnUnits_SoOtherUnitsAreRejected()
        {
            // A Science-scoped user: the department service returns only Science and its rooms.
            var scoped = Units().Where(x => x.Id == Science || x.Id == Lab1 || x.Id == Lab2).ToList();

            var own = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Science, IncludeSubUnits = true }, scoped);
            CollectionAssert.AreEquivalent(new[] { Science, Lab1, Lab2 }, own.UnitDepartmentIds);

            var other = AssetUnitFilter.Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Examinations }, scoped);
            Assert.IsTrue(other.UnitFilterRejected);
            Assert.IsNull(other.UnitDepartmentIds);

            var options = AssetUnitFilter.BuildOptions(scoped, new AssetFilterVm());
            Assert.IsNull(options.Single(x => x.Id == Science).ParentId, "own unit becomes a top-level choice");
            Assert.IsFalse(options.Any(x => x.Id == Academics || x.Id == Examinations));
        }

        [Test]
        public void UnitDepartmentIds_HasNoPublicSetter_SoTheModelBinderCannotFillIt()
        {
            var property = typeof(AssetFilterVm).GetProperty("UnitDepartmentIds");
            Assert.IsNotNull(property);
            Assert.IsNull(property.GetSetMethod(), "only AssetUnitFilter.Apply sets it");
            Assert.IsNull(typeof(AssetFilterVm).GetProperty("UnitFilterRejected").GetSetMethod());
        }

        [Test]
        public void Apply_IsRepeatable_AndClearsAStaleResult()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Examinations });
            filter = Apply(filter);
            CollectionAssert.AreEqual(new[] { Examinations }, filter.UnitDepartmentIds);

            filter.FilterRoomId = null;
            filter.IncludeSubUnits = null;
            filter = Apply(filter);
            Assert.IsNull(filter.UnitDepartmentIds, "back to the legacy exact match");
        }

        // ---- deep links / labels / options ----

        [Test]
        public void DeepLink_RoomOnly_FillsTheChainAbove()
        {
            var filter = Apply(new AssetFilterVm { FilterRoomId = Lab1 });

            Assert.AreEqual(Academics, filter.DepartmentId);
            Assert.AreEqual(Science, filter.SubDepartmentId);
            CollectionAssert.AreEqual(new[] { Lab1 }, filter.UnitDepartmentIds);
            Assert.AreEqual("Academics \u203A Science \u203A Lab 1", AssetUnitFilter.BuildLabel(filter, Units()));
        }

        [Test]
        public void DeepLink_RoomDirectlyUnderADepartment()
        {
            var filter = Apply(new AssetFilterVm { FilterRoomId = Examinations });
            Assert.AreEqual(Academics, filter.DepartmentId);
            Assert.IsNull(filter.SubDepartmentId);
            Assert.AreEqual("Academics \u203A Examinations", AssetUnitFilter.BuildLabel(filter, Units()));
        }

        [Test]
        public void Label_ThisUnitOnly()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, IncludeSubUnits = false });
            Assert.AreEqual("Academics (this unit only)", AssetUnitFilter.BuildLabel(filter, Units()));
        }

        [Test]
        public void Options_CoreDepartmentsFirst_InactiveHiddenUnlessSelected()
        {
            var options = AssetUnitFilter.BuildOptions(Units(), new AssetFilterVm());

            CollectionAssert.AreEqual(new[] { "Academics", "Administration", "Support" }, options.Take(3).Select(x => x.Name).ToList());
            Assert.IsTrue(options.All(x => x.Id != ClosedSub && x.Id != ClosedRoom), "inactive sub-department and the room under it are hidden");
            Assert.AreEqual("Room", options.Single(x => x.Id == Examinations).Kind);
            Assert.AreEqual(Academics, options.Single(x => x.Id == Examinations).ParentId);
            Assert.IsTrue(options.Single(x => x.Id == Examinations).IsRoom);
            Assert.AreEqual(1, options.Single(x => x.Id == Grade10).SortGroup);

            var selected = AssetUnitFilter.BuildOptions(Units(), new AssetFilterVm { DepartmentId = Support, SubDepartmentId = ClosedSub });
            Assert.IsTrue(selected.Any(x => x.Id == ClosedSub), "the current selection stays visible");
        }

        [Test]
        public void SubtreeIds_IsCycleSafe()
        {
            var cyclic = new List<DepartmentVm>
            {
                Unit(1, "A", DepartmentKind.SubDepartment, 2),
                Unit(2, "B", DepartmentKind.SubDepartment, 1)
            };
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, AssetUnitFilter.SubtreeIds(1, cyclic));
        }

        // ---- URL round trip / other filters ----

        [Test]
        public void Url_RoundTrip_KeepsTheSelection_AndLeavesOtherParametersAlone()
        {
            var original = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Science, FilterRoomId = Lab2, IncludeSubUnits = true });
            var query = System.Web.HttpUtility.ParseQueryString("Search=desk&Status=1&Section=Prep&pageSize=25&page=3&view=room&sort=name");
            AssetUnitFilter.WriteQuery(query, original);

            Assert.AreEqual(Academics.ToString(), query[AssetUnitFilter.DepartmentParam]);
            Assert.AreEqual(Science.ToString(), query[AssetUnitFilter.SubDepartmentParam]);
            Assert.AreEqual(Lab2.ToString(), query[AssetUnitFilter.RoomParam]);
            Assert.AreEqual("true", query[AssetUnitFilter.IncludeSubUnitsParam]);
            Assert.AreEqual("desk", query["Search"]);
            Assert.AreEqual("25", query["pageSize"]);
            Assert.AreEqual("3", query["page"]);
            Assert.AreEqual("room", query["view"]);

            var reparsed = System.Web.HttpUtility.ParseQueryString(query.ToString());
            var bound = new AssetFilterVm
            {
                DepartmentId = int.Parse(reparsed["DepartmentId"]),
                SubDepartmentId = int.Parse(reparsed["SubDepartmentId"]),
                FilterRoomId = int.Parse(reparsed["FilterRoomId"]),
                IncludeSubUnits = bool.Parse(reparsed["IncludeSubUnits"])
            };
            CollectionAssert.AreEqual(original.UnitDepartmentIds, Apply(bound).UnitDepartmentIds);
        }

        [Test]
        public void Url_ResetRemovesThePopupParameters()
        {
            var query = System.Web.HttpUtility.ParseQueryString("DepartmentId=1492&SubDepartmentId=1600&FilterRoomId=1700&IncludeSubUnits=true&Search=x");
            AssetUnitFilter.WriteQuery(query, new AssetFilterVm());
            Assert.IsNull(query["DepartmentId"]);
            Assert.IsNull(query["SubDepartmentId"]);
            Assert.IsNull(query["FilterRoomId"]);
            Assert.IsNull(query["IncludeSubUnits"]);
            Assert.AreEqual("x", query["Search"]);
        }

        [Test]
        public void RouteValues_ForRedirects_CarryThePopupParameters()
        {
            var values = AssetUnitFilter.ToRouteValues(Apply(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Examinations }));
            Assert.AreEqual(Academics.ToString(), values["DepartmentId"]);
            Assert.AreEqual(Examinations.ToString(), values["FilterRoomId"]);
            Assert.AreEqual("true", values["IncludeSubUnits"]);
            Assert.IsFalse(values.ContainsKey("SubDepartmentId"));

            Assert.AreEqual(0, AssetUnitFilter.ToRouteValues(new AssetFilterVm()).Count);
        }

        [Test]
        public void EffectiveUnit_IsTheDeepestChoice()
        {
            Assert.AreEqual(Examinations, AssetUnitFilter.EffectiveUnitId(new AssetFilterVm { DepartmentId = Academics, FilterRoomId = Examinations }));
            Assert.AreEqual(Science, AssetUnitFilter.EffectiveUnitId(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Science }));
            Assert.AreEqual(Academics, AssetUnitFilter.EffectiveUnitId(new AssetFilterVm { DepartmentId = Academics }));
            Assert.IsNull(AssetUnitFilter.EffectiveUnitId(new AssetFilterVm()));
        }

        [Test]
        public void CombinedWithStatusSearchAndSection_AllPredicatesApply()
        {
            var filter = Apply(new AssetFilterVm
            {
                DepartmentId = Academics,
                FilterRoomId = Examinations,
                Status = AssetStatus.InStore,
                Search = "chair",
                Section = DepartmentSection.SeniorSchool,
                UnassignedOnly = true
            });

            var where = Where(filter);
            StringAssert.Contains("a.[DepartmentId] IN (@FilterUnitIds0)", where);
            StringAssert.Contains("a.[CurrentStatus] = @Status", where);
            StringAssert.Contains("a.[AssetTag] LIKE @SearchPrefix", where);
            StringAssert.Contains("sd.[Section] = @FilterSection", where);
            StringAssert.Contains("a.[CurrentCustodianId] IS NULL", where);
            using (var command = new SqlCommand())
            {
                AssetQueryService.AddFilterParameters(command, filter);
                Assert.AreEqual(Examinations, command.Parameters["@FilterUnitIds0"].Value);
                Assert.AreEqual((int)AssetStatus.InStore, Convert.ToInt32(command.Parameters["@Status"].Value));
                Assert.IsTrue(command.Parameters.Contains("@SearchPrefix"));
                Assert.IsTrue(command.Parameters.Contains("@FilterSection"));
            }
        }

        [Test]
        public void GroupByRoomQuery_UsesTheSameUnitPredicate()
        {
            var filter = Apply(new AssetFilterVm { DepartmentId = Academics, SubDepartmentId = Science });
            var where = AssetRoomGroupQueryService.BuildRoomWhereClause(filter);
            StringAssert.Contains("a.[DepartmentId] IN (@FilterUnitIds0, @FilterUnitIds1, @FilterUnitIds2)", where);
        }

        [Test]
        public void ListDefaults_APopupSelectionIsAnExplicitFilter()
        {
            var user = new UserVm { Id = "u1", DepartmentId = 9 };

            var plain = ListRoleDefaultsHelper.ApplyAssetListDefaults(new AssetFilterVm(), user, true, false);
            Assert.AreEqual(9, plain.DepartmentId, "existing default unchanged");

            var room = ListRoleDefaultsHelper.ApplyAssetListDefaults(new AssetFilterVm { FilterRoomId = Examinations }, user, true, false);
            Assert.IsNull(room.DepartmentId, "the user's own department is not forced on top of a room choice");
            Assert.IsNull(room.CustodianUserId);

            var sub = ListRoleDefaultsHelper.ApplyAssetListDefaults(new AssetFilterVm { SubDepartmentId = Science }, user, false, false);
            Assert.IsNull(sub.CustodianUserId);
        }

        // ---- views / scripts / project wiring ----

        private static string RepoFile(params string[] parts)
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null)
            {
                var path = Path.Combine(new[] { directory.FullName }.Concat(parts).ToArray());
                if (File.Exists(path))
                {
                    return File.ReadAllText(path).Replace("\r\n", "\n");
                }

                directory = directory.Parent;
            }

            Assert.Inconclusive(string.Join("/", parts) + " not found.");
            return null;
        }

        [Test]
        public void IndexView_TheDepartmentDropdownOpensThePopup_AndCarriesTheParametersInTheForm()
        {
            var view = RepoFile("src", "AssetManagement.Web", "Views", "Assets", "Index.cshtml");

            StringAssert.DoesNotContain("@Html.DropDownList(\"DepartmentId\", departments", view, "the mixed dropdown is gone");
            StringAssert.Contains("data-am-unit-filter-open", view);
            StringAssert.Contains("aria-controls=\"amUnitFilterModal\"", view);
            foreach (var name in new[] { "DepartmentId", "SubDepartmentId", "FilterRoomId", "IncludeSubUnits" })
            {
                StringAssert.Contains("<input type=\"hidden\" name=\"" + name + "\" id=\"amUnitFilter", view);
            }

            var formStart = view.IndexOf("id=\"amAssetListFilterForm\"", StringComparison.Ordinal);
            var formEnd = view.IndexOf("</form>", formStart, StringComparison.Ordinal);
            var hiddenAt = view.IndexOf("name=\"FilterRoomId\" id=\"amUnitFilterRoomId\"", StringComparison.Ordinal);
            Assert.IsTrue(hiddenAt > formStart && hiddenAt < formEnd, "hidden inputs sit inside the live-filter form");

            StringAssert.Contains("@Html.Partial(\"_AssetUnitFilterModal\", unitFilterOptions)", view);
            Assert.IsTrue(view.IndexOf("_AssetUnitFilterModal", StringComparison.Ordinal) > formEnd, "the popup is outside the filter form");
            StringAssert.Contains("~/Scripts/app/asset-unit-filter.js", view);
            Assert.AreEqual(4, CountOf(view, "@Html.Partial(\"_AssetUnitFilterHidden\", listFilter)"), "every move form returns to the same filter");
            StringAssert.Contains("filterRoomId: @(listFilter.FilterRoomId.HasValue", view);
            StringAssert.Contains("DepartmentId = unitFilterUnitId", view);
        }

        [Test]
        public void ModalPartial_HasTheThreeLevels_ClearAndApply_AndHtmlSafeJson()
        {
            var modal = RepoFile("src", "AssetManagement.Web", "Views", "Assets", "_AssetUnitFilterModal.cshtml");
            foreach (var id in new[] { "amUnitFilterLevel1", "amUnitFilterLevel2", "amUnitFilterLevel3", "amUnitFilterInclude", "amUnitFilterData" })
            {
                StringAssert.Contains("id=\"" + id + "\"", modal);
            }

            StringAssert.Contains("data-am-unit-filter-clear", modal);
            StringAssert.Contains("data-am-unit-filter-apply", modal);
            StringAssert.Contains("StringEscapeHandling.EscapeHtml", modal);
            StringAssert.DoesNotContain(" name=\"", modal, "popup controls must not post with the filter form");
        }

        [Test]
        public void Scripts_UseTheServerParameterNames()
        {
            var js = RepoFile("src", "AssetManagement.Web", "Scripts", "app", "asset-unit-filter.js");
            StringAssert.Contains("amUnitFilterDepartmentId", js);
            StringAssert.Contains("amUnitFilterSubDepartmentId", js);
            StringAssert.Contains("amUnitFilterRoomId", js);
            StringAssert.Contains("amUnitFilterIncludeSubUnits", js);
            StringAssert.Contains("params.set(\"page\", \"1\")", js);

            var grouped = RepoFile("src", "AssetManagement.Web", "Scripts", "app", "assets-grouped.js");
            StringAssert.Contains("\"SubDepartmentId=\"", grouped);
            StringAssert.Contains("\"FilterRoomId=\"", grouped);
            StringAssert.Contains("\"IncludeSubUnits=\"", grouped);

            var rooms = RepoFile("src", "AssetManagement.Web", "Views", "Assets", "_AssetRoomGroups.cshtml");
            StringAssert.Contains("AssetUnitFilter.WriteQuery(filterQuery, listFilter)", rooms);

            var pagination = RepoFile("src", "AssetManagement.Web", "Views", "Shared", "_Pagination.cshtml");
            StringAssert.Contains("Request.QueryString", pagination, "paging keeps every query parameter, popup ones included");
        }

        [Test]
        public void Controller_AppliesTheUnitFilterOnIndexAndTheLazyEndpoints_AndRedirectsKeepIt()
        {
            var controller = RepoFile("src", "AssetManagement.Web", "Controllers", "AssetsController.cs");
            StringAssert.Contains("filter = AssetUnitFilter.Apply(filter, visibleUnits);", controller);
            StringAssert.Contains("return ApplyUnitFilter(filter ?? new AssetFilterVm());", controller);
            Assert.AreEqual(3, CountOf(controller, "return RedirectToAction(\"Index\", WithUnitFilter(filter, new"));
            StringAssert.DoesNotContain("return RedirectToAction(\"Index\", new\n            {\n                Search = filter.Search,", controller);
        }

        [Test]
        public void WebProject_PublishesTheNewViewsAndScript()
        {
            var csproj = RepoFile("src", "AssetManagement.Web", "AssetManagement.Web.csproj");
            StringAssert.Contains("<Content Include=\"Scripts\\app\\asset-unit-filter.js\" />", csproj);
            StringAssert.Contains("<Content Include=\"Views\\Assets\\_AssetUnitFilterHidden.cshtml\" />", csproj);
            StringAssert.Contains("<Content Include=\"Views\\Assets\\_AssetUnitFilterModal.cshtml\" />", csproj);
        }

        private static int CountOf(string text, string value)
        {
            return text.Split(new[] { value }, StringSplitOptions.None).Length - 1;
        }
    }
}
