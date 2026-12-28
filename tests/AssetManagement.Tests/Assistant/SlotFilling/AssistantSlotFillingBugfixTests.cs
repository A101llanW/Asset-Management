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
    public class AssistantSlotFillingBugfixTests
    {
        [Test]
        public void ApplyUserText_PendingItemCount_StoresBareNumericAnswer()
        {
            var state = new AssistantSlotState
            {
                ToolName = AssistantSlotToolNames.DepartmentCreateUnits,
                PendingSlotName = "ItemCount"
            };

            AssistantSlotValueParser.ApplyUserText(state, "2");

            Assert.AreEqual(2, state.ItemCount);
            Assert.AreEqual("2", state.SharedValues["ItemCount"]);
            Assert.IsNull(state.PendingSlotName);
        }

        [Test]
        public void ApplyUserText_PendingRoomName_StoresPlainName()
        {
            var state = new AssistantSlotState
            {
                ToolName = AssistantSlotToolNames.DepartmentCreateUnits,
                ItemCount = 1,
                PendingSlotName = "Item:0:Name"
            };
            AssistantSlotValueParser.EnsureItemRows(state, 1);

            AssistantSlotValueParser.ApplyUserText(state, "Science Lab");

            Assert.AreEqual("Science Lab", state.ItemValues[0]["Name"]);
            Assert.IsNull(state.PendingSlotName);
        }

        [Test]
        public void Advance_LookupZeroMatch_DoesNotAutoSelectParent()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = new AssistantSlotState
            {
                ConversationId = ctx.ConversationId,
                OrganizationId = 1,
                UserId = ctx.Context.UserId,
                ToolName = AssistantSlotToolNames.DepartmentCreateUnits,
                ItemCount = 1,
                PendingSlotName = "ParentDepartment"
            };
            state.SharedValues["ItemCount"] = "1";
            state.SharedValues["UnitKind"] = "Room";
            state.SharedValues["IndependentRoom"] = "false";
            state.SharedValues["ParentDepartmentText"] = "ZZZ-NO-MATCH-999";
            ctx.Store.Save(state);

            ctx.Engine.Advance(ctx.Context, ctx.ConversationId, string.Empty, null);

            var loaded = ctx.Engine.GetState(ctx.Context, ctx.ConversationId);
            string parentId;
            Assert.IsFalse(loaded.SharedValues.TryGetValue("ParentDepartment", out parentId));
            Assert.AreEqual("ParentDepartment", loaded.PendingSlotName);
        }

        [Test]
        public void ExecuteConfirmed_DoubleConfirm_IsRejected()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(1, "Room", "5", new[] { new[] { "Name=Room 9", "TagInitials=RM-NINE" } });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsTrue(preview.Ok);

            var first = ctx.PlanService.ExecuteConfirmed(ctx.Context, preview.Plan);
            Assert.IsTrue(first.Ok);

            var second = ctx.PlanService.ExecuteConfirmed(ctx.Context, preview.Plan);
            Assert.IsFalse(second.Ok);
            StringAssert.Contains("already applied", second.Summary.ToLowerInvariant());
        }

        [Test]
        public void BuildPreview_StandaloneRoom_DeptScopedUser_IsRefused()
        {
            var inner = new Helpers.FakeUnitOfWork();
            inner.Seed(new Department
            {
                Id = 5,
                OrganizationId = 1,
                Name = "Facilities",
                Code = "FAC",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative
            });
            var ctx = new SlotFillingTestContext(inner, new RestrictedDepartmentScopeService(5));
            var state = ctx.FillDepartmentRoomsState(1, "Room", null, new[] { new[] { "Name=Store", "TagInitials=STD-STORE", "Code=STORE" } });
            state.SharedValues["IndependentRoom"] = "true";

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("standalone", preview.Error.ToLowerInvariant());
        }

        [Test]
        public void BuildPreview_SectionId_IsCarriedInPayload()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.UnitOfWork.Seed(new OrganizationSection
            {
                Id = 7,
                OrganizationId = 1,
                Name = "Prep",
                Code = "PREP",
                IsActive = true
            });
            var state = ctx.FillDepartmentRoomsState(1, "Room", "5", new[] { new[] { "Name=Room 9", "TagInitials=RM-NINE" } });
            state.SharedValues["Section"] = "7";

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsTrue(preview.Ok);
            Assert.AreEqual("7", preview.Plan.Items[0].ResolvedPayload["SectionId"]);
        }

        [Test]
        public void ExecuteConfirmed_UsesRevalidatedPayload_NotTamperedPlanItem()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(1, "Room", "5", new[] { new[] { "Name=Room 9", "TagInitials=RM-NINE" } });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsTrue(preview.Ok);

            preview.Plan.Items[0].ResolvedPayload["Name"] = "TAMPERED";
            var executed = ctx.PlanService.ExecuteConfirmed(ctx.Context, preview.Plan);
            Assert.IsTrue(executed.Ok, executed.Summary);

            var created = ctx.UnitOfWork.Repository<Department>().GetAll()
                .FirstOrDefault(d => d.DepartmentKind == DepartmentKind.Room && d.Name == "Room 9");
            Assert.IsNotNull(created);
        }
    }
}