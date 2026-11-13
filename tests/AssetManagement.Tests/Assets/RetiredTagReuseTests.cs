using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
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

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-11-13 (Allan, tag-to-register phase 1): an asset tag is used once per company, for ever. A tag of a deleted,
    /// Retired or Disposed asset is refused with a clear message (name hidden when the user can't see that asset) on the
    /// full Create form, Edit, the import / random-tag fallback, and a SQL duplicate-key error never reaches the user.
    /// </summary>
    [TestFixture]
    public class RetiredTagReuseTests
    {
        private const int SubTypeId = 41;
        private const int HiddenDepartmentId = 99;

        // 1. inactive (deleted) asset
        [Test]
        public void Create_WithTagOfDeletedAsset_IsRefused_WithRetiredMessageAndName()
        {
            var uow = SeedCatalog();
            uow.Seed(Asset(10, "ENT-ART-023", "Foldable chair", isActive: false, status: AssetStatus.InStore));
            var service = CreateService(uow);

            var ex = Assert.Throws<BusinessException>(() => service.Create(BuildCreateVm("ent-art-023")));

            Assert.AreEqual("Tag ENT-ART-023 belonged to a retired asset (Foldable chair) and can't be reused. Use another label.", ex.Message);
            Assert.AreEqual(1, uow.Repository<Asset>().GetAll().Count(), "nothing saved");
        }

        // 2. Retired and Disposed status (still active rows)
        [TestCase(AssetStatus.Retired)]
        [TestCase(AssetStatus.Disposed)]
        public void Create_WithTagOfRetiredOrDisposedAsset_IsRefused(AssetStatus status)
        {
            var uow = SeedCatalog();
            uow.Seed(Asset(11, "OLD-001", "Old projector", isActive: true, status: status));
            var service = CreateService(uow);

            var ex = Assert.Throws<BusinessException>(() => service.Create(BuildCreateVm("OLD-001")));

            StringAssert.StartsWith("Tag OLD-001 belonged to a retired asset (Old projector)", ex.Message);
            StringAssert.EndsWith("can't be reused. Use another label.", ex.Message);
        }

        // 3. in use on an active asset: a different, clear message
        [Test]
        public void Create_WithTagInUse_IsRefused_WithInUseMessage()
        {
            var uow = SeedCatalog();
            uow.Seed(Asset(12, "ENT-ART-024", "Easel", isActive: true, status: AssetStatus.InStore));
            var service = CreateService(uow);

            var ex = Assert.Throws<BusinessException>(() => service.Create(BuildCreateVm("ENT-ART-024")));

            Assert.AreEqual("Tag ENT-ART-024 is already used by Easel. Use another label.", ex.Message);
        }

        // 4. Edit: changing to a retired tag is refused; keeping its own tag is allowed
        [Test]
        public void Edit_ToRetiredTag_IsRefused_KeepingOwnTag_IsAllowed()
        {
            var uow = SeedCatalog();
            uow.Seed(Asset(20, "ART-100", "Chair A", isActive: true, status: AssetStatus.InStore));
            uow.Seed(Asset(21, "ART-101", "Chair B (deleted)", isActive: false, status: AssetStatus.InStore));
            var service = CreateService(uow);

            var edit = BuildEditVm(20, "ART-101");
            var ex = Assert.Throws<BusinessException>(() => service.Update(edit));
            StringAssert.Contains("belonged to a retired asset (Chair B (deleted))", ex.Message);
            Assert.AreEqual("ART-100", uow.Repository<Asset>().GetById(20).AssetTag, "tag unchanged");

            Assert.IsTrue(service.CheckAssetTag("art-100", 20).IsAvailable, "own tag is fine");
            Assert.DoesNotThrow(() => service.Update(BuildEditVm(20, "ART-100")));
            Assert.AreEqual("ART-100", uow.Repository<Asset>().GetById(20).AssetTag);
        }

        // 5. name hidden when the user can't see the retired asset (scope, or no Assets.View)
        [Test]
        public void Message_HidesName_WhenUserCannotSeeTheAsset()
        {
            var uow = SeedCatalog();
            var hidden = Asset(30, "SEC-009", "Head's laptop", isActive: false, status: AssetStatus.Disposed);
            hidden.DepartmentId = HiddenDepartmentId;
            uow.Seed(hidden);

            var scoped = CreateService(uow, scope: new HideDepartmentScope(HiddenDepartmentId));
            var ex = Assert.Throws<BusinessException>(() => scoped.Create(BuildCreateVm("SEC-009")));
            Assert.AreEqual("Tag SEC-009 belonged to a retired asset and can't be reused. Use another label.", ex.Message);
            StringAssert.DoesNotContain("laptop", ex.Message);

            var noView = CreateService(uow, authorization: new FixedPermissionAuthorizationService("Assets.Create", "Assets.Edit"));
            var ex2 = Assert.Throws<BusinessException>(() => noView.Create(BuildCreateVm("SEC-009")));
            StringAssert.DoesNotContain("laptop", ex2.Message);
        }

        // 6. active alias keeps its existing message (regression)
        [Test]
        public void Create_WithActiveAlias_KeepsAliasMessage()
        {
            var uow = SeedCatalog();
            var aliases = new Mock<IAssetTagRenameStore>();
            aliases.Setup(x => x.AliasExists(1, "ACA-EXA-007")).Returns(true);
            var service = CreateService(uow, renameStore: aliases.Object);

            var ex = Assert.Throws<BusinessException>(() => service.Create(BuildCreateVm("aca-exa-007")));

            Assert.AreEqual("AssetTag 'ACA-EXA-007' is an old tag that still points to a renamed asset. Choose another tag.", ex.Message);
        }

        // 7. a SQL duplicate-key error on save becomes the same message (never SQL text)
        [Test]
        public void SqlDuplicateKeyOnSave_IsTranslated_ToTagMessage()
        {
            var inner = SeedCatalog();
            var uow = new ThrowingSaveUnitOfWork(inner, new InvalidOperationException("Save failed",
                new Exception("Cannot insert duplicate key row in object 'dbo.Asset' with unique index 'IX_Asset_Org_AssetTag'. The duplicate key value is (1, RACE-001).")));
            uow.OnSave = () => inner.Seed(Asset(40, "RACE-001", "Racing chair", isActive: false, status: AssetStatus.InStore));
            var service = CreateService(uow);

            var ex = Assert.Throws<BusinessException>(() => service.Create(BuildCreateVm("RACE-001")));

            StringAssert.DoesNotContain("duplicate key", ex.Message);
            StringAssert.DoesNotContain("IX_Asset", ex.Message);
            StringAssert.StartsWith("Tag RACE-001 belonged to a retired asset (Racing chair)", ex.Message);

            Assert.IsTrue(AssetTagReuseRules.IsAssetTagUniqueViolation(new Exception("x", new Exception("Cannot insert duplicate key row in object 'dbo.Asset' with unique index 'IX_AssetTag'."))));
            Assert.IsFalse(AssetTagReuseRules.IsAssetTagUniqueViolation(new Exception("Cannot insert duplicate key row in object 'dbo.Asset' with unique index 'IX_Asset_Org_SerialNumber'.")));
            StringAssert.StartsWith("Tag RACE-002 already belongs to another asset", AssetTagReuseRules.UnknownHolderMessage("race-002"));
        }

        // 8. import: duplicate-key rows get the plain tag message (no SQL text); the import random fallback skips retired tags
        [Test]
        public void Import_DuplicateRowMessage_HasNoSqlText_AndFallbackSkipsRetiredTags()
        {
            var sqlText = new Exception("Cannot insert duplicate key row in object 'dbo.Asset' with unique index 'IX_Asset_Org_AssetTag'. The duplicate key value is (13, ENT-ART-023).");
            var message = AssetImportService.DescribeDuplicate(sqlText, null);
            Assert.AreEqual("Tag ENT-ART-023 already belongs to another asset (in use or retired) and can't be reused. Use another label.", message);
            Assert.AreEqual("Duplicate asset tag or serial number; the row was skipped.", AssetImportService.DescribeDuplicate(new Exception("Violation of UNIQUE KEY constraint 'UQ_Serial'."), null));

            var source = ReadSource("src", "AssetManagement.Application", "Services", "Assets", "AssetImportService.cs");
            StringAssert.DoesNotContain("x.IsActive && x.AssetTag != null", source, "random fallback counts every asset");
            StringAssert.DoesNotContain("x.IsActive && x.OrganizationId == organizationId && x.AssetTag != null", source, "reserved import tags include inactive assets");
        }

        // 9. Create's random-tag fallback never returns a tag held by an inactive asset
        [Test]
        public void RandomFallback_CountsInactiveAssets()
        {
            var inner = SeedCatalog();
            inner.Seed(new SystemSetting { Id = 1, SettingKey = AssetTagPrefixResolver.EnabledSettingKey, SettingValue = "false", IsActive = true });
            var recording = new RecordingAssetRepository(inner.Repository<Asset>());
            var uow = new ThrowingSaveUnitOfWork(inner, null) { AssetRepository = recording };
            var service = CreateService(uow);

            service.Create(BuildCreateVm(null));

            var created = inner.Repository<Asset>().GetAll().Single();
            Assert.AreEqual(10, created.AssetTag.Length, "random 10-character tag");
            Assert.IsNotNull(recording.LastCountPredicate, "candidate was checked");
            var holds = recording.LastCountPredicate.Compile();
            Assert.IsTrue(holds(new Asset { AssetTag = created.AssetTag, IsActive = false }), "an inactive asset with that tag would block it");
        }

        // source check: no tag-uniqueness query in AssetService filters on IsActive any more
        [Test]
        public void Source_AssetServiceTagChecks_NeverFilterOnIsActive()
        {
            var source = ReadSource("src", "AssetManagement.Application", "Services", "Assets", "AssetService.cs");
            StringAssert.DoesNotContain("x.IsActive && x.AssetTag ==", source);
            StringAssert.DoesNotContain("\"AssetTag must be unique.\"", source);
            StringAssert.Contains("AssetTagReuseRules.Check(", source);
            StringAssert.Contains("SaveChangesTranslatingTagClash(entity, null);", source);
            StringAssert.Contains("SaveChangesTranslatingTagClash(entity, entity.Id);", source);
            var rules = ReadSource("src", "AssetManagement.Application", "Helpers", "AssetTagReuseRules.cs");
            StringAssert.Contains("belonged to a retired asset", rules);
        }

        // ---- helpers ----

        private static AssetService CreateService(
            IUnitOfWork uow,
            IDepartmentScopeService scope = null,
            IAuthorizationService authorization = null,
            IAssetTagRenameStore renameStore = null)
        {
            var fake = uow as FakeUnitOfWork ?? ((ThrowingSaveUnitOfWork)uow).Inner;
            return new AssetService(
                uow,
                new NoOpAuditWriter(),
                scope ?? new NoOpDepartmentScopeService(),
                new FakeAssetScanLookupRepository(fake),
                new FakeUserService(),
                new FakeCurrentUserContext("test-user"),
                new FakeOrganizationScopeService(),
                new FakeAssetQueryService(),
                new NoOpWorkflowGuard(),
                new FakeApprovalWorkflowEngine(fake, new NoOpAuditWriter()),
                new NoOpOutboxWriter(),
                new NoOpWebhookService(),
                new FakeReferenceDataCache(),
                TestServiceFactory.CreateAssetSubTypeService(fake),
                new FakeOperationsQueryRepository(),
                authorization ?? new NoOpAuthorizationService(),
                null,
                renameStore);
        }

        private static FakeUnitOfWork SeedCatalog()
        {
            var unitOfWork = new FakeUnitOfWork();
            unitOfWork.Seed(new AssetCategory { Id = 1, Name = "Furniture", CreatedAt = DateTime.UtcNow, IsActive = true });
            unitOfWork.Seed(new AssetType { Id = 1, Name = "Chair", AssetCategoryId = 1, CreatedAt = DateTime.UtcNow, IsActive = true });
            unitOfWork.Seed(new AssetSubType { Id = SubTypeId, AssetTypeId = 1, Name = "Foldable chair", IsActive = true, CreatedAt = DateTime.UtcNow });
            return unitOfWork;
        }

        private static Asset Asset(int id, string tag, string name, bool isActive, AssetStatus status)
        {
            return new Asset
            {
                Id = id,
                OrganizationId = 1,
                AssetTag = tag,
                AssetName = name,
                CategoryId = 1,
                AssetTypeId = 1,
                AssetSubTypeId = SubTypeId,
                Currency = "KES",
                CurrentStatus = status,
                PurchaseDate = DateTime.UtcNow.AddYears(-1),
                CreatedAt = DateTime.UtcNow.AddYears(-1),
                IsActive = isActive
            };
        }

        private static AssetCreateVm BuildCreateVm(string tag)
        {
            return new AssetCreateVm
            {
                AssetTag = tag,
                AssetName = "Foldable chair",
                CategoryId = 1,
                AssetTypeId = 1,
                AssetSubTypeId = SubTypeId,
                PurchaseDate = DateTime.UtcNow,
                Currency = "KES",
                DepreciationMethod = DepreciationMethod.StraightLine,
                DepreciationStartDate = DateTime.UtcNow
            };
        }

        private static AssetEditVm BuildEditVm(int id, string tag)
        {
            return new AssetEditVm
            {
                Id = id,
                AssetTag = tag,
                AssetName = "Chair A",
                CategoryId = 1,
                AssetTypeId = 1,
                AssetSubTypeId = SubTypeId,
                PurchaseDate = DateTime.UtcNow.AddYears(-1),
                Currency = "KES",
                DepreciationMethod = DepreciationMethod.StraightLine,
                DepreciationStartDate = DateTime.UtcNow.AddYears(-1)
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

        /// <summary>Scope that hides assets of one department (EnsureCanAccessAsset throws), everything else allowed.</summary>
        private sealed class HideDepartmentScope : IDepartmentScopeService
        {
            private readonly int _hiddenDepartmentId;
            private readonly NoOpDepartmentScopeService _inner = new NoOpDepartmentScopeService();

            public HideDepartmentScope(int hiddenDepartmentId)
            {
                _hiddenDepartmentId = hiddenDepartmentId;
            }

            public bool BypassesDepartmentScope => false;
            public bool IncludesClassDepartmentAssets => false;
            public int? ScopedDepartmentId => null;
            public IQueryable<Asset> ApplyAssetScope(IQueryable<Asset> query) => query;
            public IQueryable<Department> ApplyDepartmentScope(IQueryable<Department> query) => query;

            public void EnsureCanAccessAsset(Asset asset)
            {
                if (asset != null && asset.DepartmentId == _hiddenDepartmentId)
                {
                    throw new BusinessException("Asset not found.");
                }
            }

            public void EnsureCanAccessDepartment(Department department) => _inner.EnsureCanAccessDepartment(department);
            public void EnsureCanAccessDepartmentId(int departmentId) => _inner.EnsureCanAccessDepartmentId(departmentId);
            public void EnsureCanCreateForRequisitionTarget(Department department) => _inner.EnsureCanCreateForRequisitionTarget(department);
            public int CountVisibleDepartments(bool activeOnly = true) => _inner.CountVisibleDepartments(activeOnly);
        }

        /// <summary>Delegates to FakeUnitOfWork; SaveChanges can throw a given exception (after OnSave), Asset repo can be swapped.</summary>
        private sealed class ThrowingSaveUnitOfWork : IUnitOfWork
        {
            private readonly Exception _saveError;

            public ThrowingSaveUnitOfWork(FakeUnitOfWork inner, Exception saveError)
            {
                Inner = inner;
                _saveError = saveError;
            }

            public FakeUnitOfWork Inner { get; private set; }
            public Action OnSave { get; set; }
            public IRepository<Asset> AssetRepository { get; set; }

            public IRepository<T> Repository<T>() where T : class, new()
            {
                if (typeof(T) == typeof(Asset) && AssetRepository != null)
                {
                    return (IRepository<T>)AssetRepository;
                }

                return Inner.Repository<T>();
            }

            public IEntityWriter<T> Writer<T>() where T : class, new() => Inner.Writer<T>();

            public int SaveChanges()
            {
                if (_saveError != null)
                {
                    var hook = OnSave;
                    OnSave = null;
                    if (hook != null)
                    {
                        hook();
                    }

                    throw _saveError;
                }

                return Inner.SaveChanges();
            }

            public void BeginTransaction() => Inner.BeginTransaction();
            public void Commit() => Inner.Commit();
            public void Rollback() => Inner.Rollback();
            public void ExecuteInTransaction(Action action) => Inner.ExecuteInTransaction(action);
            public void TrackAdd(object entity) => Inner.TrackAdd(entity);
            public void PersistConditionalApprovalUpdate(object entity, int expectedStage) => Inner.PersistConditionalApprovalUpdate(entity, expectedStage);
            public int GetRemainingPurchaseQuantity(int purchaseRecordId) => Inner.GetRemainingPurchaseQuantity(purchaseRecordId);
            public void ClearTracking() => Inner.ClearTracking();
            public void Dispose() => Inner.Dispose();
        }

        /// <summary>Records the predicate of the last Count call (the random-tag candidate check).</summary>
        private sealed class RecordingAssetRepository : IRepository<Asset>
        {
            private readonly IRepository<Asset> _inner;

            public RecordingAssetRepository(IRepository<Asset> inner)
            {
                _inner = inner;
            }

            public Expression<Func<Asset, bool>> LastCountPredicate { get; private set; }

#pragma warning disable 618
            public IQueryable<Asset> Query() => _inner.Query();
            public IEnumerable<Asset> GetAll() => _inner.GetAll();
#pragma warning restore 618
            public IEnumerable<Asset> Find(Expression<Func<Asset, bool>> predicate) => _inner.Find(predicate);

            public int Count(Expression<Func<Asset, bool>> predicate)
            {
                if (LastCountPredicate == null && predicate != null && predicate.ToString().Contains("AssetTag"))
                {
                    LastCountPredicate = predicate;
                }

                return _inner.Count(predicate);
            }

            public Asset GetById(object id) => _inner.GetById(id);
            public void Add(Asset entity) => _inner.Add(entity);
            public void Update(Asset entity) => _inner.Update(entity);
            public void Remove(Asset entity) => _inner.Remove(entity);
        }
    }
}
