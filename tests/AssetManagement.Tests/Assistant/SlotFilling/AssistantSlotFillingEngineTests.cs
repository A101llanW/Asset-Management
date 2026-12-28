using System;
using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.SlotFilling
{
    [TestFixture]
    public class AssistantSlotFillingEngineTests
    {
        [Test]
        public void Advance_TwoRoomsRoom11_AsksUnitKindFirst()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var result = ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "I want to create two rooms, room 11", null);

            Assert.IsTrue(result.Ok);
            Assert.AreEqual("slots_required", result.Code);
            StringAssert.Contains("staff", result.Question.ToLowerInvariant());

            var state = ctx.Engine.GetState(ctx.Context, ctx.ConversationId);
            Assert.AreEqual(2, state.ItemCount);
            Assert.AreEqual("Room 11", state.ItemValues[0]["Name"]);
        }

        [Test]
        public void Advance_TeacherRoom_DoesNotReaskKind()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "I want to create two rooms, room 11", null);
            var result = ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "teacher room", null);

            Assert.IsTrue(result.Ok);
            Assert.AreEqual("slots_required", result.Code);
            Assert.AreEqual("Room", ctx.Engine.GetState(ctx.Context, ctx.ConversationId).SharedValues["UnitKind"]);
        }

        [Test]
        public void Advance_Room12_FillsSecondNameWithoutReaskingFirst()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "I want to create two rooms, room 11", null);
            ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "teacher room", null);
            var result = ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "room 12", null);

            var state = ctx.Engine.GetState(ctx.Context, ctx.ConversationId);
            Assert.AreEqual("Room 11", state.ItemValues[0]["Name"]);
            Assert.AreEqual("Room 12", state.ItemValues[1]["Name"]);
        }

        [Test]
        public void Advance_AmbiguousParent_ListsCandidatesWithoutStoringId()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(1, "Room", null);
            state.ItemValues[0]["Name"] = "Store";
            state.ItemValues[0]["TagInitials"] = "FAC-STORE";
            state.SharedValues["UnitKind"] = "Room";
            state.SharedValues["ParentDepartmentText"] = "Facilities";
            ctx.Store.Save(state);

            var result = ctx.Engine.Advance(ctx.Context, ctx.ConversationId, string.Empty, null);

            Assert.AreEqual("slots_required", result.Code);
            var loaded = ctx.Engine.GetState(ctx.Context, ctx.ConversationId);
            string parentId;
            Assert.IsFalse(loaded.SharedValues.TryGetValue("ParentDepartment", out parentId));
            Assert.GreaterOrEqual(loaded.PendingCandidates.Count, 2);
        }

        [Test]
        public void Advance_Cancel_DeletesState()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "create two rooms", null);
            ctx.Engine.Cancel(ctx.Context, ctx.ConversationId);
            Assert.IsNull(ctx.Engine.GetState(ctx.Context, ctx.ConversationId));
        }

        [Test]
        public void Advance_ElevenItems_IsInvalid()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var result = ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "create eleven rooms", null);
            Assert.IsFalse(result.Ok);
            StringAssert.Contains("10", result.Summary);
        }

        [Test]
        public void Advance_OtherUserCannotSeeState()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.Engine.Advance(ctx.Context, ctx.ConversationId, "create two rooms, room 11", null);
            var other = new AssistantExecutionContext { OrganizationId = 1, UserId = "user-b" };
            Assert.IsNull(ctx.Engine.GetState(other, ctx.ConversationId));
        }
    }
}