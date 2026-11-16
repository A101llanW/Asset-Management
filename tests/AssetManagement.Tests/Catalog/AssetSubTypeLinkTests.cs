using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Security;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Infrastructure.Services;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Catalog
{
    internal sealed class FakeLinkAvailability : IAssetSubTypeLinkAvailability
    {
        public FakeLinkAvailability(bool available)
        {
            Available = available;
        }

        public bool Available { get; set; }

        public bool IsAvailable() => Available;
    }

    /// <summary>Linked items (migration 114, Allan 2026-11-09): service rules, report combine, hints, search, SQL.</summary>
    [TestFixture]
    public class AssetSubTypeLinkServiceTests
    {
        private const int Org = 21;
        private const int OtherOrg = 13;
        private const int ChairsType = 800;
        private const int TablesType = 803;
        private FakeUnitOfWork _uow;

        [SetUp]
        public void SetUp()
        {
            _uow = new FakeUnitOfWork();
            _uow.Seed(new AssetCategory { Id = 10, OrganizationId = Org, Name = "Furniture", IsActive = true });
            _uow.Seed(new AssetType { Id = ChairsType, OrganizationId = Org, AssetCategoryId = 10, Name = "Chairs", IsActive = true });
            _uow.Seed(new AssetType { Id = TablesType, OrganizationId = Org, AssetCategoryId = 10, Name = "Tables", IsActive = true });
            SeedSubType(2267, ChairsType, "Student chair (Plastic)");
            SeedSubType(2271, ChairsType, "Assistant teacher chair");
            SeedSubType(2472, ChairsType, "Blue plastic chair");
            SeedSubType(2279, TablesType, "Teachers table");
            SeedSubType(2282, TablesType, "Student table");
            _uow.Seed(new AssetSubType { Id = 3000, OrganizationId = OtherOrg, AssetTypeId = ChairsType, Name = "Other company chair", Brand = "", Model = "", IsActive = true });
            _uow.Seed(new OrganizationSection { Id = 1, OrganizationId = Org, Code = "KG", Name = "KG", DisplayOrder = 1, IsActive = true });
            _uow.Seed(new OrganizationSection { Id = 2, OrganizationId = Org, Code = "PREP", Name = "Prep", DisplayOrder = 2, IsActive = true });
            _uow.Seed(new OrganizationSection { Id = 3, OrganizationId = Org, Code = "SENIOR", Name = "Senior School", DisplayOrder = 3, IsActive = true });
            _uow.Seed(new Department { Id = 1, OrganizationId = Org, Name = "PP1", SectionId = 1, IsActive = true });
            _uow.Seed(new Department { Id = 2, OrganizationId = Org, Name = "Year 4", SectionId = 2, IsActive = true });
            _uow.Seed(new Department { Id = 3, OrganizationId = Org, Name = "Form 1", SectionId = 3, IsActive = true });
        }

        private void SeedSubType(int id, int typeId, string name, bool active = true)
        {
            _uow.Seed(new AssetSubType { Id = id, OrganizationId = Org, AssetTypeId = typeId, Name = name, Brand = "B" + id, Model = "M" + id, IsActive = active });
        }

        private AssetSubTypeLinkService Service(bool available = true)
        {
            return new AssetSubTypeLinkService(_uow, new FakeOrganizationScopeService(Org), new FakeLinkAvailability(available), new NoOpAuditWriter(), new FakeCurrentUserContext("u1"));
        }

        private static AssetSubTypeLinkEditVm Chairs(params int[] ids)
        {
            return new AssetSubTypeLinkEditVm
            {
                AssetTypeId = ChairsType,
                MemberSubTypeIds = ids.ToList(),
                ReportNameSource = AssetSubTypeLinkRules.ReportNameFromMember,
                ReportNameSubTypeId = ids[0]
            };
        }

        private void SeedAsset(int id, int subTypeId, int? departmentId, AssetStatus status)
        {
            _uow.Seed(new Asset { Id = id, OrganizationId = Org, AssetSubTypeId = subTypeId, AssetTypeId = ChairsType, DepartmentId = departmentId, CurrentStatus = status, IsActive = true, AssetTag = "T" + id, AssetName = "a" + id });
        }

        [Test]
        public void Create_SameTypeSubTypes_StoresGroupAndMembersWithTheGroupType()
        {
            var id = Service().Create(Chairs(2267, 2271));

            var group = _uow.Repository<AssetSubTypeLinkGroup>().GetById(id);
            Assert.AreEqual(Org, group.OrganizationId);
            Assert.AreEqual(ChairsType, group.AssetTypeId);
            Assert.AreEqual("Student chair (Plastic)", group.ReportName);
            Assert.AreEqual("u1", group.CreatedById);
            var members = _uow.Repository<AssetSubTypeLinkMember>().GetAll().ToList();
            CollectionAssert.AreEquivalent(new[] { 2267, 2271 }, members.Select(x => x.AssetSubTypeId));
            Assert.IsTrue(members.All(x => x.GroupId == id && x.AssetTypeId == ChairsType && x.OrganizationId == Org));
        }

        [Test]
        public void Create_CrossTypeMember_IsRejected()
        {
            var model = Chairs(2267, 2279);
            var ex = Assert.Throws<BusinessException>(() => Service().Create(model));
            StringAssert.Contains("Teachers table", ex.Message);
            Assert.AreEqual(0, _uow.Repository<AssetSubTypeLinkGroup>().GetAll().Count());
        }

        [Test]
        public void Create_MembersOfAnotherType_ThanThePickedType_AreRejected()
        {
            var model = new AssetSubTypeLinkEditVm { AssetTypeId = TablesType, MemberSubTypeIds = new List<int> { 2267, 2271 }, ReportNameSource = "custom", CustomReportName = "x" };
            Assert.Throws<BusinessException>(() => Service().Create(model));
        }

        [Test]
        public void Create_SubTypeAlreadyInAnotherGroup_IsRejected()
        {
            var service = Service();
            service.Create(Chairs(2267, 2271));
            var ex = Assert.Throws<BusinessException>(() => service.Create(Chairs(2472, 2271)));
            StringAssert.Contains("one linked item only", ex.Message);
        }

        [Test]
        public void Create_DuplicateReportName_IsRejected_CaseInsensitive()
        {
            var service = Service();
            service.Create(new AssetSubTypeLinkEditVm { AssetTypeId = ChairsType, MemberSubTypeIds = new List<int> { 2267, 2271 }, ReportNameSource = "custom", CustomReportName = "Chair" });
            var ex = Assert.Throws<BusinessException>(() => service.Create(new AssetSubTypeLinkEditVm
            {
                AssetTypeId = TablesType, MemberSubTypeIds = new List<int> { 2279, 2282 }, ReportNameSource = "custom", CustomReportName = "  chair "
            }));
            StringAssert.Contains("unique", ex.Message);
        }

        [Test]
        public void Create_NeedsAtLeastTwoDistinctMembers()
        {
            Assert.Throws<BusinessException>(() => Service().Create(Chairs(2267, 2267)));
        }

        [Test]
        public void Create_SubTypeOfAnotherCompany_IsRejected()
        {
            Assert.Throws<BusinessException>(() => Service().Create(Chairs(2267, 3000)));
        }

        [Test]
        public void Create_InactiveSubType_IsRejected()
        {
            SeedSubType(2600, ChairsType, "Old chair", active: false);
            Assert.Throws<BusinessException>(() => Service().Create(Chairs(2267, 2600)));
        }

        [Test]
        public void ReportName_CustomName_IsTrimmedAndStored()
        {
            var id = Service().Create(new AssetSubTypeLinkEditVm
            {
                AssetTypeId = TablesType, MemberSubTypeIds = new List<int> { 2279, 2282 }, ReportNameSource = "custom", CustomReportName = "  Classroom table  "
            });
            Assert.AreEqual("Classroom table", _uow.Repository<AssetSubTypeLinkGroup>().GetById(id).ReportName);
        }

        [Test]
        public void ReportName_MemberChoice_MustBeOneOfTheMembers()
        {
            var model = Chairs(2267, 2271);
            model.ReportNameSubTypeId = 2472;
            Assert.Throws<BusinessException>(() => Service().Create(model));
            model.ReportNameSubTypeId = 2271;
            var id = Service().Create(model);
            Assert.AreEqual("Assistant teacher chair", _uow.Repository<AssetSubTypeLinkGroup>().GetById(id).ReportName);
        }

        [Test]
        public void ReportName_CustomWithoutText_IsRejected()
        {
            Assert.Throws<BusinessException>(() => Service().Create(new AssetSubTypeLinkEditVm
            {
                AssetTypeId = ChairsType, MemberSubTypeIds = new List<int> { 2267, 2271 }, ReportNameSource = "custom", CustomReportName = "   "
            }));
        }

        [Test]
        public void Update_ChangesMembersAndName_ButNeverTheType()
        {
            var service = Service();
            var id = service.Create(Chairs(2267, 2271));
            service.Update(new AssetSubTypeLinkEditVm { Id = id, AssetTypeId = ChairsType, MemberSubTypeIds = new List<int> { 2267, 2472 }, ReportNameSource = "custom", CustomReportName = "Student chair" });

            CollectionAssert.AreEquivalent(new[] { 2267, 2472 }, _uow.Repository<AssetSubTypeLinkMember>().GetAll().Select(x => x.AssetSubTypeId));
            Assert.AreEqual("Student chair", _uow.Repository<AssetSubTypeLinkGroup>().GetById(id).ReportName);
            Assert.Throws<BusinessException>(() => service.Update(new AssetSubTypeLinkEditVm { Id = id, AssetTypeId = TablesType, MemberSubTypeIds = new List<int> { 2279, 2282 }, ReportNameSource = "custom", CustomReportName = "T" }));
        }

        [Test]
        public void Update_KeepsItsOwnName_WithoutTriggeringTheDuplicateCheck()
        {
            var service = Service();
            var id = service.Create(Chairs(2267, 2271));
            Assert.DoesNotThrow(() => service.Update(Chairs(2267, 2271, 2472).WithId(id)));
            Assert.AreEqual(3, _uow.Repository<AssetSubTypeLinkMember>().GetAll().Count());
        }

        [Test]
        public void Delete_RemovesMembersThenGroup()
        {
            var service = Service();
            var id = service.Create(Chairs(2267, 2271));
            service.Delete(id);
            Assert.AreEqual(0, _uow.Repository<AssetSubTypeLinkMember>().GetAll().Count());
            Assert.IsNull(_uow.Repository<AssetSubTypeLinkGroup>().GetById(id));
        }

        [Test]
        public void Candidates_OnlyListTheChosenTypesActiveSubTypes_OfThisCompany()
        {
            var service = Service();
            service.Create(Chairs(2267, 2271));
            var candidates = service.GetCandidates(ChairsType, null);
            CollectionAssert.AreEquivalent(new[] { 2267, 2271, 2472 }, candidates.Select(x => x.Id));
            Assert.IsTrue(candidates.All(x => x.AssetTypeId == ChairsType));
            Assert.IsNotNull(candidates.Single(x => x.Id == 2271).LinkedGroupId, "already linked sub-types are flagged");
            Assert.IsNull(candidates.Single(x => x.Id == 2472).LinkedGroupId);
        }

        [Test]
        public void NotAvailable_ReadsAreEmpty_AndWritesExplainMigration114()
        {
            var service = Service(available: false);
            Assert.IsFalse(service.IsAvailable);
            CollectionAssert.IsEmpty(service.GetGroups());
            CollectionAssert.IsEmpty(service.GetMemberMap());
            CollectionAssert.IsEmpty(service.GetStockHints(2267));
            var ex = Assert.Throws<BusinessException>(() => service.Create(Chairs(2267, 2271)));
            Assert.AreEqual(AssetSubTypeLinkRules.NotAvailableMessage, ex.Message);
        }

        [Test]
        public void StockHint_ShownOnlyWhenTheLinesSubTypeHasNoFreeStock()
        {
            var service = Service();
            service.Create(Chairs(2267, 2271));
            SeedAsset(1, 2271, 1, AssetStatus.InStore);
            SeedAsset(2, 2271, 1, AssetStatus.Returned);
            SeedAsset(3, 2271, 2, AssetStatus.Received);
            SeedAsset(4, 2271, null, AssetStatus.InStore);
            SeedAsset(5, 2271, 3, AssetStatus.Assigned);
            SeedAsset(6, 2267, 3, AssetStatus.Assigned);

            var hints = service.GetStockHints(2267);
            CollectionAssert.AreEqual(new[]
            {
                "2 available as linked item Assistant teacher chair in KG",
                "1 available as linked item Assistant teacher chair in Prep",
                "1 available as linked item Assistant teacher chair in company custody / school-wide"
            }, hints);

            SeedAsset(7, 2267, 3, AssetStatus.InStore);
            CollectionAssert.IsEmpty(service.GetStockHints(2267), "own free stock: no hint");
            CollectionAssert.IsEmpty(service.GetStockHints(2472), "not linked: no hint");
        }

        [Test]
        public void DeactivatingALinkedSubType_RemovesItFromItsLinkedItem()
        {
            var links = Service();
            links.Create(Chairs(2267, 2271, 2472));
            var subTypes = new AssetSubTypeService(_uow, TestServiceFactory.CreateAssetStockService(_uow), new NoOpAuditWriter(), links);
            subTypes.Update(new AssetSubTypeEditVm { Id = 2472, AssetTypeId = ChairsType, Name = "Blue plastic chair", Brand = "B2472", ItemModel = "M2472", IsActive = false });
            CollectionAssert.AreEquivalent(new[] { 2267, 2271 }, _uow.Repository<AssetSubTypeLinkMember>().GetAll().Select(x => x.AssetSubTypeId));
        }

        [Test]
        public void MovingALinkedSubTypeToAnotherType_IsBlocked()
        {
            var links = Service();
            links.Create(Chairs(2267, 2271));
            var subTypes = new AssetSubTypeService(_uow, TestServiceFactory.CreateAssetStockService(_uow), new NoOpAuditWriter(), links);
            var ex = Assert.Throws<BusinessException>(() => subTypes.Update(new AssetSubTypeEditVm { Id = 2271, AssetTypeId = TablesType, Name = "Assistant teacher chair", Brand = "B2271", ItemModel = "M2271", IsActive = true }));
            StringAssert.Contains("share one asset type", ex.Message);
            Assert.AreEqual(ChairsType, _uow.Repository<AssetSubType>().GetById(2271).AssetTypeId);
        }

        [Test]
        public void LinkedItemsReport_CombinesByDefault_AndListsSeparatelyWhenAsked()
        {
            var links = Service();
            links.Create(new AssetSubTypeLinkEditVm { AssetTypeId = ChairsType, MemberSubTypeIds = new List<int> { 2267, 2271 }, ReportNameSource = "custom", CustomReportName = "Student chair" });
            var query = new FakeAssetQueryService
            {
                SubTypeSectionCounts = new List<SubTypeSectionCountVm>
                {
                    new SubTypeSectionCountVm { AssetSubTypeId = 2267, SectionId = 3, Count = 40, TotalCost = 4000m },
                    new SubTypeSectionCountVm { AssetSubTypeId = 2271, SectionId = 1, Count = 12, TotalCost = 600m },
                    new SubTypeSectionCountVm { AssetSubTypeId = 2271, SectionId = 2, Count = 8, TotalCost = 400m },
                    new SubTypeSectionCountVm { AssetSubTypeId = 2472, SectionId = null, Count = 3, TotalCost = 0m }
                }
            };
            var report = new ReportService(_uow, new PermissiveDepartmentScopeService(), new PermissiveMetricsService(), new FakeDashboardQueryService(),
                new FakeOrganizationScopeService(Org), query, null, null, links);

            var combined = report.GenerateReportDocument(new ReportExportRequestVm { ReportType = ReportService.LinkedItemsReportKey }, "tester");
            var combinedCsv = System.Text.Encoding.UTF8.GetString(combined.CsvBytes);
            Assert.AreEqual(2, combined.RowCount, combinedCsv);
            StringAssert.Contains("Student chair,Furniture,Chairs,Assistant teacher chair + Student chair (Plastic),12,8,40,0,60", combinedCsv.Replace("\"", string.Empty));

            var separate = report.GenerateReportDocument(new ReportExportRequestVm { ReportType = ReportService.LinkedItemsReportKey, CombineLinked = false }, "tester");
            var separateCsv = System.Text.Encoding.UTF8.GetString(separate.CsvBytes).Replace("\"", string.Empty);
            Assert.AreEqual(3, separate.RowCount, separateCsv);
            StringAssert.Contains("Student chair (Plastic),Furniture,Chairs,Student chair,0,0,40,0,40", separateCsv);
            StringAssert.Contains("Assistant teacher chair,Furniture,Chairs,Student chair,12,8,0,0,20", separateCsv);
        }

        [Test]
        public void LinkedItemsReport_IsDefinedWithTheCombineOption_AndNoDateRange()
        {
            var hub = TestServiceFactory.CreateReportService(_uow);
            Assert.IsFalse(new ReportExportRequestVm { ReportType = ReportService.LinkedItemsReportKey }.ReportType == null);
            var definitions = typeof(ReportService).GetMethod("BuildReportDefinitions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .Invoke(null, null) as IList<ReportDefinitionVm>;
            var linked = definitions.Single(x => x.Key == ReportService.LinkedItemsReportKey);
            Assert.IsTrue(linked.SupportsLinkedItems);
            Assert.IsFalse(linked.SupportsDateRange);
            Assert.IsTrue(definitions.Where(x => x.Key != ReportService.LinkedItemsReportKey).All(x => !x.SupportsLinkedItems));
            Assert.IsNotNull(hub);
        }
    }

    internal static class LinkEditVmExtensions
    {
        public static AssetSubTypeLinkEditVm WithId(this AssetSubTypeLinkEditVm model, int id)
        {
            model.Id = id;
            return model;
        }
    }

    [TestFixture]
    public class LinkedItemRulesTests
    {
        private static Dictionary<int, LinkedItemSubTypeInfo> SubTypes()
        {
            return new Dictionary<int, LinkedItemSubTypeInfo>
            {
                { 1, new LinkedItemSubTypeInfo { Name = "Student chair (Plastic)", TypeName = "Chairs", CategoryName = "Furniture" } },
                { 2, new LinkedItemSubTypeInfo { Name = "Assistant teacher chair", TypeName = "Chairs", CategoryName = "Furniture" } },
                { 3, new LinkedItemSubTypeInfo { Name = "Desk", TypeName = "Tables", CategoryName = "Furniture" } }
            };
        }

        private static List<SubTypeSectionCountVm> Counts()
        {
            return new List<SubTypeSectionCountVm>
            {
                new SubTypeSectionCountVm { AssetSubTypeId = 1, SectionId = 3, Count = 5 },
                new SubTypeSectionCountVm { AssetSubTypeId = 2, SectionId = 1, Count = 2 },
                new SubTypeSectionCountVm { AssetSubTypeId = 3, SectionId = 2, Count = 1 },
                new SubTypeSectionCountVm { AssetSubTypeId = null, SectionId = null, Count = 4 }
            };
        }

        private static SectionCatalog Sections()
        {
            return new SectionCatalog(new[]
            {
                new OrganizationSection { Id = 1, OrganizationId = 1, Code = "KG", Name = "KG", DisplayOrder = 1, IsActive = true },
                new OrganizationSection { Id = 2, OrganizationId = 1, Code = "PREP", Name = "Prep", DisplayOrder = 2, IsActive = true },
                new OrganizationSection { Id = 3, OrganizationId = 1, Code = "SENIOR", Name = "Senior School", DisplayOrder = 3, IsActive = true }
            });
        }

        private static Dictionary<int, AssetSubTypeLinkInfo> Links()
        {
            var info = new AssetSubTypeLinkInfo { GroupId = 9, ReportName = "Student chair", AssetTypeId = 800 };
            return new Dictionary<int, AssetSubTypeLinkInfo> { { 1, info }, { 2, info } };
        }

        [Test]
        public void Builder_Combined_PutsLinkedSubTypesInOneRow()
        {
            var rows = LinkedItemReportBuilder.Build(Counts(), SubTypes(), Links(), true);
            Assert.AreEqual(3, rows.Count);
            var chair = rows.Single(x => x.ItemName == "Student chair");
            Assert.IsTrue(chair.IsLinked);
            Assert.AreEqual(2, chair.CountFor(1));
            Assert.AreEqual(5, chair.CountFor(3));
            Assert.AreEqual(7, chair.Total);
            Assert.AreEqual("Assistant teacher chair + Student chair (Plastic)", chair.LinkedWith);
            Assert.AreEqual(LinkedItemReportBuilder.NoSubTypeLabel, rows.Last().ItemName, "no sub-type sorts last");
            Assert.AreEqual(4, rows.Last().NoSection);
        }

        [Test]
        public void Builder_NotCombined_KeepsOneRowPerSubType_NamingItsLinkedItem()
        {
            var rows = LinkedItemReportBuilder.Build(Counts(), SubTypes(), Links(), false);
            Assert.AreEqual(4, rows.Count);
            Assert.AreEqual("Student chair", rows.Single(x => x.ItemName == "Student chair (Plastic)").LinkedWith);
            Assert.AreEqual("Student chair", rows.Single(x => x.ItemName == "Assistant teacher chair").LinkedWith);
            Assert.IsNull(rows.Single(x => x.ItemName == "Desk").LinkedWith);
        }

        [Test]
        public void ShouldCombine_DefaultsToTrue()
        {
            Assert.IsTrue(AssetSubTypeLinkRules.ShouldCombine(null));
            Assert.IsTrue(AssetSubTypeLinkRules.ShouldCombine(true));
            Assert.IsFalse(AssetSubTypeLinkRules.ShouldCombine(false));
        }

        [Test]
        public void CrossTypeMembers_AreReported()
        {
            var cross = AssetSubTypeLinkRules.FindCrossTypeMembers(800, new[] { new KeyValuePair<int, int>(1, 800), new KeyValuePair<int, int>(2, 803) });
            CollectionAssert.AreEqual(new[] { 2 }, cross);
        }

        [Test]
        public void StockHint_UsesAllansWording_AndSectionOrder()
        {
            var hints = AssetSubTypeLinkRules.BuildStockHints(0, "Teachers table", new[]
            {
                new KeyValuePair<int?, int>(3, 1),
                new KeyValuePair<int?, int>(null, 2),
                new KeyValuePair<int?, int>(1, 3)
            }, Sections());
            Assert.AreEqual("3 available as linked item Teachers table in KG", hints[0]);
            Assert.AreEqual(3, hints.Count);
            StringAssert.EndsWith("in company custody / school-wide", hints[2]);
            CollectionAssert.IsEmpty(AssetSubTypeLinkRules.BuildStockHints(1, "x", new[] { new KeyValuePair<int?, int>(1, 3) }, Sections()));
        }

        [Test]
        public void GroupKey_LinkedPrefix_ParsesToTheSubTypeDimension()
        {
            AssetListGroupKeyParts parts;
            Assert.IsTrue(AssetListGroupKey.TryParse("linked|5", out parts));
            Assert.AreEqual(AssetListGroupBy.SubType, parts.GroupBy);
            Assert.AreEqual(5, parts.LinkGroupId);
            Assert.IsNull(parts.AssetSubTypeId);
            Assert.IsFalse(AssetListGroupKey.TryParse("linked|0", out parts));
            Assert.IsTrue(AssetListGroupKey.TryParse("subtype|7", out parts));
            Assert.IsNull(parts.LinkGroupId);
        }

        [Test]
        public void Permission_IsAssignableOnTheRolesScreen_UnderAssets()
        {
            CollectionAssert.Contains(ModulePermissionCatalog.PermissionCodesForModule(ModulePermissionCatalog.Assets).ToList(), "Catalog.LinkItems");
            Assert.AreEqual("Catalog.LinkItems", AssetSubTypeLinkRules.ManagePermission);
        }
    }

    [TestFixture]
    public class LinkedItemSqlTests
    {
        [Test]
        public void Search_WithLinks_AlsoMatchesLinkedSubTypesAndReportName_SameCompany()
        {
            var sql = SearchQueryService.LinkedSearchSql;
            StringAssert.Contains("[AssetSubTypeLinkMember] slm", sql);
            StringAssert.Contains("slg.[ReportName] LIKE @Prefix", sql);
            StringAssert.Contains("ost.[Name] LIKE @Prefix", sql);
            StringAssert.Contains("slm.[OrganizationId] = a.[OrganizationId]", sql);
            StringAssert.Contains("OR lk.[LinkedName] IS NOT NULL", sql);
            StringAssert.Contains("a.[OrganizationId] = @OrganizationId", sql);
            Assert.AreEqual("Linked item: Student chair", AssetSubTypeLinkRules.SearchMatchLabel(" Student chair "));
        }

        [Test]
        public void Search_WithoutTheTables_NeverTouchesThem()
        {
            StringAssert.DoesNotContain("AssetSubTypeLink", SearchQueryService.SearchSql);
            StringAssert.DoesNotContain("LinkedItemName", SearchQueryService.SearchSql);
        }

        [Test]
        public void GroupedList_LinkedRow_MembersComeFromTheGroup_SameCompany()
        {
            StringAssert.Contains("-@GroupAssetSubTypeId", AssetQueryService.LinkedGroupMemberClause);
            StringAssert.Contains("lm2.[OrganizationId] = a.[OrganizationId]", AssetQueryService.LinkedGroupMemberClause);
            StringAssert.Contains("lg2.[IsActive] = 1", AssetQueryService.LinkedGroupMemberClause);
            StringAssert.Contains("-lg.[Id]", AssetQueryService.LinkedSubTypeGroupBySql);
            StringAssert.Contains("lm.[OrganizationId] = a.[OrganizationId]", AssetSubTypeLinkAvailability.LinkJoinSql);
            StringAssert.Contains("lg.[IsActive] = 1", AssetSubTypeLinkAvailability.LinkJoinSql);
        }

        [Test]
        public void SectionCounts_GroupBySubTypeAndDepartmentSection()
        {
            StringAssert.Contains("LEFT JOIN [Department] d ON d.[Id] = a.[DepartmentId]", AssetQueryService.SubTypeSectionCountsSelectSql);
            StringAssert.Contains("d.[SectionId] AS DeptSectionId", AssetQueryService.SubTypeSectionCountsSelectSql);
        }

        [TestCase("AssetSubTypeLinkMember", "AssetSubTypeLinkGroup")]
        [TestCase("AssetSubTypeLinkMember", "AssetSubType")]
        [TestCase("AssetSubTypeLinkGroup", "AssetSubType")]
        [TestCase("AssetSubTypeLinkGroup", "AssetType")]
        public void Purge_DeletesLinkRowsBeforeTheirParents(string child, string parent)
        {
            var tables = OrganizationPurgeSql.GetDeletedTableNames().ToList();
            Assert.GreaterOrEqual(tables.IndexOf(child), 0);
            Assert.Less(tables.IndexOf(child), tables.IndexOf(parent));
        }
    }

    [TestFixture]
    public class Migration114Tests
    {
        private const string ScriptName = "114_AssetSubTypeLink.sql";

        private static string ScriptsDir()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null)
            {
                var candidate = Path.Combine(directory.FullName, "database", "scripts");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }

            Assert.Inconclusive("database/scripts not found.");
            return null;
        }

        private static string Executable(string sql)
        {
            return string.Join("\n", sql.Split('\n').Where(x => !x.TrimStart().StartsWith("--", StringComparison.Ordinal)));
        }

        [Test]
        public void MigrationNumber_IsUnique()
        {
            Assert.AreEqual(1, Directory.GetFiles(Path.Combine(ScriptsDir(), "004_Migrations"), "114_*.sql").Length);
        }

        [Test]
        public void Migration_IsAdditiveGuardedIdempotent_AndEnforcesSameTypeInTheDatabase()
        {
            var sql = File.ReadAllText(Path.Combine(ScriptsDir(), "004_Migrations", ScriptName));
            StringAssert.Contains("IF OBJECT_ID(N'dbo.AssetSubTypeLinkGroup', N'U') IS NULL", sql);
            StringAssert.Contains("IF OBJECT_ID(N'dbo.AssetSubTypeLinkMember', N'U') IS NULL", sql);
            StringAssert.Contains("FOREIGN KEY ([GroupId], [AssetTypeId], [OrganizationId])", sql);
            StringAssert.Contains("FOREIGN KEY ([AssetSubTypeId], [AssetTypeId])", sql);
            StringAssert.Contains("REFERENCES [dbo].[AssetSubType]([Id], [AssetTypeId])", sql);
            StringAssert.Contains("[UX_AssetSubTypeLinkMember_SubType] ON [dbo].[AssetSubTypeLinkMember] ([AssetSubTypeId])", sql);
            StringAssert.Contains("([OrganizationId], [ReportName]) WHERE [IsActive] = 1", sql);
            StringAssert.Contains("N'Catalog.LinkItems'", sql);
            StringAssert.Contains("r.[Name] = N'Company Admin'", sql);
            StringAssert.Contains("IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'" + ScriptName + "')", sql);
            StringAssert.Contains("SET XACT_ABORT ON;", sql);
            StringAssert.Contains("BEGIN TRANSACTION;", sql);
            StringAssert.Contains("COMMIT TRANSACTION;", sql);

            var executable = Executable(sql);
            StringAssert.DoesNotContain("DROP ", executable);
            StringAssert.DoesNotContain("DELETE ", executable);
            StringAssert.DoesNotContain("UPDATE ", executable);
            StringAssert.DoesNotContain("TRUNCATE", executable);
            StringAssert.DoesNotContain("\nGO", executable);
        }

        [Test]
        public void Rollback_AndLiveKit_ArePreparedAndGuarded()
        {
            var ops = Path.Combine(ScriptsDir(), "ops");
            var rollback = File.ReadAllText(Path.Combine(ops, "114_Rollback_AssetSubTypeLink_PREPARE_DO_NOT_RUN.sql"));
            StringAssert.Contains("N'$(ConfirmRollback)' <> N'YES'", rollback);
            StringAssert.Contains("DROP TABLE [dbo].[AssetSubTypeLinkMember]", rollback);

            var kit = Path.Combine(ops, "LiveDB_Update_20261109_114");
            foreach (var name in new[]
            {
                "00_BACKUP_COPY_ONLY_LIVE_RUN_BY_ALLAN.sql", "01_PRECHECKS_READ_ONLY_LIVE_RUN_BY_ALLAN.sql",
                "02_MIGRATION_114_AssetSubTypeLink_LIVE_RUN_BY_ALLAN.sql", "09_VERIFY_READ_ONLY_LIVE_RUN_BY_ALLAN.sql",
                "99_ROLLBACK_114_AssetSubTypeLink_DO_NOT_RUN.sql", "README_RUN_ORDER.txt"
            })
            {
                Assert.IsTrue(File.Exists(Path.Combine(kit, name)), name);
            }

            var live02 = File.ReadAllText(Path.Combine(kit, "02_MIGRATION_114_AssetSubTypeLink_LIVE_RUN_BY_ALLAN.sql"));
            StringAssert.Contains("is_copy_only", live02);
            StringAssert.Contains("SET NOEXEC ON", live02);
            var precheck = Executable(File.ReadAllText(Path.Combine(kit, "01_PRECHECKS_READ_ONLY_LIVE_RUN_BY_ALLAN.sql")));
            StringAssert.DoesNotContain("INSERT", precheck);
            StringAssert.DoesNotContain("CREATE ", precheck);
        }
    }
}
