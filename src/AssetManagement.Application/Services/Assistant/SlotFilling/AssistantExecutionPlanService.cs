using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class AssistantExecutionPlanService : IAssistantExecutionPlanService
    {
        public const string FailurePolicyRollback = "Rollback";

        private readonly IAuthorizationService _authorizationService;
        private readonly IDepartmentService _departmentService;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SlotLookupResolvers _resolvers;
        private readonly DepartmentCreatePlanExecutor _departmentExecutor;
        private readonly AssetCreatePlanExecutor _assetExecutor;
        private readonly ToolSlotSchemaRegistry _schemaRegistry;
        private readonly IAssistantPendingActionService _pendingActionService;

        public AssistantExecutionPlanService(
            IAuthorizationService authorizationService,
            IDepartmentService departmentService,
            IDepartmentScopeService departmentScope,
            IUnitOfWork unitOfWork,
            SlotLookupResolvers resolvers,
            DepartmentCreatePlanExecutor departmentExecutor,
            AssetCreatePlanExecutor assetExecutor,
            ToolSlotSchemaRegistry schemaRegistry,
            IAssistantPendingActionService pendingActionService = null)
        {
            _authorizationService = authorizationService;
            _departmentService = departmentService;
            _departmentScope = departmentScope;
            _unitOfWork = unitOfWork;
            _resolvers = resolvers;
            _departmentExecutor = departmentExecutor;
            _assetExecutor = assetExecutor;
            _schemaRegistry = schemaRegistry;
            _pendingActionService = pendingActionService ?? new InMemoryAssistantPendingActionService();
        }

        public AssistantPlanPreviewResult BuildPreview(AssistantExecutionContext context, AssistantSlotState state)
        {
            if (context == null || context.OrganizationId <= 0 || string.IsNullOrWhiteSpace(context.UserId))
            {
                return AssistantPlanPreviewResult.Fail("forbidden", "Company context is required.");
            }

            var schema = _schemaRegistry.Get(state == null ? null : state.ToolName);
            if (schema == null)
            {
                return AssistantPlanPreviewResult.Fail("invalid", "Unknown tool.");
            }

            if (!HasPermission(context, schema.RequiredPermission))
            {
                return AssistantPlanPreviewResult.Fail("forbidden", "You do not have permission for this action.");
            }

            IList<AssistantExecutionPlanItem> items;
            string error;
            if (!TryBuildResolvedItems(context, state, schema, out items, out error))
            {
                return AssistantPlanPreviewResult.Fail("invalid", error);
            }

            var plan = new AssistantExecutionPlan
            {
                PlanId = Guid.NewGuid(),
                ToolName = schema.ToolName,
                Title = schema.ToolName == AssistantSlotToolNames.DepartmentCreateUnits
                    ? "Create departments"
                    : "Create asset",
                FailurePolicy = FailurePolicyRollback,
                Items = items
            };

            foreach (var item in plan.Items)
            {
                item.IdempotencyKey = plan.PlanId.ToString("D") + ":" + item.Index.ToString(CultureInfo.InvariantCulture);
                plan.PreviewLines.Add(item.PreviewLine);
            }

            _pendingActionService.RegisterExecutionPlan(context, plan);

            return AssistantPlanPreviewResult.Success(plan);
        }

        public AssistantPlanExecuteResult ExecuteConfirmed(AssistantExecutionContext context, AssistantExecutionPlan plan)
        {
            if (context == null || plan == null)
            {
                return new AssistantPlanExecuteResult { Ok = false, Code = "invalid", Summary = "Plan is required." };
            }

            var schema = _schemaRegistry.Get(plan.ToolName);
            if (schema == null || !HasPermission(context, schema.RequiredPermission))
            {
                return new AssistantPlanExecuteResult { Ok = false, Code = "forbidden", Summary = "Permission denied." };
            }

            if (_pendingActionService.IsExecutionConsumed(context, plan))
            {
                return new AssistantPlanExecuteResult
                {
                    Ok = false,
                    Code = "invalid",
                    Summary = "This confirmation was already applied."
                };
            }

            var registeredPlan = _pendingActionService.GetRegisteredExecutionPlan(context, plan.PlanId);
            if (registeredPlan == null)
            {
                return new AssistantPlanExecuteResult { Ok = false, Code = "invalid", Summary = "Plan was not found or has expired." };
            }

            if (registeredPlan.Items == null || plan.Items == null || registeredPlan.Items.Count != plan.Items.Count)
            {
                return new AssistantPlanExecuteResult { Ok = false, Code = "invalid", Summary = "Plan item count does not match the confirmed batch." };
            }

            var dryState = RebuildStateFromPlan(registeredPlan);
            IList<AssistantExecutionPlanItem> items;
            string error;
            if (!TryBuildResolvedItems(context, dryState, schema, out items, out error))
            {
                return new AssistantPlanExecuteResult { Ok = false, Code = "invalid", Summary = error };
            }

            if (registeredPlan.Items.Count != items.Count)
            {
                return new AssistantPlanExecuteResult
                {
                    Ok = false,
                    Code = "invalid",
                    Summary = "Plan item count does not match the confirmed batch."
                };
            }

            for (var i = 0; i < items.Count; i++)
            {
                var expected = registeredPlan.Items.FirstOrDefault(x => x.Index == items[i].Index);
                var client = plan.Items.FirstOrDefault(x => x.Index == items[i].Index);
                if (expected == null
                    || client == null
                    || !string.Equals(expected.IdempotencyKey, items[i].IdempotencyKey, StringComparison.Ordinal)
                    || !string.Equals(client.IdempotencyKey, items[i].IdempotencyKey, StringComparison.Ordinal))
                {
                    return new AssistantPlanExecuteResult
                    {
                        Ok = false,
                        Code = "invalid",
                        Summary = "Plan items no longer match the latest preview."
                    };
                }
            }

            if (!_pendingActionService.TryConsumeExecution(context, plan, out error))
            {
                return new AssistantPlanExecuteResult { Ok = false, Code = "invalid", Summary = error };
            }

            var result = new AssistantPlanExecuteResult { Ok = true, Code = "ok" };
            try
            {
                _unitOfWork.ExecuteInTransaction(() =>
                {
                    foreach (var item in items.OrderBy(x => x.Index))
                    {
                        if (plan.ToolName == AssistantSlotToolNames.DepartmentCreateUnits)
                        {
                            var id = _departmentExecutor.ExecuteItem(context, item.ResolvedPayload);
                            result.CreatedDepartmentIds.Add(id);
                        }
                        else if (plan.ToolName == AssistantSlotToolNames.AssetCreate)
                        {
                            var id = _assetExecutor.ExecuteItem(context, item.ResolvedPayload);
                            result.CreatedAssetIds.Add(id);
                        }
                    }
                });
            }
            catch (BusinessException ex)
            {
                return new AssistantPlanExecuteResult { Ok = false, Code = "failed", Summary = ex.Message };
            }

            result.Summary = "Completed " + plan.Items.Count + " item(s).";
            return result;
        }

        private bool TryBuildResolvedItems(
            AssistantExecutionContext context,
            AssistantSlotState state,
            ToolSlotSchema schema,
            out IList<AssistantExecutionPlanItem> items,
            out string error)
        {
            items = new List<AssistantExecutionPlanItem>();
            error = null;

            if (state == null)
            {
                error = "Slot state is missing.";
                return false;
            }

            int itemCount;
            if (!int.TryParse(GetShared(state, "ItemCount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out itemCount)
                || itemCount < 1
                || itemCount > schema.MaxItems)
            {
                error = "Item count must be between 1 and " + schema.MaxItems + ".";
                return false;
            }

            var usedInitials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedGeneratedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var allDepartments = _departmentService.GetAll().ToList();
            var entities = _unitOfWork.Repository<Department>().GetAll().ToList();

            for (var index = 0; index < itemCount; index++)
            {
                IDictionary<string, string> payload;
                string line;
                if (!TryResolveDepartmentOrAssetPayload(context, state, schema, index, allDepartments, entities, usedInitials, usedGeneratedCodes, out payload, out line, out error))
                {
                    return false;
                }

                items.Add(new AssistantExecutionPlanItem
                {
                    Index = index,
                    ToolName = schema.ToolName,
                    IdempotencyKey = state.ConversationId.ToString("D") + ":" + index.ToString(CultureInfo.InvariantCulture),
                    ResolvedPayload = payload,
                    PreviewLine = line
                });
            }

            return true;
        }

        private bool TryResolveDepartmentOrAssetPayload(
            AssistantExecutionContext context,
            AssistantSlotState state,
            ToolSlotSchema schema,
            int index,
            IList<DepartmentVm> allDepartments,
            IList<Department> entities,
            HashSet<string> usedInitials,
            HashSet<string> usedGeneratedCodes,
            out IDictionary<string, string> payload,
            out string previewLine,
            out string error)
        {
            payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            previewLine = null;
            error = null;

            if (schema.ToolName == AssistantSlotToolNames.AssetCreate)
            {
                return TryResolveAssetPayload(context, state, payload, out previewLine, out error);
            }

            return TryResolveDepartmentPayload(context, state, index, allDepartments, entities, usedInitials, usedGeneratedCodes, payload, out previewLine, out error);
        }

        private bool TryResolveDepartmentPayload(
            AssistantExecutionContext context,
            AssistantSlotState state,
            int index,
            IList<DepartmentVm> allDepartments,
            IList<Department> entities,
            HashSet<string> usedInitials,
            HashSet<string> usedGeneratedCodes,
            IDictionary<string, string> payload,
            out string previewLine,
            out string error)
        {
            previewLine = null;
            error = null;

            var unitKind = GetShared(state, "UnitKind");
            if (string.IsNullOrWhiteSpace(unitKind))
            {
                error = "Unit kind is required.";
                return false;
            }

            payload["UnitKind"] = unitKind;
            var name = GetItem(state, index, "Name");
            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Name is required for item " + (index + 1) + ".";
                return false;
            }

            payload["Name"] = name.Trim();
            var tag = GetItem(state, index, "TagInitials");
            if (string.IsNullOrWhiteSpace(tag))
            {
                error = "Tag initials are required for item " + (index + 1) + ".";
                return false;
            }

            payload["TagInitials"] = tag.Trim();

            if (string.Equals(unitKind, "Room", StringComparison.OrdinalIgnoreCase))
            {
                var roomCustodian = GetItem(state, index, "RoomCustodian");
                if (!string.IsNullOrWhiteSpace(roomCustodian))
                {
                    payload["RoomCustodianUserId"] = roomCustodian;
                }
            }
            else if (string.Equals(unitKind, "Class", StringComparison.OrdinalIgnoreCase))
            {
                var classTeacher = GetItem(state, index, "ClassTeacher");
                if (!string.IsNullOrWhiteSpace(classTeacher))
                {
                    payload["ClassTeacherUserId"] = classTeacher;
                }
            }

            var initialsCheck = _departmentService.CheckTagInitialsForCreate(tag);
            if (!initialsCheck.IsValid)
            {
                error = initialsCheck.Error;
                return false;
            }

            var normalized = initialsCheck.Normalized ?? tag.Trim().ToUpperInvariant();
            if (!usedInitials.Add(normalized))
            {
                error = "Tag initials " + normalized + " are used twice in this batch.";
                return false;
            }

            if (string.Equals(unitKind, "Class", StringComparison.OrdinalIgnoreCase))
            {
                var yearIdRaw = GetShared(state, "Year");
                if (string.IsNullOrWhiteSpace(yearIdRaw))
                {
                    error = "Year is required for classes.";
                    return false;
                }

                int yearId;
                if (!int.TryParse(yearIdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out yearId))
                {
                    error = "Year is invalid.";
                    return false;
                }

                try
                {
                    var yearEntity = AssistantSlotOrganizationGuards.RequireActiveDepartmentInOrganization(
                        _unitOfWork,
                        yearId,
                        context.OrganizationId,
                        "Year");
                    if (yearEntity.DepartmentKind != DepartmentKind.Grade)
                    {
                        error = "Select an active year.";
                        return false;
                    }
                }
                catch (BusinessException ex)
                {
                    error = ex.Message;
                    return false;
                }

                var year = allDepartments.FirstOrDefault(x => x.Id == yearId && x.DepartmentKind == DepartmentKind.Grade && x.IsActive);
                if (year == null)
                {
                    error = "Select an active year.";
                    return false;
                }

                _departmentScope.EnsureCanAccessDepartment(BuildEntity(year));
                payload["YearId"] = yearId.ToString(CultureInfo.InvariantCulture);
                payload["YearLabel"] = year.Name;

                if (allDepartments.Any(x => x.IsActive && x.ParentDepartmentId == yearId && x.DepartmentKind == DepartmentKind.Class
                    && string.Equals((x.Name ?? string.Empty).Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
                    || Enumerable.Range(0, index).Any(i => string.Equals(GetItem(state, i, "Name"), name, StringComparison.OrdinalIgnoreCase)))
                {
                    error = "A class named '" + name.Trim() + "' already exists under " + year.Name + ".";
                    return false;
                }
            }
            else
            {
                var independent = string.Equals(GetShared(state, "IndependentRoom"), "true", StringComparison.OrdinalIgnoreCase);
                payload["IndependentRoom"] = independent ? "true" : "false";

                if (independent)
                {
                    try
                    {
                        _departmentExecutor.EnsureStandaloneRoomAllowed();
                    }
                    catch (BusinessException ex)
                    {
                        error = ex.Message;
                        return false;
                    }

                    var code = GetItem(state, index, "Code");
                    if (string.IsNullOrWhiteSpace(code))
                    {
                        error = "Code is required for standalone rooms.";
                        return false;
                    }

                    code = code.Trim().ToUpperInvariant();
                    if (entities.Any(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase))
                        || Enumerable.Range(0, index).Any(i => string.Equals(GetItem(state, i, "Code"), code, StringComparison.OrdinalIgnoreCase)))
                    {
                        error = "A room with code '" + code + "' already exists.";
                        return false;
                    }

                    payload["Code"] = code;
                }
                else
                {
                    var parentIdRaw = GetShared(state, "ParentDepartment");
                    if (string.IsNullOrWhiteSpace(parentIdRaw))
                    {
                        error = "Parent department is required.";
                        return false;
                    }

                    int parentId;
                    if (!int.TryParse(parentIdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parentId))
                    {
                        error = "Parent department is invalid.";
                        return false;
                    }

                    try
                    {
                        _departmentExecutor.EnsureParentScope(context, parentId);
                    }
                    catch (BusinessException ex)
                    {
                        error = ex.Message;
                        return false;
                    }

                    var parent = allDepartments.FirstOrDefault(x => x.Id == parentId);
                    payload["ParentDepartmentId"] = parentId.ToString(CultureInfo.InvariantCulture);
                    payload["ParentDepartmentLabel"] = parent == null ? parentIdRaw : parent.Name;

                    if (allDepartments.Any(x => x.IsActive && x.ParentDepartmentId == parentId && x.DepartmentKind == DepartmentKind.Room
                        && string.Equals((x.Name ?? string.Empty).Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
                        || Enumerable.Range(0, index).Any(i => string.Equals(GetItem(state, i, "Name"), name, StringComparison.OrdinalIgnoreCase)))
                    {
                        error = "A room named '" + name.Trim() + "' already exists under " + (parent == null ? "that unit" : parent.Name) + ".";
                        return false;
                    }

                    var parentEntity = entities.FirstOrDefault(x => x.Id == parentId);
                    if (parentEntity != null)
                    {
                        var generated = SchoolDepartmentCodeHelper.MakeUniqueCode(
                            SchoolDepartmentCodeHelper.BuildRoomCode(parentEntity.Code, name.Trim()),
                            candidate => entities.Any(x => string.Equals(x.Code, candidate, StringComparison.OrdinalIgnoreCase))
                                || usedGeneratedCodes.Contains(candidate));

                        if (!usedGeneratedCodes.Add(generated))
                        {
                            error = "Generated room code '" + generated + "' collides with another item in this batch.";
                            return false;
                        }

                        payload["GeneratedCode"] = generated;
                    }
                }
            }

            var sectionRaw = GetShared(state, "Section");
            if (!string.IsNullOrWhiteSpace(sectionRaw))
            {
                int sectionId;
                if (int.TryParse(sectionRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out sectionId))
                {
                    payload["SectionId"] = sectionId.ToString(CultureInfo.InvariantCulture);
                }
            }

            previewLine = _departmentExecutor.BuildPreviewLine(payload);
            return true;
        }

        private bool TryResolveAssetPayload(
            AssistantExecutionContext context,
            AssistantSlotState state,
            IDictionary<string, string> payload,
            out string previewLine,
            out string error)
        {
            previewLine = null;
            error = null;

            var name = GetShared(state, "AssetName");
            var tag = GetShared(state, "AssetTag");
            if (string.IsNullOrWhiteSpace(tag))
            {
                error = "Asset tag is required.";
                return false;
            }

            payload["AssetName"] = name;
            payload["AssetTag"] = tag.Trim();

            try
            {
                _assetExecutor.ValidateTagAvailable(tag);
            }
            catch (BusinessException ex)
            {
                error = ex.Message;
                return false;
            }

            var categoryIdRaw = GetShared(state, "Category");
            var typeIdRaw = GetShared(state, "AssetType");
            var subTypeIdRaw = GetShared(state, "AssetSubType");
            var departmentIdRaw = GetShared(state, "Department");
            if (string.IsNullOrWhiteSpace(categoryIdRaw)
                || string.IsNullOrWhiteSpace(typeIdRaw)
                || string.IsNullOrWhiteSpace(subTypeIdRaw)
                || string.IsNullOrWhiteSpace(departmentIdRaw))
            {
                error = "Category, asset type, sub-type, and department are required.";
                return false;
            }

            int categoryId;
            int typeId;
            int subTypeId;
            int deptId;
            if (!int.TryParse(categoryIdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out categoryId)
                || !int.TryParse(typeIdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out typeId)
                || !int.TryParse(subTypeIdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out subTypeId)
                || !int.TryParse(departmentIdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out deptId))
            {
                error = "Classification or department id is invalid.";
                return false;
            }

            if (!_assetExecutor.TryValidateForPreview(context, categoryId, typeId, subTypeId, deptId, out error))
            {
                return false;
            }

            payload["CategoryId"] = categoryIdRaw;
            payload["AssetTypeId"] = typeIdRaw;
            payload["AssetSubTypeId"] = subTypeIdRaw;
            payload["DepartmentId"] = departmentIdRaw;
            payload["DepartmentLabel"] = GetShared(state, "DepartmentLabel");
            payload["PurchaseDate"] = GetShared(state, "PurchaseDate") ?? DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            previewLine = _assetExecutor.BuildPreviewLine(payload);
            return true;
        }

        private AssistantSlotState RebuildStateFromPlan(AssistantExecutionPlan plan)
        {
            var state = new AssistantSlotState
            {
                ConversationId = plan.PlanId,
                ToolName = plan.ToolName,
                ItemCount = plan.Items.Count
            };

            state.SharedValues["ItemCount"] = plan.Items.Count.ToString(CultureInfo.InvariantCulture);
            if (plan.ToolName == AssistantSlotToolNames.AssetCreate && plan.Items.Count > 0)
            {
                CopyPayloadToShared(state, plan.Items[0].ResolvedPayload);
            }
            else
            {
                var first = plan.Items.FirstOrDefault();
                if (first != null)
                {
                    if (first.ResolvedPayload.ContainsKey("UnitKind"))
                    {
                        state.SharedValues["UnitKind"] = first.ResolvedPayload["UnitKind"];
                    }

                    if (first.ResolvedPayload.ContainsKey("IndependentRoom"))
                    {
                        state.SharedValues["IndependentRoom"] = first.ResolvedPayload["IndependentRoom"];
                    }

                    if (first.ResolvedPayload.ContainsKey("ParentDepartmentId"))
                    {
                        state.SharedValues["ParentDepartment"] = first.ResolvedPayload["ParentDepartmentId"];
                    }

                    if (first.ResolvedPayload.ContainsKey("YearId"))
                    {
                        state.SharedValues["Year"] = first.ResolvedPayload["YearId"];
                    }

                    if (first.ResolvedPayload.ContainsKey("SectionId"))
                    {
                        state.SharedValues["Section"] = first.ResolvedPayload["SectionId"];
                    }
                }

                for (var i = 0; i < plan.Items.Count; i++)
                {
                    AssistantSlotValueParser.EnsureItemRows(state, i + 1);
                    foreach (var pair in plan.Items[i].ResolvedPayload)
                    {
                        if (pair.Key == "Name" || pair.Key == "TagInitials" || pair.Key == "Code")
                        {
                            state.ItemValues[i][pair.Key] = pair.Value;
                        }
                        else if (pair.Key == "RoomCustodianUserId")
                        {
                            state.ItemValues[i]["RoomCustodian"] = pair.Value;
                        }
                        else if (pair.Key == "ClassTeacherUserId")
                        {
                            state.ItemValues[i]["ClassTeacher"] = pair.Value;
                        }
                    }
                }
            }

            return state;
        }

        private static void CopyPayloadToShared(AssistantSlotState state, IDictionary<string, string> payload)
        {
            state.SharedValues["AssetName"] = Get(payload, "AssetName");
            state.SharedValues["AssetTag"] = Get(payload, "AssetTag");
            state.SharedValues["Category"] = Get(payload, "CategoryId");
            state.SharedValues["AssetType"] = Get(payload, "AssetTypeId");
            state.SharedValues["AssetSubType"] = Get(payload, "AssetSubTypeId");
            state.SharedValues["Department"] = Get(payload, "DepartmentId");
            state.SharedValues["DepartmentLabel"] = Get(payload, "DepartmentLabel");
            state.SharedValues["PurchaseDate"] = Get(payload, "PurchaseDate");
        }

        private bool HasPermission(AssistantExecutionContext context, string permissionCode)
        {
            if (_authorizationService == null || string.IsNullOrWhiteSpace(permissionCode))
            {
                return false;
            }

            return _authorizationService.HasPermission(context.UserId, permissionCode);
        }

        private static Department BuildEntity(DepartmentVm vm)
        {
            return new Department
            {
                Id = vm.Id,
                DepartmentKind = vm.DepartmentKind,
                ParentDepartmentId = vm.ParentDepartmentId,
                IsActive = vm.IsActive
            };
        }

        private static string GetShared(AssistantSlotState state, string key)
        {
            string value;
            return state.SharedValues.TryGetValue(key, out value) ? value : null;
        }

        private static string GetItem(AssistantSlotState state, int index, string key)
        {
            if (state.ItemValues.Count <= index)
            {
                return null;
            }

            string value;
            return state.ItemValues[index].TryGetValue(key, out value) ? value : null;
        }

        private static string Get(IDictionary<string, string> payload, string key)
        {
            string value;
            return payload.TryGetValue(key, out value) ? value : null;
        }
    }
}