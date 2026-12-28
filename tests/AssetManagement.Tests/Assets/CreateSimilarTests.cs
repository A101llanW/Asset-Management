using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-11-13 (Allan, approved 12:56 EAT; design tag-to-register section 5.11): "Create similar" - copies of one asset,
    /// 1-100 at a time, each row with its own room, purchase date, cost and optional serial, saved all-or-nothing.
    /// </summary>
    [TestFixture]
    public class CreateSimilarTests
    {
        private const int SourceId = 100;
        private const int ChairType = 1;
        private const int TableType = 2;
        private const int FoldableChair = 41;
        private const int OfficeTable = 42;
        private const int OldTable = 43;
        private const int Admin = 10;
        private const int ArtRoom = 11;
        private const int ClosedRoom = 12;
        private const int OtherOrgRoom = 13;
        private const int HiddenRoom = 14;
        private const int BiologyLab = 15;

        // ---- form: what is copied ----

        [Test]
        public void Form_CopiesClassificationNameDescriptionDepreciationSalvageAndWarrantyLength()
        {
            var service = Create(Seed()).Service;

            var form = service.GetCreateSimilarForm(SourceId);

            Assert.AreEqual(1, form.CategoryId);
            Assert.AreEqual(ChairType, form.AssetTypeId);
            Assert.AreEqual(FoldableChair, form.AssetSubTypeId);
            Assert.AreEqual("Foldable chair", form.AssetName);
            Assert.AreEqual("Blue, padded", form.Description);
            Assert.AreEqual(DepreciationMethod.ReducingBalance, form.DepreciationMethod);
            Assert.IsTrue(form.UseCustomDepreciationLife);
            Assert.AreEqual(60, form.DepreciationLifeMonths);
            Assert.IsTrue(form.UseCustomDepreciationRate);
            Assert.AreEqual(20m, form.DepreciationRatePercent);
            Assert.AreEqual(500m, form.SalvageValue);
            Assert.AreEqual(12, form.WarrantyLength, "1 Jan - 31 Dec is 12 months");
            Assert.AreEqual(WarrantyTermRules.Months, form.WarrantyUnit);
            Assert.AreEqual(FoldableChair, form.DepreciationSubTypeId);
            Assert.IsNull(form.SupplierId, "Q13: supplier starts blank");
            Assert.AreEqual(AssetCondition.New, form.Condition);
            Assert.AreEqual(1, form.Quantity);
            Assert.AreEqual(1, form.Rows.Count);
            Assert.AreEqual(ArtRoom, form.Rows[0].DepartmentId, "first row defaults to the source's room");
            Assert.IsNull(form.Rows[0].AcquisitionCost, "2026-12-10: cost starts blank (Not set), not 0");
            Assert.IsNull(form.DefaultAcquisitionCost, "2026-12-10: batch cost starts blank (Not set), not 0");
            Assert.IsFalse(form.SourceIsRetired);
            Assert.IsFalse(string.IsNullOrWhiteSpace(form.BatchId));
            Assert.AreEqual("FURN-001", form.SourceAssetTag);
        }

        [Test]
        public void Form_NotCopied_SerialTagCustodianAndDates()
        {
            var form = Create(Seed()).Service.GetCreateSimilarForm(SourceId);
            Assert.IsNull(form.Rows[0].SerialNumber);
            Assert.AreEqual(KenyaTimeHelper.FromUtc(DateTime.UtcNow).Date, form.DefaultPurchaseDate);
            Assert.AreEqual(KenyaTimeHelper.FromUtc(DateTime.UtcNow).Date, form.Rows[0].PurchaseDate);
        }

        [TestCase(true, AssetStatus.Retired)]
        [TestCase(true, AssetStatus.Disposed)]
        [TestCase(false, AssetStatus.InStore)]
        public void Form_RetiredOrDeletedSource_IsAllowed_AndFlagged(bool isActive, AssetStatus status)
        {
            var uow = Seed();
            var source = uow.Repository<Asset>().GetById(SourceId);
            source.IsActive = isActive;
            source.CurrentStatus = status;

            var form = Create(uow).Service.GetCreateSimilarForm(SourceId);

            Assert.IsTrue(form.SourceIsRetired);
            Assert.AreEqual("Foldable chair", form.AssetName);
        }

        [Test]
        public void Form_InactiveSubType_IsCleared_SoTheUserPicksAnActiveOne()
        {
            var uow = Seed();
            uow.Repository<AssetSubType>().GetById(FoldableChair).IsActive = false;

            var form = Create(uow).Service.GetCreateSimilarForm(SourceId);

            Assert.IsNull(form.AssetSubTypeId);
            Assert.IsNull(form.DepreciationSubTypeId);
        }

        [Test]
        public void Form_UnknownOtherCompanyOrHiddenSource_IsNotFound()
        {
            var uow = Seed();
            uow.Seed(SourceAsset(101, "OTHER-001", organizationId: 2));
            uow.Seed(SourceAsset(102, "HIDE-001", departmentId: HiddenRoom));
            var service = Create(uow, scope: new DenyDepartmentScope(HiddenRoom)).Service;

            foreach (var id in new[] { 999, 101, 102 })
            {
                var ex = Assert.Throws<BusinessException>(() => service.GetCreateSimilarForm(id));
                Assert.AreEqual(AssetService.SourceNotFoundMessage, ex.Message);
            }
        }

        [Test]
        public void Form_WithoutAssetsView_IsNotFound()
        {
            var service = Create(Seed(), authorization: new DenyAllAuthorizationService()).Service;
            Assert.Throws<BusinessException>(() => service.GetCreateSimilarForm(SourceId));
        }

        // ---- create: three copies, different rooms, dates and costs ----

        [Test]
        public void Create_ThreeCopies_EachWithOwnRoomDateCostSerialAndWarranty()
        {
            var h = Create(Seed());
            var model = Model(h.Service,
                Row(ArtRoom, new DateTime(2026, 1, 1), 1500m, "SN-1"),
                Row(BiologyLab, new DateTime(2026, 3, 15), 1750.5m, null),
                Row(Admin, new DateTime(2024, 2, 29), 0m, "SN-3"));
            model.Condition = AssetCondition.Good;

            var result = h.Service.CreateSimilar(model);

            Assert.AreEqual(3, result.Created.Count);
            var created = NewAssets(h.Uow);
            Assert.AreEqual(3, created.Count);
            CollectionAssert.AreEqual(new[] { ArtRoom, BiologyLab, Admin }, created.Select(x => x.DepartmentId.Value).ToArray());
            CollectionAssert.AreEqual(new[] { 1500m, 1750.5m, 0m }, created.Select(x => x.AcquisitionCost).ToArray());
            CollectionAssert.AreEqual(new[] { "SN-1", null, "SN-3" }, created.Select(x => x.SerialNumber).ToArray());
            CollectionAssert.AreEqual(new[] { new DateTime(2026, 1, 1), new DateTime(2026, 3, 15), new DateTime(2024, 2, 29) }, created.Select(x => x.PurchaseDate).ToArray());
            // Q15/Q19: each row's warranty starts on its own purchase date; end = start + 12 months - 1 day
            CollectionAssert.AreEqual(new DateTime?[] { new DateTime(2026, 1, 1), new DateTime(2026, 3, 15), new DateTime(2024, 2, 29) }, created.Select(x => x.WarrantyStartDate).ToArray());
            CollectionAssert.AreEqual(new DateTime?[] { new DateTime(2026, 12, 31), new DateTime(2027, 3, 14), new DateTime(2025, 2, 28) }, created.Select(x => x.WarrantyEndDate).ToArray());
            foreach (var asset in created)
            {
                Assert.AreEqual("Foldable chair", asset.AssetName);
                Assert.AreEqual("Blue, padded", asset.Description, "Q17");
                Assert.AreEqual(1, asset.CategoryId);
                Assert.AreEqual(ChairType, asset.AssetTypeId);
                Assert.AreEqual(FoldableChair, asset.AssetSubTypeId);
                Assert.AreEqual("Acme", asset.Brand, "Q21: brand from the sub-type");
                Assert.AreEqual("FC-1", asset.Model, "Q21: model from the sub-type");
                Assert.AreEqual(DepreciationMethod.ReducingBalance, asset.DepreciationMethod);
                Assert.AreEqual(60, asset.DepreciationLifeMonths);
                Assert.AreEqual(20m, asset.DepreciationRatePercent);
                Assert.AreEqual(500m, asset.SalvageValue, "Q14");
                Assert.AreEqual(asset.PurchaseDate, asset.DepreciationStartDate);
                Assert.IsNull(asset.SupplierId, "Q13");
                Assert.AreEqual(AssetCondition.Good, asset.Condition);
                Assert.IsTrue(asset.IsActive);
                Assert.IsFalse(string.IsNullOrWhiteSpace(asset.AssetTag));
                Assert.AreNotEqual("FURN-001", asset.AssetTag, "the source tag is never reused");
            }

            Assert.AreEqual(3, created.Select(x => x.AssetTag).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "tags are unique");
            CollectionAssert.AreEqual(created.Select(x => x.AssetTag).ToArray(), result.Created.Select(x => x.AssetTag).ToArray());
        }

        [Test]
        public void Create_WritesOneAuditRowPerAsset_NamingTheSource()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 10m, "SN-A"), Row(Admin, new DateTime(2026, 1, 2), 20m, null));

            h.Service.CreateSimilar(model);

            var similar = h.Audit.Rows.Where(x => x.Action == AssetService.CreatedSimilarAuditAction).ToList();
            Assert.AreEqual(2, similar.Count);
            var created = NewAssets(h.Uow);
            CollectionAssert.AreEqual(created.Select(x => x.Id.ToString()).ToArray(), similar.Select(x => x.EntityId).ToArray());
            Assert.IsTrue(similar.All(x => x.EntityType == "Asset"));
            Assert.IsTrue(similar.All(x => x.OldValues == "source=100 FURN-001"));
            StringAssert.Contains("batch=" + model.BatchId, similar[0].NewValues);
            StringAssert.Contains("row=1/2", similar[0].NewValues);
            StringAssert.Contains("tag=" + created[0].AssetTag, similar[0].NewValues);
            StringAssert.Contains("department=" + ArtRoom, similar[0].NewValues);
            StringAssert.Contains("purchaseDate=2026-01-01", similar[0].NewValues);
            StringAssert.Contains("cost=10.00", similar[0].NewValues);
            StringAssert.Contains("serial=SN-A", similar[0].NewValues);
            StringAssert.Contains("warranty=12 months", similar[0].NewValues);
            StringAssert.Contains("typeChanged=no", similar[0].NewValues);
            StringAssert.Contains("serial=-", similar[1].NewValues);
            Assert.AreEqual(2, h.Audit.Rows.Count(x => x.Action == "Assets.Create"), "the normal create audit is still written");
        }

        [Test]
        public void Create_RetiredSource_CopiesAreNewActiveAssets_AuditSaysRetired()
        {
            var uow = Seed();
            var source = uow.Repository<Asset>().GetById(SourceId);
            source.CurrentStatus = AssetStatus.Retired;
            var h = Create(uow);

            h.Service.CreateSimilar(Model(h.Service, Row(ArtRoom, new DateTime(2026, 5, 1), 0m, null)));

            var copy = NewAssets(h.Uow).Single();
            Assert.IsTrue(copy.IsActive);
            Assert.AreNotEqual(AssetStatus.Retired, copy.CurrentStatus);
            Assert.AreEqual(AssetStatus.Retired, source.CurrentStatus, "source untouched");
            Assert.AreEqual("source=100 FURN-001 (retired)", h.Audit.Rows.Single(x => x.Action == AssetService.CreatedSimilarAuditAction).OldValues);
        }

        [Test]
        public void Create_TagNumbersAreAllocatedOnSave_FromTheSequenceStore()
        {
            var store = new Mock<IAssetTagSequenceStore>();
            var next = 7;
            store.Setup(x => x.AllocateNext(It.IsAny<int>(), It.IsAny<string>())).Returns(() => next++);
            var h = Create(Seed(), tagStore: store.Object);
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null), Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null), Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));

            h.Service.CreateSimilar(model);

            var tags = NewAssets(h.Uow).Select(x => x.AssetTag).ToList();
            store.Verify(x => x.AllocateNext(1, It.IsAny<string>()), Times.Exactly(3));
            StringAssert.EndsWith("-007", tags[0]);
            StringAssert.EndsWith("-008", tags[1]);
            StringAssert.EndsWith("-009", tags[2]);
        }

        [TestCase(1)]
        [TestCase(100)]
        public void Create_QuantityLimits_1And100_AreAccepted(int quantity)
        {
            var h = Create(Seed());
            var rows = Enumerable.Range(1, quantity).Select(i => Row(i % 2 == 0 ? ArtRoom : BiologyLab, new DateTime(2026, 1, 1).AddDays(i), i, "S" + i)).ToArray();

            var result = h.Service.CreateSimilar(Model(h.Service, rows));

            Assert.AreEqual(quantity, result.Created.Count);
            Assert.AreEqual(quantity, NewAssets(h.Uow).Count);
            Assert.AreEqual(quantity, NewAssets(h.Uow).Select(x => x.AssetTag).Distinct().Count());
        }

        // ---- validation ----

        [TestCase(0)]
        [TestCase(101)]
        [TestCase(-3)]
        public void Validate_QuantityOutside1To100_IsRefused(int quantity)
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.Quantity = quantity;
            if (quantity > 0)
            {
                model.Rows = Enumerable.Range(1, quantity).Select(i => Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null)).ToList();
            }

            var errors = h.Service.ValidateCreateSimilar(model);

            Assert.IsTrue(errors.Any(x => x.Message == CreateSimilarRules.QuantityMessage));
            Assert.Throws<BusinessException>(() => h.Service.CreateSimilar(model));
            Assert.AreEqual(0, NewAssets(h.Uow).Count);
        }

        [Test]
        public void Validate_RowCountMustMatchQuantity()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.Quantity = 2;

            var errors = h.Service.ValidateCreateSimilar(model);

            StringAssert.Contains("The table has 1 rows but the quantity is 2.", errors.Single().Message);
        }

        [Test]
        public void Validate_RowProblems_NameTheRow()
        {
            var h = Create(Seed(), scope: new DenyDepartmentScope(HiddenRoom));
            var model = Model(h.Service,
                Row(null, new DateTime(2026, 1, 1), 0m, null),
                Row(ClosedRoom, new DateTime(2026, 1, 1), 0m, null),
                Row(OtherOrgRoom, new DateTime(2026, 1, 1), 0m, null),
                Row(HiddenRoom, new DateTime(2026, 1, 1), 0m, null),
                Row(ArtRoom, null, 0m, null),
                Row(ArtRoom, new DateTime(2026, 1, 1), -1m, null));
            model.DefaultPurchaseDate = null;

            var messages = h.Service.ValidateCreateSimilar(model).Select(x => x.Message).ToList();

            CollectionAssert.Contains(messages, "Row 1: pick a department/room.");
            CollectionAssert.Contains(messages, "Row 2: that department/room is not available. Pick another.");
            CollectionAssert.Contains(messages, "Row 3: that department/room is not available. Pick another.");
            CollectionAssert.Contains(messages, "Row 4: you can't add assets to Administration \u203A Hidden store.");
            CollectionAssert.Contains(messages, "Row 5: enter a purchase date.");
            CollectionAssert.Contains(messages, "Row 6: cost can't be negative.");
            Assert.AreEqual(6, messages.Count);
        }

        [Test]
        public void Validate_RowDateAndCost_FallBackToTheBatchDefaults()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, null, null, null));
            model.DefaultPurchaseDate = new DateTime(2026, 2, 1);
            model.DefaultAcquisitionCost = 99m;

            h.Service.CreateSimilar(model);

            var asset = NewAssets(h.Uow).Single();
            Assert.AreEqual(new DateTime(2026, 2, 1), asset.PurchaseDate);
            Assert.AreEqual(99m, asset.AcquisitionCost);
        }

        [Test]
        public void Create_BlankRowAndBatchCost_SavesNull_NotZero()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), null, null), Row(Admin, new DateTime(2026, 1, 1), null, null));
            model.DefaultAcquisitionCost = null;

            Assert.AreEqual(0, h.Service.ValidateCreateSimilar(model).Count, "a blank cost is allowed");
            var result = h.Service.CreateSimilar(model);

            var created = NewAssets(h.Uow);
            Assert.AreEqual(2, created.Count);
            Assert.IsTrue(created.All(x => !x.AcquisitionCost.HasValue), "blank cost is saved as NULL (Not set), like Edit");
            Assert.IsTrue(result.Created.All(x => !x.AcquisitionCost.HasValue));
            StringAssert.Contains("cost=-", h.Audit.Rows.First(x => x.Action == AssetService.CreatedSimilarAuditAction).NewValues);
        }

        [Test]
        public void Create_ExplicitZeroCost_StaysZero_LikeEdit()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null), Row(Admin, new DateTime(2026, 1, 1), null, null));
            model.DefaultAcquisitionCost = 0m;

            h.Service.CreateSimilar(model);

            var created = NewAssets(h.Uow);
            CollectionAssert.AreEqual(new decimal?[] { 0m, 0m }, created.Select(x => x.AcquisitionCost).ToArray(), "a typed 0.00 is a real price (row or batch)");
            StringAssert.Contains("cost=0.00", h.Audit.Rows.First(x => x.Action == AssetService.CreatedSimilarAuditAction).NewValues);
        }

        [Test]
        public void Validate_DuplicateSerialsInTheTable_AreRefused()
        {
            var h = Create(Seed());
            var model = Model(h.Service,
                Row(ArtRoom, new DateTime(2026, 1, 1), 0m, "SN-4471"),
                Row(ArtRoom, new DateTime(2026, 1, 1), 0m, "X"),
                Row(ArtRoom, new DateTime(2026, 1, 1), 0m, " sn-4471 "));

            var errors = h.Service.ValidateCreateSimilar(model);

            Assert.AreEqual("Rows 1 and 3 have the same serial SN-4471.", errors.Single().Message);
            Assert.AreEqual(1, errors.Single().Row);
            Assert.Throws<BusinessException>(() => h.Service.CreateSimilar(model));
            Assert.AreEqual(0, NewAssets(h.Uow).Count);
        }

        [Test]
        public void Validate_SerialAlreadyOnAnotherAsset_IsRefused()
        {
            var operations = new Mock<IOperationsQueryRepository>();
            operations.Setup(x => x.ExistsActiveSerialNumber(1, "SN-OLD", null)).Returns(true);
            var h = Create(Seed(), operations: operations.Object);
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, "SN-NEW"), Row(ArtRoom, new DateTime(2026, 1, 1), 0m, "SN-OLD"));

            var errors = h.Service.ValidateCreateSimilar(model);

            Assert.AreEqual("Row 2: serial SN-OLD is already on another asset.", errors.Single().Message);
        }

        [Test]
        public void Validate_TypeAndSubTypeRules()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));

            model.AssetTypeId = TableType;
            model.AssetSubTypeId = FoldableChair;
            Assert.AreEqual("Pick a sub-type of Table.", h.Service.ValidateCreateSimilar(model).Single().Message);

            model.AssetSubTypeId = OldTable;
            Assert.AreEqual("Pick a sub-type of Table; Old table is no longer active.", h.Service.ValidateCreateSimilar(model).Single().Message);

            model.AssetSubTypeId = null;
            Assert.AreEqual("Pick a sub-type of Table.", h.Service.ValidateCreateSimilar(model).Single().Message);

            h.Uow.Repository<AssetType>().GetById(TableType).IsActive = false;
            model.AssetSubTypeId = OfficeTable;
            CollectionAssert.Contains(h.Service.ValidateCreateSimilar(model).Select(x => x.Message).ToList(), "Pick an active type.");
        }

        [Test]
        public void Validate_NameIsRequired()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.AssetName = "  ";

            var errors = h.Service.ValidateCreateSimilar(model);

            Assert.AreEqual("AssetName", errors.Single().Field);
        }

        [Test]
        public void Validate_WarrantyLengthLimits()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.WarrantyLength = 121;
            Assert.AreEqual("Warranty length must be 0 to 120 months.", h.Service.ValidateCreateSimilar(model).Single().Message);

            model.WarrantyPerRow = true;
            model.Rows[0].WarrantyLength = 4000;
            model.Rows[0].WarrantyUnit = "days";
            Assert.AreEqual("Row 1: Warranty length must be 0 to 3650 days.", h.Service.ValidateCreateSimilar(model).Single().Message);
        }

        [Test]
        public void Validate_SourceGone_IsNotFound()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.SourceAssetId = 555;

            Assert.AreEqual(AssetService.SourceNotFoundMessage, h.Service.ValidateCreateSimilar(model).Single().Message);
        }

        // ---- warranty ----

        [Test]
        public void Warranty_Cleared_NoWarrantyDates()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.WarrantyLength = null;

            h.Service.CreateSimilar(model);

            var asset = NewAssets(h.Uow).Single();
            Assert.IsNull(asset.WarrantyStartDate);
            Assert.IsNull(asset.WarrantyEndDate);
        }

        [Test]
        public void Warranty_PerRowOverride_Days()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null), Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.WarrantyPerRow = true;
            model.Rows[0].WarrantyLength = 90;
            model.Rows[0].WarrantyUnit = "days";
            model.Rows[1].WarrantyLength = 0;

            h.Service.CreateSimilar(model);

            var created = NewAssets(h.Uow);
            Assert.AreEqual(new DateTime(2026, 3, 31), created[0].WarrantyEndDate, "1 Jan + 90 days - 1 day");
            Assert.IsNull(created[1].WarrantyEndDate);
        }

        // ---- Q20: type / sub-type change ----

        [Test]
        public void TypeChange_DepreciationSwitchesToTheNewSubTypeDefaults_BrandModelFromNewSubType()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.AssetTypeId = TableType;
            model.AssetSubTypeId = OfficeTable;
            // the posted values still belong to the source's sub-type (no UI reset): they must not be used
            model.DepreciationSubTypeId = FoldableChair;

            h.Service.CreateSimilar(model);

            var asset = NewAssets(h.Uow).Single();
            Assert.AreEqual(2, asset.CategoryId, "the category follows the type");
            Assert.AreEqual(TableType, asset.AssetTypeId);
            Assert.AreEqual(OfficeTable, asset.AssetSubTypeId);
            Assert.AreEqual(DepreciationMethod.StraightLine, asset.DepreciationMethod);
            Assert.IsNull(asset.DepreciationLifeMonths);
            Assert.IsNull(asset.DepreciationRatePercent);
            Assert.AreEqual(500m, asset.SalvageValue, "salvage value stays as copied");
            Assert.AreEqual("Zed", asset.Brand);
            Assert.AreEqual("T-200", asset.Model);
            StringAssert.Contains("typeChanged=yes", h.Audit.Rows.Single(x => x.Action == AssetService.CreatedSimilarAuditAction).NewValues);
        }

        [Test]
        public void TypeChange_ValuesEnteredForTheNewSubType_AreKept()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.AssetTypeId = TableType;
            model.AssetSubTypeId = OfficeTable;
            model.DepreciationSubTypeId = OfficeTable;
            model.DepreciationMethod = DepreciationMethod.ReducingBalance;
            model.UseCustomDepreciationLife = true;
            model.DepreciationLifeMonths = 36;
            model.UseCustomDepreciationRate = false;
            model.DepreciationRatePercent = null;

            h.Service.CreateSimilar(model);

            var asset = NewAssets(h.Uow).Single();
            Assert.AreEqual(DepreciationMethod.ReducingBalance, asset.DepreciationMethod);
            Assert.AreEqual(36, asset.DepreciationLifeMonths);
        }

        [Test]
        public void WithoutDepreciationPermission_SourceValuesAreUsed_PostedValuesIgnored()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.CanManageDepreciationSettings = false;
            model.DepreciationMethod = DepreciationMethod.StraightLine;
            model.DepreciationLifeMonths = 1;
            model.SalvageValue = 1m;

            h.Service.CreateSimilar(model);

            var asset = NewAssets(h.Uow).Single();
            Assert.AreEqual(DepreciationMethod.ReducingBalance, asset.DepreciationMethod);
            Assert.AreEqual(60, asset.DepreciationLifeMonths);
            Assert.AreEqual(20m, asset.DepreciationRatePercent);
            Assert.AreEqual(500m, asset.SalvageValue);
        }

        [Test]
        public void WithoutDepreciationPermission_TypeChange_UsesDefaults()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.CanManageDepreciationSettings = false;
            model.AssetTypeId = TableType;
            model.AssetSubTypeId = OfficeTable;

            h.Service.CreateSimilar(model);

            var asset = NewAssets(h.Uow).Single();
            Assert.AreEqual(DepreciationMethod.StraightLine, asset.DepreciationMethod);
            Assert.IsNull(asset.DepreciationLifeMonths);
            Assert.IsNull(asset.DepreciationRatePercent);
        }

        // ---- all-or-nothing and double submit ----

        [Test]
        public void Create_FailureOnAnyRow_SavesNothing_AndTheFormCanBeRetried()
        {
            var operations = new Mock<IOperationsQueryRepository>();
            // free when the table is checked, taken by the time row 3 is saved (someone else used it meanwhile)
            operations.SetupSequence(x => x.ExistsActiveSerialNumber(1, "SN-3", It.IsAny<int?>())).Returns(false).Returns(true);
            var inner = Seed();
            var uow = new RollbackUnitOfWork(inner);
            var h = Create(inner, operations: operations.Object, unitOfWork: uow);
            var model = Model(h.Service,
                Row(ArtRoom, new DateTime(2026, 1, 1), 0m, "SN-1"),
                Row(ArtRoom, new DateTime(2026, 1, 1), 0m, "SN-2"),
                Row(ArtRoom, new DateTime(2026, 1, 1), 0m, "SN-3"));

            var ex = Assert.Throws<BusinessException>(() => h.Service.CreateSimilar(model));

            StringAssert.Contains("SN-3", ex.Message);
            Assert.AreEqual(1, uow.RolledBack);
            Assert.AreEqual(0, NewAssets(inner).Count, "rows 1 and 2 were rolled back");
            Assert.IsFalse(h.Service.ValidateCreateSimilar(model).Any(x => x.Message == AssetService.BatchAlreadySavedMessage), "a failed save frees the form");
        }

        [Test]
        public void DoubleSubmit_SameForm_CreatesOnce()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null), Row(Admin, new DateTime(2026, 1, 1), 0m, null));

            h.Service.CreateSimilar(model);
            var ex = Assert.Throws<BusinessException>(() => h.Service.CreateSimilar(model));

            Assert.AreEqual(AssetService.BatchAlreadySavedMessage, ex.Message);
            Assert.AreEqual(2, NewAssets(h.Uow).Count);
            Assert.AreEqual(AssetService.BatchAlreadySavedMessage, h.Service.ValidateCreateSimilar(model).Single().Message);
        }

        [Test]
        public void MissingBatchId_IsRefused()
        {
            var h = Create(Seed());
            var model = Model(h.Service, Row(ArtRoom, new DateTime(2026, 1, 1), 0m, null));
            model.BatchId = " ";

            Assert.AreEqual("This form has expired. Open Create similar again.", h.Service.ValidateCreateSimilar(model).Single().Message);
        }

        // ---- tag preview ----

        [Test]
        public void TagPreview_StructuredTags_PeeksTheNextNumber_WithoutReserving()
        {
            var store = new Mock<IAssetTagSequenceStore>();
            store.Setup(x => x.PeekNext(1, It.IsAny<string>())).Returns(12);
            var h = Create(Seed(), tagStore: store.Object);

            var preview = h.Service.GetCreateSimilarTagPreview(new[] { ArtRoom, OtherOrgRoom, 999 });

            Assert.AreEqual(1, preview.Count, "other company and unknown rooms are skipped");
            Assert.AreEqual(ArtRoom, preview[0].DepartmentId);
            Assert.IsTrue(preview[0].Structured);
            Assert.IsFalse(string.IsNullOrWhiteSpace(preview[0].Prefix));
            Assert.AreEqual(12, preview[0].Next);
            store.Verify(x => x.AllocateNext(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void TagPreview_StructuredTagsOff_SaysRandom()
        {
            var uow = Seed();
            uow.Seed(new SystemSetting { Id = 1, SettingKey = AssetTagPrefixResolver.EnabledSettingKey, SettingValue = "false", IsActive = true });

            var preview = Create(uow).Service.GetCreateSimilarTagPreview(new[] { ArtRoom });

            Assert.IsFalse(preview.Single().Structured);
        }

        // ---- permissions, buttons, no print (source checks) ----

        [Test]
        public void Source_ControllerActionsNeedAssetsCreate_AndThereIsNoPrintButton()
        {
            var controller = ReadSource("src", "AssetManagement.Web", "Controllers", "AssetsController.CreateSimilar.cs");
            Assert.AreEqual(3, CountOf(controller, "[PermissionAuthorize(\"Assets.Create\")]"), "GET, POST and the tag preview");
            StringAssert.Contains("[ValidateAntiForgeryToken]", controller);

            var details = ReadSource("src", "AssetManagement.Web", "Views", "Assets", "Details.cshtml");
            StringAssert.Contains("var canCreateSimilar = assetActionsAllowed && Html.HasPermission(\"Assets.Create\");", details);
            StringAssert.Contains("Url.Action(\"CreateSimilar\", new { id = Model.Id })", details);

            var scan = ReadSource("src", "AssetManagement.Web", "Controllers", "AssetScanController.cs");
            StringAssert.Contains("_authorizationService.HasPermission(userId, \"Assets.Create\")", scan);
            StringAssert.Contains("data-am-scan-create-similar", ReadSource("src", "AssetManagement.Web", "Scripts", "app", "asset-scan.js"));
            StringAssert.Contains("data-am-scan-create-similar", ReadSource("src", "AssetManagement.Web", "Views", "AssetScan", "_ScanLookupResult.cshtml"));

            foreach (var view in new[] { "CreateSimilar.cshtml", "CreateSimilarResult.cshtml", "_CreatedAssetsList.cshtml" })
            {
                var text = ReadSource("src", "AssetManagement.Web", "Views", "Assets", view);
                Assert.IsFalse(text.IndexOf(">Print", StringComparison.OrdinalIgnoreCase) >= 0, view + " has no print button (Q18)");
                Assert.IsFalse(text.IndexOf("PrintLabel", StringComparison.OrdinalIgnoreCase) >= 0, view);
                Assert.IsFalse(text.IndexOf("dept-room-picker", StringComparison.OrdinalIgnoreCase) >= 0, view + ": the room picker is unchanged (room/class-first search held)");
            }

            var script = ReadSource("src", "AssetManagement.Web", "Scripts", "app", "create-similar.js");
            Assert.IsFalse(script.Contains("9100") || script.Contains("9101") || script.IndexOf("printer", StringComparison.OrdinalIgnoreCase) >= 0, "no printer calls");
        }

        [Test]
        public void Source_CreateSimilarSavesThroughCreate_InOneTransaction()
        {
            var service = ReadSource("src", "AssetManagement.Application", "Services", "Assets", "AssetService.CreateSimilar.cs");
            StringAssert.Contains("_unitOfWork.ExecuteInTransaction(", service);
            StringAssert.Contains("var assetId = Create(createModel);", service);
            StringAssert.Contains("AssetTag = null,", service);
        }

        // ---- helpers ----

        private sealed class Harness
        {
            public AssetService Service { get; set; }
            public FakeUnitOfWork Uow { get; set; }
            public RecordingAuditWriter Audit { get; set; }
        }

        private static Harness Create(
            FakeUnitOfWork uow,
            IDepartmentScopeService scope = null,
            IAuthorizationService authorization = null,
            IOperationsQueryRepository operations = null,
            IAssetTagSequenceStore tagStore = null,
            IUnitOfWork unitOfWork = null)
        {
            var audit = new RecordingAuditWriter();
            var service = new AssetService(
                unitOfWork ?? uow,
                audit,
                scope ?? new NoOpDepartmentScopeService(),
                new FakeAssetScanLookupRepository(uow),
                new FakeUserService(),
                new FakeCurrentUserContext("test-user"),
                new FakeOrganizationScopeService(),
                new FakeAssetQueryService(),
                new NoOpWorkflowGuard(),
                new FakeApprovalWorkflowEngine(uow, new NoOpAuditWriter()),
                new NoOpOutboxWriter(),
                new NoOpWebhookService(),
                new FakeReferenceDataCache(),
                TestServiceFactory.CreateAssetSubTypeService(uow),
                operations ?? new FakeOperationsQueryRepository(),
                authorization ?? new NoOpAuthorizationService(),
                tagStore,
                null);
            return new Harness { Service = service, Uow = uow, Audit = audit };
        }

        private static FakeUnitOfWork Seed()
        {
            var uow = new FakeUnitOfWork();
            var now = DateTime.UtcNow;
            uow.Seed(new AssetCategory { Id = 1, OrganizationId = 1, Name = "Furniture", CreatedAt = now, IsActive = true });
            uow.Seed(new AssetCategory { Id = 2, OrganizationId = 1, Name = "Tables", CreatedAt = now, IsActive = true });
            uow.Seed(new AssetType { Id = ChairType, OrganizationId = 1, Name = "Chair", AssetCategoryId = 1, CreatedAt = now, IsActive = true });
            uow.Seed(new AssetType { Id = TableType, OrganizationId = 1, Name = "Table", AssetCategoryId = 2, CreatedAt = now, IsActive = true });
            uow.Seed(new AssetSubType { Id = FoldableChair, OrganizationId = 1, AssetTypeId = ChairType, Name = "Foldable chair", Brand = "Acme", Model = "FC-1", IsActive = true, CreatedAt = now });
            uow.Seed(new AssetSubType { Id = OfficeTable, OrganizationId = 1, AssetTypeId = TableType, Name = "Office table", Brand = "Zed", Model = "T-200", IsActive = true, CreatedAt = now });
            uow.Seed(new AssetSubType { Id = OldTable, OrganizationId = 1, AssetTypeId = TableType, Name = "Old table", IsActive = false, CreatedAt = now });
            uow.Seed(Department(Admin, "Administration", null, 1, true, DepartmentKind.Administrative));
            uow.Seed(Department(ArtRoom, "Art room", Admin, 1, true, DepartmentKind.Room));
            uow.Seed(Department(ClosedRoom, "Closed room", Admin, 1, false, DepartmentKind.Room));
            uow.Seed(Department(OtherOrgRoom, "Elsewhere", null, 2, true, DepartmentKind.Room));
            uow.Seed(Department(HiddenRoom, "Hidden store", Admin, 1, true, DepartmentKind.Room));
            uow.Seed(Department(BiologyLab, "Biology Lab", Admin, 1, true, DepartmentKind.Room));
            uow.Seed(SourceAsset(SourceId, "FURN-001"));
            return uow;
        }

        private static Department Department(int id, string name, int? parentId, int organizationId, bool isActive, DepartmentKind kind)
        {
            return new Department
            {
                Id = id,
                Name = name,
                ParentDepartmentId = parentId,
                OrganizationId = organizationId,
                IsActive = isActive,
                DepartmentKind = kind,
                CreatedAt = DateTime.UtcNow
            };
        }

        private static Asset SourceAsset(int id, string tag, int organizationId = 1, int departmentId = ArtRoom)
        {
            return new Asset
            {
                Id = id,
                OrganizationId = organizationId,
                AssetTag = tag,
                AssetName = "Foldable chair",
                Description = "Blue, padded",
                SerialNumber = "SRC-" + id,
                CategoryId = 1,
                AssetTypeId = ChairType,
                AssetSubTypeId = FoldableChair,
                DepartmentId = departmentId,
                SupplierId = 5,
                Currency = "KES",
                AcquisitionCost = 2500m,
                CurrentStatus = AssetStatus.InStore,
                Condition = AssetCondition.Fair,
                DepreciationMethod = DepreciationMethod.ReducingBalance,
                DepreciationLifeMonths = 60,
                DepreciationRatePercent = 20m,
                SalvageValue = 500m,
                PurchaseDate = new DateTime(2025, 1, 1),
                WarrantyStartDate = new DateTime(2025, 1, 1),
                WarrantyEndDate = new DateTime(2025, 12, 31),
                CreatedAt = new DateTime(2025, 1, 1),
                IsActive = true
            };
        }

        private static CreateSimilarRowVm Row(int? departmentId, DateTime? purchaseDate, decimal? cost, string serial)
        {
            return new CreateSimilarRowVm { DepartmentId = departmentId, PurchaseDate = purchaseDate, AcquisitionCost = cost, SerialNumber = serial };
        }

        private static CreateSimilarVm Model(AssetService service, params CreateSimilarRowVm[] rows)
        {
            var model = service.GetCreateSimilarForm(SourceId);
            model.CanManageDepreciationSettings = true;
            model.Currency = "KES";
            model.Quantity = rows.Length;
            model.Rows = rows.ToList();
            return model;
        }

        private static List<Asset> NewAssets(FakeUnitOfWork uow)
        {
            return uow.Repository<Asset>().GetAll().Where(x => x.Id > SourceId).OrderBy(x => x.Id).ToList();
        }

        private static int CountOf(string text, string value)
        {
            var count = 0;
            for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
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

        private sealed class AuditRow
        {
            public string Action { get; set; }
            public string EntityType { get; set; }
            public string EntityId { get; set; }
            public string OldValues { get; set; }
            public string NewValues { get; set; }
        }

        private sealed class RecordingAuditWriter : IAuditWriter
        {
            public List<AuditRow> Rows { get; } = new List<AuditRow>();

            public void Write(string action, string entityType, string entityId, string oldValues, string newValues)
            {
                Rows.Add(new AuditRow { Action = action, EntityType = entityType, EntityId = entityId, OldValues = oldValues, NewValues = newValues });
            }
        }

        /// <summary>Denies one department for both asset visibility and adding assets.</summary>
        private sealed class DenyDepartmentScope : IDepartmentScopeService
        {
            private readonly int _deniedDepartmentId;
            private readonly NoOpDepartmentScopeService _inner = new NoOpDepartmentScopeService();

            public DenyDepartmentScope(int deniedDepartmentId)
            {
                _deniedDepartmentId = deniedDepartmentId;
            }

            public bool BypassesDepartmentScope => false;
            public bool IncludesClassDepartmentAssets => false;
            public int? ScopedDepartmentId => null;
            public IQueryable<Asset> ApplyAssetScope(IQueryable<Asset> query) => query;
            public IQueryable<Department> ApplyDepartmentScope(IQueryable<Department> query) => query;

            public void EnsureCanAccessAsset(Asset asset)
            {
                if (asset != null && asset.DepartmentId == _deniedDepartmentId)
                {
                    throw new BusinessException("Asset not found.");
                }
            }

            public void EnsureCanAccessDepartment(Department department)
            {
                if (department != null && department.Id == _deniedDepartmentId)
                {
                    throw new BusinessException("You can't use that department.");
                }
            }

            public void EnsureCanAccessDepartmentId(int departmentId)
            {
                if (departmentId == _deniedDepartmentId)
                {
                    throw new BusinessException("You can't use that department.");
                }
            }

            public void EnsureCanCreateForRequisitionTarget(Department department) => _inner.EnsureCanCreateForRequisitionTarget(department);
            public int CountVisibleDepartments(bool activeOnly = true) => _inner.CountVisibleDepartments(activeOnly);
        }

        /// <summary>FakeUnitOfWork whose ExecuteInTransaction undoes added assets when the action throws (like a SQL rollback).</summary>
        private sealed class RollbackUnitOfWork : IUnitOfWork
        {
            public RollbackUnitOfWork(FakeUnitOfWork inner)
            {
                Inner = inner;
            }

            public FakeUnitOfWork Inner { get; private set; }
            public int RolledBack { get; private set; }

            public IRepository<T> Repository<T>() where T : class, new() => Inner.Repository<T>();
            public IEntityWriter<T> Writer<T>() where T : class, new() => Inner.Writer<T>();
            public int SaveChanges() => Inner.SaveChanges();
            public void BeginTransaction() => Inner.BeginTransaction();
            public void Commit() => Inner.Commit();
            public void Rollback() => Inner.Rollback();

            public void ExecuteInTransaction(Action action)
            {
                var before = new HashSet<int>(Inner.Repository<Asset>().GetAll().Select(x => x.Id));
                try
                {
                    action();
                }
                catch
                {
                    foreach (var added in Inner.Repository<Asset>().GetAll().Where(x => !before.Contains(x.Id)).ToList())
                    {
                        Inner.Repository<Asset>().Remove(added);
                    }

                    RolledBack++;
                    throw;
                }
            }

            public void TrackAdd(object entity) => Inner.TrackAdd(entity);
            public void PersistConditionalApprovalUpdate(object entity, int expectedStage) => Inner.PersistConditionalApprovalUpdate(entity, expectedStage);
            public int GetRemainingPurchaseQuantity(int purchaseRecordId) => Inner.GetRemainingPurchaseQuantity(purchaseRecordId);
            public void ClearTracking() => Inner.ClearTracking();
            public void Dispose() => Inner.Dispose();
        }
    }
}
