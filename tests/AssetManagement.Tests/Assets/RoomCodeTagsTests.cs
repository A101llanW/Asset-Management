using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetManagement.Application.Contracts;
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
    /// 2026-11-16: new assets use the TARGET room's code (feature/room-code-tags, Q1 C and Q2 (i), recommended, not yet confirmed).
    /// </summary>
    [TestFixture]
    public class RoomCodeTagsTests
    {
        private const int AcademicsId = 200;
        private const int ArtRoomId = 251;
        private const int MusicRoomId = 268;
        private const int Grade2AId = 270;
        private const int ChairType = 1;
        private const int FoldableChair = 41;
        private const int SourceId = 100;

        [Test]
        public void Resolver_StoredRoomCode_BeatsRenameHistory()
        {
            var departments = Tree(artPrefix: "ENT-ART");
            var options = new AssetTagPrefixResolver.Options
            {
                UseRenameHistoryFallback = true,
                RenameHistoryPrefixes = new Dictionary<int, string> { { ArtRoomId, "OLD-ART" } }
            };

            var resolution = AssetTagPrefixResolver.ResolveWithOptions(ArtRoomId, departments, options);

            Assert.AreEqual("ENT-ART", resolution.Prefix);
            Assert.AreEqual(AssetTagPrefixResolver.SourceRoomOverride, resolution.Source);
        }

        [Test]
        public void Resolver_EmptyRoom_UsesRenameHistory_BeforeParentOrDerived()
        {
            var departments = Tree(artPrefix: null, parentPrefix: "ACADEM");
            var options = new AssetTagPrefixResolver.Options
            {
                UseRenameHistoryFallback = true,
                RenameHistoryPrefixes = new Dictionary<int, string> { { ArtRoomId, "ENT-ART" } }
            };

            var resolution = AssetTagPrefixResolver.ResolveWithOptions(ArtRoomId, departments, options);

            Assert.AreEqual("ENT-ART", resolution.Prefix);
            Assert.AreEqual(AssetTagRenameHistoryFallback.Source, resolution.Source);
            Assert.AreEqual(ArtRoomId, resolution.SourceDepartmentId);
        }

        [Test]
        public void Resolver_NoCodeAndNoHistory_KeepsExistingDerivedFallback()
        {
            var departments = Tree(artPrefix: null, parentPrefix: null);
            var options = new AssetTagPrefixResolver.Options { UseRenameHistoryFallback = true };

            var resolution = AssetTagPrefixResolver.ResolveWithOptions(ArtRoomId, departments, options);

            Assert.AreEqual("ACADEM-ARTROO", resolution.Prefix);
            Assert.AreEqual(AssetTagPrefixResolver.SourceDerivedDefault, resolution.Source);
        }

        [Test]
        public void Resolver_HistoryFallbackOff_IgnoresRenameHistory()
        {
            var departments = Tree(artPrefix: null);
            var options = new AssetTagPrefixResolver.Options
            {
                UseRenameHistoryFallback = false,
                RenameHistoryPrefixes = new Dictionary<int, string> { { ArtRoomId, "ENT-ART" } }
            };

            var resolution = AssetTagPrefixResolver.ResolveWithOptions(ArtRoomId, departments, options);

            Assert.AreEqual("ACADEM-ARTROO", resolution.Prefix);
            Assert.AreEqual(AssetTagPrefixResolver.SourceDerivedDefault, resolution.Source);
        }

        [Test]
        public void Generator_ArtRoom_WithSixtyEntArtTags_GivesEntArt061()
        {
            var h = CreateHarness(artPrefix: null, history: History(ArtRoomId, "ENT-ART"), seedEntArtCount: 60);

            var tag = AssetTagPrefixGenerator.TryGenerate(h.Uow, h.Sequence, 1, ArtRoomId, null, History(ArtRoomId, "ENT-ART"));

            Assert.AreEqual("ENT-ART-061", tag);
        }

        [Test]
        public void Generator_SequenceIsMaxOfCounterAndHighestUsedPlusOne()
        {
            var h = CreateHarness(artPrefix: "ENT-ART", seedEntArtCount: 60);
            h.Sequence.SetLastValue("ENT-ART", 80);

            var tag = AssetTagPrefixGenerator.TryGenerate(h.Uow, h.Sequence, 1, ArtRoomId, null, null);

            Assert.AreEqual("ENT-ART-081", tag);
        }

        [Test]
        public void Create_SingleAdd_ArtRoom_GivesEntArt061()
        {
            var h = CreateHarness(artPrefix: null, history: History(ArtRoomId, "ENT-ART"), seedEntArtCount: 60);

            var id = h.Service.Create(CreateModel(ArtRoomId));
            var created = h.Uow.Repository<Asset>().GetById(id);

            Assert.AreEqual("ENT-ART-061", created.AssetTag);
            Assert.AreEqual(ArtRoomId, created.DepartmentId);
        }

        [Test]
        public void CreateReceived_PoReceivePath_UsesTargetRoomCode()
        {
            var h = CreateHarness(artPrefix: "ENT-ART", seedEntArtCount: 60);

            var id = h.Service.CreateReceived(CreateModel(ArtRoomId));
            var created = h.Uow.Repository<Asset>().GetById(id);

            Assert.AreEqual("ENT-ART-061", created.AssetTag);
            Assert.AreEqual(ArtRoomId, created.DepartmentId);
        }

        [Test]
        public void CreateSimilar_IntoDifferentRoom_UsesThatRoomCode()
        {
            var h = CreateHarness(artPrefix: "ENT-ART", musicPrefix: "ENT-MUSIC", seedEntArtCount: 60);
            var model = SimilarModel(h.Service, MusicRoomId);

            var result = h.Service.CreateSimilar(model);
            var created = h.Uow.Repository<Asset>().GetById(result.Created[0].AssetId);

            Assert.AreEqual(1, result.Created.Count);
            Assert.AreEqual("ENT-MUSIC-001", created.AssetTag);
            Assert.AreEqual(MusicRoomId, created.DepartmentId);
            Assert.AreNotEqual("ENT-ART-061", created.AssetTag);
        }

        [Test]
        public void CreateSimilar_IntoArtRoom_GivesEntArt061()
        {
            var h = CreateHarness(artPrefix: null, history: History(ArtRoomId, "ENT-ART"), seedEntArtCount: 60);
            var model = SimilarModel(h.Service, ArtRoomId);

            var result = h.Service.CreateSimilar(model);

            Assert.AreEqual("ENT-ART-061", result.Created[0].AssetTag);
        }

        [Test]
        public void ImportPath_TryGenerate_UsesTargetRoom_NotASourceTag()
        {
            var h = CreateHarness(artPrefix: "ENT-ART", musicPrefix: "ENT-MUSIC", seedEntArtCount: 60);
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var tag = AssetTagPrefixGenerator.TryGenerate(h.Uow, h.Sequence, 1, MusicRoomId, reserved, null);

            Assert.AreEqual("ENT-MUSIC-001", tag);
            Assert.IsTrue(reserved.Contains("ENT-MUSIC-001"));
        }

        [Test]
        public void Source_ImportAndReceiveAndCreate_UseTargetDepartmentAndGenerator()
        {
            var create = ReadSource("src", "AssetManagement.Application", "Services", "Assets", "AssetService.cs");
            StringAssert.Contains("NormalizeOptionalId(model.DepartmentId), null, history)", create);

            var import = ReadSource("src", "AssetManagement.Application", "Services", "Assets", "AssetImportService.cs");
            StringAssert.Contains("AssetTagPrefixGenerator.TryGenerate", import);
            StringAssert.Contains("NormalizeOptionalId(model.DepartmentId), _reservedImportTags, _importRenameHistoryPrefixes)", import);

            var receive = ReadSource("src", "AssetManagement.Application", "Services", "Purchases", "ReceivingService.cs");
            StringAssert.Contains("AssetTag = null", receive);
            StringAssert.Contains("DepartmentId = receiveDepartmentId", receive);
            StringAssert.Contains("DepartmentId = plan.Destination == null ? (int?)null : plan.Destination.Id", receive);

            var similar = ReadSource("src", "AssetManagement.Application", "Services", "Assets", "AssetService.CreateSimilar.cs");
            StringAssert.Contains("DepartmentId = row.DepartmentId,", similar);
            StringAssert.Contains("AssetTag = null,", similar);
        }

        [Test]
        public void RenameTool_SavesPrefixOntoEmptyUniqueRoom()
        {
            var departments = Tree(artPrefix: null).Values.ToList();
            var items = new[]
            {
                new AssetTagRenamePlanItem { AssetId = 1, DepartmentId = ArtRoomId, Prefix = "ENT-ART", NewTag = "ENT-ART-001", OldTag = "OLD1" },
                new AssetTagRenamePlanItem { AssetId = 2, DepartmentId = ArtRoomId, Prefix = "ENT-ART", NewTag = "ENT-ART-002", OldTag = "OLD2" }
            };

            var saves = AssetTagRenameRoomPrefixSaver.Saves(AssetTagRenameRoomPrefixSaver.Plan(items, departments, 1));

            Assert.AreEqual(1, saves.Count);
            Assert.AreEqual(ArtRoomId, saves[0].DepartmentId);
            Assert.AreEqual("ENT-ART", saves[0].Prefix);
        }

        [Test]
        public void RenameTool_DoesNotOverwriteStoredCode_OrSaveADuplicate()
        {
            var departments = Tree(artPrefix: "ENT-ART").Values.ToList();
            departments.Add(new Department
            {
                Id = Grade2AId,
                Name = "Grade 2A",
                OrganizationId = 1,
                IsActive = true,
                DepartmentKind = DepartmentKind.Class,
                ParentDepartmentId = AcademicsId
            });

            var alreadyStored = AssetTagRenameRoomPrefixSaver.Saves(AssetTagRenameRoomPrefixSaver.Plan(
                new[] { new AssetTagRenamePlanItem { AssetId = 1, DepartmentId = ArtRoomId, Prefix = "ENT-ART" } },
                departments,
                1));
            Assert.AreEqual(0, alreadyStored.Count);

            var clash = AssetTagRenameRoomPrefixSaver.Saves(AssetTagRenameRoomPrefixSaver.Plan(
                new[] { new AssetTagRenamePlanItem { AssetId = 2, DepartmentId = Grade2AId, Prefix = "ENT-ART" } },
                departments,
                1));
            Assert.AreEqual(0, clash.Count);
        }

        [Test]
        public void RenameTool_ApplyPath_CallsSaver()
        {
            var controller = ReadSource("src", "AssetManagement.Web", "Controllers", "SettingsController.AssetTagRename.cs");
            StringAssert.Contains("TrySaveAppliedRoomPrefixes(organizationId.Value, outcome.Items)", controller);
            StringAssert.Contains("AssetTagRenameRoomPrefixSaver.Plan", controller);
            StringAssert.Contains("AssetTag.Rename.SaveRoomPrefix", controller);
        }

        [Test]
        public void Settings_DefaultOn_AndCanBeTurnedOffForQ1AorB()
        {
            Assert.IsTrue(AssetTagRenameHistoryFallback.IsEnabled(null));
            Assert.IsTrue(AssetTagRenameRoomPrefixSaver.IsEnabled(null));
            Assert.IsFalse(AssetTagRenameHistoryFallback.IsEnabled(new Dictionary<string, string> { { AssetTagRenameHistoryFallback.SettingKey, "false" } }));
            Assert.IsFalse(AssetTagRenameRoomPrefixSaver.IsEnabled(new Dictionary<string, string> { { AssetTagRenameRoomPrefixSaver.SettingKey, "false" } }));
        }


        [Test]
        public void SaveChangedRoomCode_DoesNotRetagOrTouchHistoryOrOldSequence_NextAssetUsesNewCodeAtRightNumber_OldCodeNotReusedForThatRoom()
        {
            // Stored ENT-ART (60 used, counter 60) plus leftover ENT-STUDIO-007 in the company and a counter of 3
            // for that new prefix, so the next number is max(3, 7) + 1 = 8. Rename history still says ENT-ART and
            // must not win once the room has a stored code. Save must not rewrite AssetTag values or history.
            var history = History(ArtRoomId, "ENT-ART");
            var h = CreateHarness(artPrefix: "ENT-ART", history: history, seedEntArtCount: 60);
            h.Sequence.SetLastValue("ENT-STUDIO", 3);
            var now = DateTime.UtcNow;
            h.Uow.Seed(new Asset
            {
                Id = 9000,
                OrganizationId = 1,
                AssetTag = "ENT-STUDIO-007",
                AssetName = "Leftover studio tag",
                CategoryId = 1,
                AssetTypeId = ChairType,
                AssetSubTypeId = FoldableChair,
                DepartmentId = MusicRoomId,
                Currency = "KES",
                CurrentStatus = AssetStatus.InStore,
                IsActive = true,
                CreatedAt = now
            });

            var tagsBefore = h.Uow.Repository<Asset>().GetAll().Select(x => x.Id + "=" + x.AssetTag).OrderBy(x => x).ToList();
            var countBefore = tagsBefore.Count;
            Assert.AreEqual(60, h.Sequence.GetLastOrDefault("ENT-ART", -1));

            var departments = new DepartmentService(
                h.Uow,
                new NoOpDepartmentScopeService(),
                new FakeReferenceDataCache(),
                new FakeOrganizationScopeService(),
                new NoOpAuditWriter());

            var result = departments.SaveTagInitials(ArtRoomId, "ent-studio", callerCanEditDepartment: true);

            Assert.AreEqual("ENT-STUDIO", result.Normalized);
            Assert.AreEqual("ENT-STUDIO", h.Uow.Repository<Department>().GetById(ArtRoomId).AssetTagPrefix);

            var tagsAfterSave = h.Uow.Repository<Asset>().GetAll().Select(x => x.Id + "=" + x.AssetTag).OrderBy(x => x).ToList();
            Assert.AreEqual(countBefore, tagsAfterSave.Count, "existing asset count must not change");
            CollectionAssert.AreEqual(tagsBefore, tagsAfterSave, "existing AssetTag values must not change");
            Assert.AreEqual(60, h.Sequence.GetLastOrDefault("ENT-ART", -1), "old prefix AssetTagSequence row stays as is");
            Assert.AreEqual(61, h.Sequence.PeekNext(1, "ENT-ART"));
            Assert.AreEqual(3, h.Sequence.GetLastOrDefault("ENT-STUDIO", -1), "new prefix counter is not reset or overwritten on save");
            Assert.AreEqual("ENT-ART", history[ArtRoomId], "rename-batch history is not touched");

            var tree = h.Uow.Repository<Department>().GetAll().ToDictionary(x => x.Id);
            var resolution = AssetTagPrefixResolver.ResolveWithOptions(
                ArtRoomId,
                tree,
                new AssetTagPrefixResolver.Options
                {
                    UseRenameHistoryFallback = true,
                    RenameHistoryPrefixes = history
                });
            Assert.AreEqual("ENT-STUDIO", resolution.Prefix);
            Assert.AreEqual(AssetTagPrefixResolver.SourceRoomOverride, resolution.Source);

            var createdId = h.Service.Create(CreateModel(ArtRoomId));
            var created = h.Uow.Repository<Asset>().GetById(createdId);
            Assert.AreEqual("ENT-STUDIO-008", created.AssetTag);
            Assert.AreEqual(ArtRoomId, created.DepartmentId);

            var unchanged = h.Uow.Repository<Asset>().GetAll()
                .Where(x => x.Id != createdId)
                .Select(x => x.Id + "=" + x.AssetTag)
                .OrderBy(x => x)
                .ToList();
            CollectionAssert.AreEqual(tagsBefore, unchanged);
            Assert.IsFalse(h.Uow.Repository<Asset>().GetAll().Any(x => x.DepartmentId == ArtRoomId && x.Id == createdId && x.AssetTag.StartsWith("ENT-ART-", StringComparison.OrdinalIgnoreCase)));

            var secondId = h.Service.Create(CreateModel(ArtRoomId));
            Assert.AreEqual("ENT-STUDIO-009", h.Uow.Repository<Asset>().GetById(secondId).AssetTag);
            Assert.AreEqual(60, h.Sequence.GetLastOrDefault("ENT-ART", -1));
        }

        private sealed class Harness
        {
            public AssetService Service { get; set; }
            public FakeUnitOfWork Uow { get; set; }
            public FakeSequenceStore Sequence { get; set; }
        }

        private static Harness CreateHarness(string artPrefix = null, string musicPrefix = null, IDictionary<int, string> history = null, int seedEntArtCount = 0)
        {
            var uow = Seed(artPrefix, musicPrefix, seedEntArtCount);
            var sequence = new FakeSequenceStore(uow);
            if (seedEntArtCount > 0)
            {
                sequence.SetLastValue("ENT-ART", seedEntArtCount);
            }

            var rename = new FakeRenameStore(history);
            var service = new AssetService(
                uow,
                new NoOpAuditWriter(),
                new NoOpDepartmentScopeService(),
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
                new FakeOperationsQueryRepository(),
                new NoOpAuthorizationService(),
                sequence,
                rename);
            return new Harness { Service = service, Uow = uow, Sequence = sequence };
        }

        private static FakeUnitOfWork Seed(string artPrefix, string musicPrefix, int seedEntArtCount)
        {
            var uow = new FakeUnitOfWork();
            var now = DateTime.UtcNow;
            uow.Seed(new AssetCategory { Id = 1, OrganizationId = 1, Name = "Furniture", CreatedAt = now, IsActive = true });
            uow.Seed(new AssetType { Id = ChairType, OrganizationId = 1, Name = "Chair", AssetCategoryId = 1, CreatedAt = now, IsActive = true });
            uow.Seed(new AssetSubType { Id = FoldableChair, OrganizationId = 1, AssetTypeId = ChairType, Name = "Foldable chair", Brand = "Acme", Model = "FC-1", IsActive = true, CreatedAt = now });
            uow.Seed(new Department
            {
                Id = AcademicsId,
                Name = "Academics",
                OrganizationId = 1,
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative,
                CreatedAt = now
            });
            uow.Seed(Room(ArtRoomId, "Art room", "ARTROO", artPrefix));
            uow.Seed(Room(MusicRoomId, "Music Room", "MUSROO", musicPrefix));
            uow.Seed(new Asset
            {
                Id = SourceId,
                OrganizationId = 1,
                AssetTag = "ENT-ART-023",
                AssetName = "Foldable chair",
                CategoryId = 1,
                AssetTypeId = ChairType,
                AssetSubTypeId = FoldableChair,
                DepartmentId = ArtRoomId,
                Currency = "KES",
                AcquisitionCost = 100m,
                CurrentStatus = AssetStatus.InStore,
                Condition = AssetCondition.Fair,
                DepreciationMethod = DepreciationMethod.StraightLine,
                PurchaseDate = new DateTime(2025, 1, 1),
                CreatedAt = now,
                IsActive = true
            });
            for (var i = 1; i <= seedEntArtCount; i++)
            {
                if (i == 23)
                {
                    continue;
                }

                uow.Seed(new Asset
                {
                    Id = 1000 + i,
                    OrganizationId = 1,
                    AssetTag = AssetTagPrefixResolver.FormatTag("ENT-ART", i),
                    AssetName = "Existing art " + i,
                    CategoryId = 1,
                    AssetTypeId = ChairType,
                    AssetSubTypeId = FoldableChair,
                    DepartmentId = ArtRoomId,
                    Currency = "KES",
                    CurrentStatus = AssetStatus.InStore,
                    IsActive = true,
                    CreatedAt = now
                });
            }

            return uow;
        }

        private static Department Room(int id, string name, string code, string prefix)
        {
            return new Department
            {
                Id = id,
                Name = name,
                Code = code,
                AssetTagPrefix = prefix,
                ParentDepartmentId = AcademicsId,
                OrganizationId = 1,
                IsActive = true,
                DepartmentKind = DepartmentKind.Room,
                CreatedAt = DateTime.UtcNow
            };
        }

        private static IDictionary<int, Department> Tree(string artPrefix = null, string parentPrefix = null)
        {
            var academics = new Department
            {
                Id = AcademicsId,
                Name = "Academics",
                OrganizationId = 1,
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative,
                AssetTagPrefix = parentPrefix
            };
            var art = new Department
            {
                Id = ArtRoomId,
                Name = "Art room",
                Code = "ARTROO",
                AssetTagPrefix = artPrefix,
                ParentDepartmentId = AcademicsId,
                OrganizationId = 1,
                IsActive = true,
                DepartmentKind = DepartmentKind.Room
            };
            return new Dictionary<int, Department> { { AcademicsId, academics }, { ArtRoomId, art } };
        }

        private static IDictionary<int, string> History(int roomId, string prefix)
        {
            return new Dictionary<int, string> { { roomId, prefix } };
        }

        private static AssetCreateVm CreateModel(int departmentId)
        {
            return new AssetCreateVm
            {
                AssetName = "New chair",
                AssetTag = null,
                CategoryId = 1,
                AssetTypeId = ChairType,
                AssetSubTypeId = FoldableChair,
                DepartmentId = departmentId,
                PurchaseDate = new DateTime(2026, 11, 16),
                AcquisitionCost = 100m,
                Currency = "KES",
                CurrentStatus = AssetStatus.InStore,
                Condition = AssetCondition.New,
                CanManageDepreciationSettings = true
            };
        }

        private static CreateSimilarVm SimilarModel(AssetService service, int departmentId)
        {
            var model = service.GetCreateSimilarForm(SourceId);
            model.CanManageDepreciationSettings = true;
            model.Currency = "KES";
            model.Quantity = 1;
            model.Rows = new List<CreateSimilarRowVm>
            {
                new CreateSimilarRowVm { DepartmentId = departmentId, PurchaseDate = new DateTime(2026, 11, 16), AcquisitionCost = 100m }
            };
            return model;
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

        private sealed class FakeSequenceStore : IAssetTagSequenceStore
        {
            private readonly FakeUnitOfWork _uow;
            private readonly Dictionary<string, int> _last = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            public FakeSequenceStore(FakeUnitOfWork uow)
            {
                _uow = uow;
            }

            public void SetLastValue(string prefix, int lastValue)
            {
                _last[prefix] = lastValue;
            }

            public int GetLastOrDefault(string prefix, int defaultValue)
            {
                int last;
                if (_last.TryGetValue(prefix, out last))
                {
                    return last;
                }

                return defaultValue;
            }

            public int AllocateNext(int organizationId, string prefix)
            {
                var next = PeekNext(organizationId, prefix);
                _last[prefix] = next;
                return next;
            }

            public int PeekNext(int organizationId, string prefix)
            {
                int last;
                var fromCounter = _last.TryGetValue(prefix, out last) ? last + 1 : 1;
                var fromUsed = AssetTagHelper.GetNextSequence(_uow.Repository<Asset>().Query(), prefix + "-");
                return Math.Max(fromCounter, fromUsed);
            }
        }

        private sealed class FakeRenameStore : IAssetTagRenameStore
        {
            private readonly IDictionary<int, string> _history;

            public FakeRenameStore(IDictionary<int, string> history)
            {
                _history = history ?? new Dictionary<int, string>();
            }

            public IDictionary<int, string> GetLatestAppliedRoomPrefixes(int organizationId)
            {
                return _history;
            }

            public IList<AssetTagRenameCandidate> GetCandidates(int organizationId, ICollection<int> departmentIds, bool includeUnassigned)
            {
                return new List<AssetTagRenameCandidate>();
            }

            public ISet<string> GetTakenTags(int organizationId, string prefix)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            public int PeekNext(int organizationId, string prefix)
            {
                return 1;
            }

            public AssetTagRenameOutcome Apply(int organizationId, string actorUserId, int? scopeDepartmentId, string scopeLabel, IList<AssetTagRenamePlanItem> items)
            {
                return new AssetTagRenameOutcome { Success = false, Message = "not used in these tests" };
            }

            public AssetTagRenameOutcome Undo(int organizationId, int batchId, string actorUserId)
            {
                return new AssetTagRenameOutcome { Success = false };
            }

            public IList<AssetTagRenameBatchInfo> GetBatches(int organizationId, int take)
            {
                return new List<AssetTagRenameBatchInfo>();
            }

            public IList<AssetTagRenamePlanItem> GetBatchItems(int organizationId, int batchId)
            {
                return new List<AssetTagRenamePlanItem>();
            }

            public bool AliasExists(int organizationId, string tag)
            {
                return false;
            }
        }
    }
}
