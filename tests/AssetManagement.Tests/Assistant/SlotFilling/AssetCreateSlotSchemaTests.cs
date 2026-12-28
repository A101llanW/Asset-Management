using System;
using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.SlotFilling;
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
    }
}