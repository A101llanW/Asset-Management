using System;
using System.Globalization;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Services;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class AssistantSlotFillingEngine : IAssistantSlotFillingEngine
    {
        private readonly IAssistantSlotStateStore _store;
        private readonly ToolSlotSchemaRegistry _schemaRegistry;
        private readonly IAssistantExecutionPlanService _planService;
        private readonly SlotLookupResolvers _resolvers;
        private readonly IAuthorizationService _authorizationService;
        private readonly IUnitOfWork _unitOfWork;

        public AssistantSlotFillingEngine(
            IAssistantSlotStateStore store,
            ToolSlotSchemaRegistry schemaRegistry,
            IAssistantExecutionPlanService planService,
            SlotLookupResolvers resolvers,
            IAuthorizationService authorizationService,
            IUnitOfWork unitOfWork)
        {
            _store = store;
            _schemaRegistry = schemaRegistry;
            _planService = planService;
            _resolvers = resolvers;
            _authorizationService = authorizationService;
            _unitOfWork = unitOfWork;
        }

        public AssistantSlotTurnResult Advance(
            AssistantExecutionContext context,
            Guid conversationId,
            string userText,
            AssistantSlotProposal modelProposal)
        {
            if (context == null || context.OrganizationId <= 0 || string.IsNullOrWhiteSpace(context.UserId))
            {
                return AssistantSlotTurnResult.Invalid("Company context is required.");
            }

            if (AssistantSlotValueParser.IsCancel(userText))
            {
                Cancel(context, conversationId);
                return AssistantSlotTurnResult.Cancelled();
            }

            var state = _store.Get(context.OrganizationId, context.UserId, conversationId) ?? new AssistantSlotState
            {
                ConversationId = conversationId,
                OrganizationId = context.OrganizationId,
                UserId = context.UserId,
                Status = AssistantSlotFillStatus.Collecting
            };

            if (string.IsNullOrWhiteSpace(state.ToolName))
            {
                state.ToolName = _schemaRegistry.DetectToolFromText(userText)
                    ?? (modelProposal != null && !string.IsNullOrWhiteSpace(modelProposal.AssetName)
                        ? AssistantSlotToolNames.AssetCreate
                        : AssistantSlotToolNames.DepartmentCreateUnits);
            }

            if (state.ToolName == AssistantSlotToolNames.AssetCreate && string.IsNullOrWhiteSpace(GetShared(state, "ItemCount")))
            {
                SetShared(state, "ItemCount", "1");
            }

            var schema = _schemaRegistry.Get(state.ToolName);
            if (schema == null)
            {
                return AssistantSlotTurnResult.Invalid("This assistant action is not supported.");
            }

            if (_authorizationService == null || !_authorizationService.HasPermission(context.UserId, schema.RequiredPermission))
            {
                return AssistantSlotTurnResult.Invalid("You do not have permission for this action.");
            }

            AssistantSlotValueParser.ApplyProposal(state, modelProposal);
            AssistantSlotValueParser.ApplyUserText(state, userText);

            int countFromText;
            if (int.TryParse(GetShared(state, "ItemCount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out countFromText)
                && countFromText > schema.MaxItems)
            {
                return AssistantSlotTurnResult.Invalid("A maximum of " + schema.MaxItems + " items can be created per turn.");
            }

            TryResolvePendingLookups(context, state);

            ToolSlotDefinition next;
            int itemIndex;
            if (!TryGetNextMissingSlot(state, schema, out next, out itemIndex))
            {
                var preview = _planService.BuildPreview(context, state);
                if (!preview.Ok)
                {
                    return AssistantSlotTurnResult.Invalid(preview.Error ?? "Could not build preview.");
                }

                state.Status = AssistantSlotFillStatus.ReadyToPreview;
                _store.Save(state);
                return AssistantSlotTurnResult.Preview(preview.Plan, "Review and confirm the planned changes.");
            }

            state.PendingSlotName = next.PerItem ? "Item:" + itemIndex + ":" + next.Name : next.Name;
            state.Status = AssistantSlotFillStatus.Collecting;
            _store.Save(state);
            return AssistantSlotTurnResult.Ask(FormatQuestion(next, itemIndex));
        }

        public void Cancel(AssistantExecutionContext context, Guid conversationId)
        {
            if (context == null)
            {
                return;
            }

            _store.Delete(context.OrganizationId, context.UserId, conversationId);
        }

        public AssistantSlotState GetState(AssistantExecutionContext context, Guid conversationId)
        {
            if (context == null)
            {
                return null;
            }

            return _store.Get(context.OrganizationId, context.UserId, conversationId);
        }

        private void TryResolvePendingLookups(AssistantExecutionContext context, AssistantSlotState state)
        {
            ResolveSharedLookup(state, "ParentDepartment", "ParentDepartmentText", AssistantSlotResolverNames.RoomParents, context.OrganizationId);
            ResolveSharedLookup(state, "Year", "YearText", AssistantSlotResolverNames.Grades, context.OrganizationId);
            ResolveSharedLookup(state, "Section", "SectionText", AssistantSlotResolverNames.Sections, context.OrganizationId);
            ResolveSharedLookup(state, "Category", "CategoryText", AssistantSlotResolverNames.Categories, context.OrganizationId);
            ResolveSharedLookup(state, "AssetType", "AssetTypeText", AssistantSlotResolverNames.AssetTypes, context.OrganizationId);
            ResolveAssetSubTypeLookup(state, context.OrganizationId);
            ResolveSharedLookup(state, "Department", "DepartmentText", AssistantSlotResolverNames.Departments, context.OrganizationId);

            if (state.ItemValues == null)
            {
                return;
            }

            for (var i = 0; i < state.ItemValues.Count; i++)
            {
                ResolveItemLookup(state, i, "RoomCustodian", "RoomCustodianText", AssistantSlotResolverNames.Users, context.OrganizationId);
                ResolveItemLookup(state, i, "ClassTeacher", "ClassTeacherText", AssistantSlotResolverNames.Users, context.OrganizationId);
            }
        }

        private void ResolveAssetSubTypeLookup(AssistantSlotState state, int organizationId)
        {
            if (!string.IsNullOrWhiteSpace(GetShared(state, "AssetSubType")))
            {
                return;
            }

            var typeRaw = GetShared(state, "AssetType");
            int typeId;
            if (!int.TryParse(typeRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out typeId))
            {
                return;
            }

            var text = GetShared(state, "AssetSubTypeText");
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var matches = _resolvers.ResolveAssetSubTypes(organizationId, typeId, text);
            if (matches.Count == 1)
            {
                SetShared(state, "AssetSubType", matches[0].Id);
                SetShared(state, "AssetSubTypeLabel", matches[0].Label);
                state.PendingCandidates = null;
                state.PendingSlotName = null;
                return;
            }

            if (matches.Count > 1)
            {
                state.PendingSlotName = "AssetSubType";
                state.PendingCandidates = matches.Take(10).ToList();
                return;
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                state.PendingSlotName = "AssetSubType";
                state.PendingCandidates = null;
            }
        }

        private void ResolveSharedLookup(AssistantSlotState state, string idKey, string textKey, string resolver, int organizationId)
        {
            if (!string.IsNullOrWhiteSpace(GetShared(state, idKey)))
            {
                state.PendingCandidates = null;
                return;
            }

            var text = GetShared(state, textKey);
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var matches = _resolvers.Resolve(resolver, organizationId, text);
            if (matches.Count == 1)
            {
                SetShared(state, idKey, matches[0].Id);
                SetShared(state, idKey + "Label", matches[0].Label);
                state.PendingCandidates = null;
                state.PendingSlotName = null;
                return;
            }

            if (matches.Count > 1)
            {
                state.PendingSlotName = idKey;
                state.PendingCandidates = matches.Take(10).ToList();
                return;
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                state.PendingSlotName = idKey;
                state.PendingCandidates = null;
            }
        }

        private void ResolveItemLookup(AssistantSlotState state, int index, string idKey, string textKey, string resolver, int organizationId)
        {
            if (state.ItemValues.Count <= index)
            {
                return;
            }

            string existing;
            if (state.ItemValues[index].TryGetValue(idKey, out existing) && !string.IsNullOrWhiteSpace(existing))
            {
                return;
            }

            if (!state.ItemValues[index].TryGetValue(textKey, out existing) || string.IsNullOrWhiteSpace(existing))
            {
                return;
            }

            var matches = _resolvers.Resolve(resolver, organizationId, existing);
            if (matches.Count == 1)
            {
                state.ItemValues[index][idKey] = matches[0].Id;
                state.ItemValues[index][idKey + "Label"] = matches[0].Label;
            }
            else if (matches.Count > 1)
            {
                state.PendingSlotName = "Item:" + index + ":" + idKey;
                state.PendingCandidates = matches.Take(10).ToList();
            }
            else if (!string.IsNullOrWhiteSpace(existing))
            {
                state.PendingSlotName = "Item:" + index + ":" + idKey;
                state.PendingCandidates = null;
            }
        }

        private bool TryGetNextMissingSlot(AssistantSlotState state, ToolSlotSchema schema, out ToolSlotDefinition next, out int itemIndex)
        {
            next = null;
            itemIndex = 0;

            if (!string.IsNullOrWhiteSpace(state.PendingSlotName)
                && (state.PendingCandidates == null || state.PendingCandidates.Count <= 1)
                && TryResolvePendingSlotQuestion(state, schema, out next, out itemIndex))
            {
                return true;
            }

            if (state.PendingCandidates != null && state.PendingCandidates.Count > 1)
            {
                var pendingName = state.PendingSlotName ?? string.Empty;
                if (pendingName.StartsWith("Item:", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = pendingName.Split(':');
                    if (parts.Length == 3)
                    {
                        int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out itemIndex);
                        pendingName = parts[2];
                    }
                }

                next = schema.Slots.FirstOrDefault(s => s.Name == pendingName)
                    ?? new ToolSlotDefinition { Prompt = "Which one did you mean? Reply with the exact name from the list." };
                return true;
            }

            foreach (var slot in schema.Slots)
            {
                if (!SlotApplies(state, slot))
                {
                    continue;
                }

                if (!slot.PerItem)
                {
                    if (slot.Required && string.IsNullOrWhiteSpace(GetShared(state, slot.Name)))
                    {
                        next = slot;
                        return true;
                    }

                    continue;
                }

                var count = Math.Max(1, state.ItemCount);
                AssistantSlotValueParser.EnsureItemRows(state, count);
                for (var i = 0; i < count; i++)
                {
                    if (slot.Required && string.IsNullOrWhiteSpace(GetItem(state, i, slot.Name)))
                    {
                        next = slot;
                        itemIndex = i;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool SlotApplies(AssistantSlotState state, ToolSlotDefinition slot)
        {
            if (state.ToolName == AssistantSlotToolNames.AssetCreate)
            {
                return slot.Name != "UnitKind" && slot.Name != "IndependentRoom" && slot.Name != "ParentDepartment"
                    && slot.Name != "Year" && slot.Name != "Name" && slot.Name != "TagInitials"
                    && slot.Name != "Code" && slot.Name != "RoomCustodian" && slot.Name != "ClassTeacher";
            }

            var unitKind = GetShared(state, "UnitKind");
            var independent = string.Equals(GetShared(state, "IndependentRoom"), "true", StringComparison.OrdinalIgnoreCase);

            if (slot.Name == "ParentDepartment")
            {
                return string.Equals(unitKind, "Room", StringComparison.OrdinalIgnoreCase) && !independent;
            }

            if (slot.Name == "Year")
            {
                return string.Equals(unitKind, "Class", StringComparison.OrdinalIgnoreCase);
            }

            if (slot.Name == "Code")
            {
                return string.Equals(unitKind, "Room", StringComparison.OrdinalIgnoreCase) && independent;
            }

            if (slot.Name == "RoomCustodian")
            {
                return string.Equals(unitKind, "Room", StringComparison.OrdinalIgnoreCase);
            }

            if (slot.Name == "ClassTeacher")
            {
                return string.Equals(unitKind, "Class", StringComparison.OrdinalIgnoreCase);
            }

            if (slot.Name == "IndependentRoom" && !string.IsNullOrWhiteSpace(unitKind))
            {
                return string.Equals(unitKind, "Room", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(GetShared(state, "ParentDepartment"))
                    && string.IsNullOrWhiteSpace(GetShared(state, "ParentDepartmentText"))
                    && !independent;
            }

            return slot.Name != "Section" || OrganizationHasSections();
        }

        private bool OrganizationHasSections()
        {
            var catalog = OrganizationSectionService.LoadCatalog(_unitOfWork);
            return catalog.HasActiveSections;
        }

        private static bool TryResolvePendingSlotQuestion(
            AssistantSlotState state,
            ToolSlotSchema schema,
            out ToolSlotDefinition next,
            out int itemIndex)
        {
            next = null;
            itemIndex = 0;
            var pending = state.PendingSlotName;
            if (string.IsNullOrWhiteSpace(pending))
            {
                return false;
            }

            var slotName = pending;
            if (pending.StartsWith("Item:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = pending.Split(':');
                if (parts.Length != 3)
                {
                    return false;
                }

                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out itemIndex);
                slotName = parts[2];
                if (!string.IsNullOrWhiteSpace(GetItem(state, itemIndex, slotName)))
                {
                    return false;
                }
            }
            else if (!string.IsNullOrWhiteSpace(GetShared(state, pending)))
            {
                return false;
            }

            next = schema.Slots.FirstOrDefault(s => s.Name == slotName)
                ?? new ToolSlotDefinition { Name = slotName, Prompt = "Please provide a value for " + slotName + "." };
            return true;
        }

        private static string FormatQuestion(ToolSlotDefinition slot, int itemIndex)
        {
            if (slot.PerItem && itemIndex > 0)
            {
                return slot.Prompt + " (item " + (itemIndex + 1) + ")";
            }

            return slot.Prompt;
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

        private static void SetShared(AssistantSlotState state, string key, string value)
        {
            state.SharedValues[key] = value;
            if (string.Equals(key, "ItemCount", StringComparison.OrdinalIgnoreCase))
            {
                int count;
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
                {
                    state.ItemCount = count;
                    AssistantSlotValueParser.EnsureItemRows(state, count);
                }
            }
        }
    }
}