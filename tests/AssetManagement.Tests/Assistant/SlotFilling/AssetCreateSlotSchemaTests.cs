using System;
using System.Linq;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Services;
using AssetManagement.Application.Services.Assistant.SlotFilling;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.SlotFilling
{
    [TestFixture]
    public class AssetCreateSlotSchemaTests
    {
        [Test]
        public void BuildPreview_RequiresExplicitAssetTag()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 20,
                OrganizationId = 1,
                Name = "Lab 1",
                Code = "LAB1",
                IsActive = true,
                DepartmentKind = DepartmentKind.Room,
                AssetTagPrefix = "LAB1"
            });
            ctx.ReferenceCache = new Helpers.FakeReferenceDataCache();
            var state = new AssistantSlotState
            {
                ToolName = AssistantSlotToolNames.AssetCreate,
                ConversationId = ctx.ConversationId,
                OrganizationId = 1,
                UserId = ctx.Context.UserId
            };
            state.SharedValues["ItemCount"] = "1";
            state.SharedValues["AssetName"] = "Laptop";
            state.SharedValues["Category"] = "1";
            state.SharedValues["AssetType"] = "1";
            state.SharedValues["Department"] = "20";

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("tag", preview.Error.ToLowerInvariant());
        }

        [Test]
        public void SlotFillingSource_NeverReferencesAllocateNext()
        {
            var dir = System.IO.Directory.GetCurrentDirectory();
            var root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "AssetManagement.Application", "Services", "Assistant", "SlotFilling"));
            if (!System.IO.Directory.Exists(root))
            {
                root = "/workspace/src/AssetManagement.Application/Services/Assistant/SlotFilling";
            }

            var files = System.IO.Directory.GetFiles(root, "*.cs");
            foreach (var file in files)
            {
                var text = System.IO.File.ReadAllText(file);
                Assert.IsFalse(text.Contains("AllocateNext"), file + " must not call AllocateNext");
            }
        }

        [Test]
        public void BuildPreview_AssetSubTypeRequired_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            SeedAssetDepartment(ctx);
            var state = MinimalAssetState(ctx);
            state.SharedValues["AssetTag"] = "TAG-NEW";
            state.SharedValues["PurchaseDate"] = "2026-01-01";
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("sub-type", preview.Error.ToLowerInvariant());
        }

        [Test]
        public void BuildPreview_CategoryTypeMismatch_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.ReferenceCache = new CategoryTypeMismatchReferenceCache();
            ctx.DepartmentService = new DepartmentService(
                ctx.UnitOfWork,
                ctx.DepartmentScope,
                ctx.ReferenceCache,
                ctx.OrganizationScope);
            ctx.RebuildServices();
            SeedAssetDepartment(ctx);
            ctx.UnitOfWork.Seed(new AssetSubType
            {
                Id = 1,
                OrganizationId = 1,
                AssetTypeId = 1,
                Name = "Laptop Pro",
                IsActive = true
            });
            var state = MinimalAssetState(ctx);
            state.SharedValues["AssetTag"] = "TAG-NEW";
            state.SharedValues["AssetSubType"] = "1";
            state.SharedValues["PurchaseDate"] = "2026-01-01";
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("category", preview.Error.ToLowerInvariant());
        }

        [Test]
        public void BuildPreview_DuplicateAssetTag_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.UnitOfWork.Seed(new Asset
            {
                Id = 1,
                OrganizationId = 1,
                AssetName = "Existing",
                AssetTag = "TAG-USED",
                IsActive = true,
                CurrentStatus = AssetStatus.Assigned,
                CategoryId = 1,
                AssetTypeId = 1
            });
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 20,
                OrganizationId = 1,
                Name = "Lab 1",
                Code = "LAB1",
                IsActive = true,
                DepartmentKind = DepartmentKind.Room,
                AssetTagPrefix = "LAB1"
            });

            var state = new AssistantSlotState
            {
                ToolName = AssistantSlotToolNames.AssetCreate,
                ConversationId = ctx.ConversationId,
                OrganizationId = 1,
                UserId = ctx.Context.UserId
            };
            state.SharedValues["ItemCount"] = "1";
            state.SharedValues["AssetName"] = "Laptop";
            state.SharedValues["AssetTag"] = "TAG-USED";
            state.SharedValues["Category"] = "1";
            state.SharedValues["AssetType"] = "1";
            state.SharedValues["Department"] = "20";
            state.SharedValues["PurchaseDate"] = "2026-01-01";

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
        }

        private static void SeedAssetDepartment(SlotFillingTestContext ctx)
        {
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 20,
                OrganizationId = 1,
                Name = "Lab 1",
                Code = "LAB1",
                IsActive = true,
                DepartmentKind = DepartmentKind.Room,
                AssetTagPrefix = "LAB1"
            });
        }

        private static AssistantSlotState MinimalAssetState(SlotFillingTestContext ctx)
        {
            var state = new AssistantSlotState
            {
                ToolName = AssistantSlotToolNames.AssetCreate,
                ConversationId = ctx.ConversationId,
                OrganizationId = 1,
                UserId = ctx.Context.UserId
            };
            state.SharedValues["ItemCount"] = "1";
            state.SharedValues["AssetName"] = "Laptop";
            state.SharedValues["Category"] = "1";
            state.SharedValues["AssetType"] = "1";
            state.SharedValues["Department"] = "20";
            return state;
        }

        private sealed class CategoryTypeMismatchReferenceCache : IReferenceDataCache
        {
            public IList<CategoryLookupVm> GetCategories(int organizationId, bool activeOnly = true)
            {
                return new List<CategoryLookupVm> { new CategoryLookupVm { Id = 1, Name = "IT", IsActive = true } };
            }

            public IList<AssetTypeLookupVm> GetAssetTypes(int organizationId, bool activeOnly = true)
            {
                return new List<AssetTypeLookupVm> { new AssetTypeLookupVm { Id = 1, Name = "Laptop", AssetCategoryId = 2, IsActive = true } };
            }

            public IList<DepartmentVm> GetDepartments(int organizationId, bool activeOnly = true) => new List<DepartmentVm>();

            public IList<RoleVm> GetRoles(int organizationId) => new List<RoleVm>();

            public IDictionary<string, string> GetSettings(int organizationId) => new Dictionary<string, string>();

            public IList<UserVm> GetUsersForDropdown(int organizationId, int? departmentId = null) => new List<UserVm>();

            public IList<UserVm> GetUsersByIds(int organizationId, IEnumerable<string> userIds) => new List<UserVm>();

            public IList<SupplierVm> GetSuppliers(int organizationId, bool activeOnly = true) => new List<SupplierVm>();

            public void InvalidateDepartments(int organizationId) { }

            public void InvalidateRoles(int organizationId) { }

            public void InvalidateSettings(int organizationId) { }

            public void InvalidateUsers(int organizationId) { }

            public void InvalidateCategories(int organizationId) { }
        }
    }
}