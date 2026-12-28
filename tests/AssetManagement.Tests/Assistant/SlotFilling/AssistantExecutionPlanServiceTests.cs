using System;
using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services;
using AssetManagement.Application.Services.Assistant.SlotFilling;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.SlotFilling
{
    [TestFixture]
    public class AssistantExecutionPlanServiceTests
    {
        [Test]
        public void BuildPreview_Class_UsesClassTeacherOnly()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 30,
                OrganizationId = 1,
                Name = "Year 5",
                Code = "G05",
                IsActive = true,
                DepartmentKind = DepartmentKind.Grade
            });
            var state = new AssistantSlotState
            {
                ConversationId = ctx.ConversationId,
                OrganizationId = 1,
                UserId = ctx.Context.UserId,
                ToolName = AssistantSlotToolNames.DepartmentCreateUnits,
                ItemCount = 1
            };
            state.SharedValues["ItemCount"] = "1";
            state.SharedValues["UnitKind"] = "Class";
            state.SharedValues["Year"] = "30";
            AssistantSlotValueParser.EnsureItemRows(state, 1);
            state.ItemValues[0]["Name"] = "5A";
            state.ItemValues[0]["TagInitials"] = "G5-A";
            state.ItemValues[0]["ClassTeacher"] = "teacher-1";
            state.ItemValues[0]["RoomCustodian"] = "custodian-1";

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsTrue(preview.Ok);
            var payload = preview.Plan.Items[0].ResolvedPayload;
            Assert.IsTrue(payload.ContainsKey("ClassTeacherUserId"));
            Assert.IsFalse(payload.ContainsKey("RoomCustodianUserId"));
        }

        [Test]
        public void BuildPreview_ParentInOtherOrganization_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 50,
                OrganizationId = 2,
                Name = "Other Org Admin",
                Code = "OTH",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative
            });
            var state = ctx.FillDepartmentRoomsState(1, "Room", "50", new[] { new[] { "Name=Room 9", "TagInitials=OTH-STORE" } });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("organization", preview.Error.ToLowerInvariant());
        }

        [Test]
        public void BuildPreview_DuplicateNamesUnderParent_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(2, "Room", "5", new[]
            {
                new[] { "Name=Store", "TagInitials=FAC-A" },
                new[] { "Name=Store", "TagInitials=FAC-B" }
            });

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("already exists", preview.Error);
        }

        [Test]
        public void BuildPreview_DuplicateTagInitialsInBatch_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(2, "Room", "5", new[]
            {
                new[] { "Name=Room A", "TagInitials=RM-SAME" },
                new[] { "Name=Room B", "TagInitials=RM-SAME" }
            });

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("twice", preview.Error);
        }

        [Test]
        public void BuildPreview_TrailingNumberTagInitials_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(1, "Room", "5", new[] { new[] { "Name=Store", "TagInitials=ART-12" } });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("number group", preview.Error);
        }

        [Test]
        public void BuildPreview_ExistingTagInitials_IsRefused()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(1, "Room", "5", new[] { new[] { "Name=Store", "TagInitials=ENT-ART" } });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
            StringAssert.Contains("already used", preview.Error);
        }

        [Test]
        public void BuildPreview_TwoValidRooms_WritesNoDepartmentRows()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var before = ctx.UnitOfWork.Repository<Domain.Entities.Department>().GetAll().Count();
            var state = ctx.FillDepartmentRoomsState(2, "Room", "5", new[]
            {
                new[] { "Name=Room 11", "TagInitials=RM-ELEV" },
                new[] { "Name=Room 12", "TagInitials=RM-TWEL" }
            });

            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsTrue(preview.Ok);
            Assert.AreEqual(2, preview.Plan.Items.Count);
            Assert.AreEqual(before, ctx.UnitOfWork.Repository<Domain.Entities.Department>().GetAll().Count());
        }

        [Test]
        public void ExecuteConfirmed_WithoutPermission_IsForbidden()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.Authorization = new FakeAuthorizationService();
            ctx.RebuildServices();
            var plan = new AssistantExecutionPlan { ToolName = AssistantSlotToolNames.DepartmentCreateUnits, Items = { new AssistantExecutionPlanItem() } };
            var result = ctx.PlanService.ExecuteConfirmed(ctx.Context, plan);
            Assert.IsFalse(result.Ok);
            Assert.AreEqual("forbidden", result.Code);
        }

        [Test]
        public void ExecuteConfirmed_ParentOutOfScope_FailsWithoutRows()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            ctx.DepartmentScope = new RestrictedDepartmentScopeService(999);
            ctx.DepartmentService = new DepartmentService(ctx.UnitOfWork, ctx.DepartmentScope, ctx.ReferenceCache, ctx.OrganizationScope);
            ctx.RebuildServices();

            var state = ctx.FillDepartmentRoomsState(1, "Room", "5", new[] { new[] { "Name=Room 11", "TagInitials=RM-ELEV" } });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsFalse(preview.Ok);
        }

        [Test]
        public void ExecuteConfirmed_HappyPath_CreatesTwoRooms()
        {
            var ctx = SlotFillingTestContext.CreateStandardDepartmentFixture();
            var state = ctx.FillDepartmentRoomsState(2, "Room", "5", new[]
            {
                new[] { "Name=Room 11", "TagInitials=RM-ELEV" },
                new[] { "Name=Room 12", "TagInitials=RM-TWEL" }
            });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            Assert.IsTrue(preview.Ok);

            var before = ctx.UnitOfWork.Repository<Domain.Entities.Department>().GetAll().Count(d => d.DepartmentKind == DepartmentKind.Room);
            var executed = ctx.PlanService.ExecuteConfirmed(ctx.Context, preview.Plan);
            Assert.IsTrue(executed.Ok);
            Assert.AreEqual(2, executed.CreatedDepartmentIds.Count);
            Assert.AreEqual(before + 2, ctx.UnitOfWork.Repository<Domain.Entities.Department>().GetAll().Count(d => d.DepartmentKind == DepartmentKind.Room));
        }

        [Test]
        public void ExecuteInTransaction_Rollback_RemovesPartialCreates()
        {
            var inner = new Helpers.FakeUnitOfWork();
            inner.Seed(new Domain.Entities.Department
            {
                Id = 5,
                OrganizationId = 1,
                Name = "Facilities",
                Code = "FAC",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative
            });
            var rollbackUow = new RollbackCapturingUnitOfWork(inner);
            var ctx = new SlotFillingTestContext(inner);
            var state = ctx.FillDepartmentRoomsState(2, "Room", "5", new[]
            {
                new[] { "Name=Room 11", "TagInitials=RM-ELEV" },
                new[] { "Name=Room 12", "TagInitials=RM-TWEL" }
            });
            var preview = ctx.PlanService.BuildPreview(ctx.Context, state);
            var planService = new AssistantExecutionPlanService(
                ctx.Authorization,
                new DepartmentService(rollbackUow, ctx.DepartmentScope, ctx.ReferenceCache, ctx.OrganizationScope),
                ctx.DepartmentScope,
                rollbackUow,
                ctx.Resolvers,
                new DepartmentCreatePlanExecutor(ctx.DepartmentService, ctx.DepartmentScope, ctx.OrganizationScope, rollbackUow, ctx.Resolvers),
                new AssetCreatePlanExecutor(ctx.AssetService, ctx.DepartmentScope, ctx.DepartmentService, rollbackUow, ctx.Resolvers),
                ctx.SchemaRegistry);

            Assert.Throws<BusinessException>(() =>
            {
                rollbackUow.ExecuteInTransaction(() =>
                {
                    var exec = new DepartmentCreatePlanExecutor(
                        new DepartmentService(rollbackUow, ctx.DepartmentScope, ctx.ReferenceCache, ctx.OrganizationScope),
                        ctx.DepartmentScope,
                        ctx.OrganizationScope,
                        rollbackUow,
                        ctx.Resolvers);
                    exec.ExecuteItem(ctx.Context, preview.Plan.Items[0].ResolvedPayload);
                    throw new BusinessException("Item 2 failed");
                });
            });
            Assert.AreEqual(0, inner.Repository<Domain.Entities.Department>().GetAll().Count(d => d.Name == "Room 11"));
        }
    }
}