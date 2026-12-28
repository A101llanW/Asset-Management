using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Models.Assistant;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Registry
{
    public static class AssistantV1ToolCatalog
    {
        private static readonly IReadOnlyList<AssistantToolDescriptor> ToolsInternal = BuildTools();

        public static IReadOnlyList<AssistantToolDescriptor> All => ToolsInternal;

        public static bool TryGet(string toolName, out AssistantToolDescriptor descriptor)
        {
            descriptor = ToolsInternal.FirstOrDefault(
                t => string.Equals(t.Name, toolName, StringComparison.OrdinalIgnoreCase));
            return descriptor != null;
        }

        private static IReadOnlyList<AssistantToolDescriptor> BuildTools()
        {
            return new List<AssistantToolDescriptor>
            {
                Read("asset_search", "Search assets in the current organization and department scope.", "Assets.View", AssetSearchSchema()),
                Read("asset_get", "Get one asset by id or tag.", "Assets.View", AssetGetSchema()),
                Read("asset_count", "Count assets matching filters.", "Assets.View", AssetCountSchema()),
                Read("assignment_history", "List assignment history for an asset.", "Assets.View", AssignmentHistorySchema()),
                Read("assignment_check", "Check whether an asset can be assigned.", "Assets.View", AssignmentCheckSchema()),
                Read("purchase_request_list", "List purchase requisitions.", "Purchases.View", PurchaseRequestListSchema()),
                Read("purchase_request_get", "Get purchase requisition details.", "Purchases.View", PurchaseRequestGetSchema()),
                Read("purchase_request_preview_paths", "Preview approval paths for a requisition draft (same payload as submit).", "Purchases.Create", PurchaseRequestSubmitSchema()),
                Read("maintenance_list", "List maintenance tickets.", "Assets.View", MaintenanceListSchema()),
                Read(
                    "kpi_summary",
                    "Read-only KPI summary via IDashboardQueryService (never ReportService.GetDashboard).",
                    AssistantPermissionMarkers.DashboardAny,
                    KpiSummarySchema()),
                Write("asset_assign", "Assign asset custody to a user or department.", "Assets.Assign", AssetAssignSchema()),
                Write("asset_transfer", "Transfer assigned asset custody.", "Assets.Transfer", AssetTransferSchema()),
                Write("asset_return", "Return an asset from custody.", "Assets.Return", AssetReturnSchema()),
                Write("maintenance_schedule", "Open a maintenance ticket for an asset.", "Assets.Edit", MaintenanceScheduleSchema()),
                Write("maintenance_complete", "Complete an open maintenance ticket.", "Assets.Edit", MaintenanceCompleteSchema()),
                Write("purchase_request_submit", "Submit a purchase requisition.", "Purchases.Create", PurchaseRequestSubmitSchema()),
                Write("asset_request_disposal", "Request disposal of an asset.", "Assets.Dispose", AssetRequestDisposalSchema()),
                MultiStepRoom(),
                MultiStepAsset()
            };
        }

        private static AssistantToolDescriptor Read(string name, string description, string permission, string schema)
        {
            return new AssistantToolDescriptor
            {
                Name = name,
                Description = description,
                Kind = AssistantToolKind.Read,
                RequiredPermission = permission,
                ParametersJsonSchema = schema
            };
        }

        private static AssistantToolDescriptor Write(string name, string description, string permission, string schema)
        {
            return new AssistantToolDescriptor
            {
                Name = name,
                Description = description,
                Kind = AssistantToolKind.Write,
                RequiredPermission = permission,
                ParametersJsonSchema = schema
            };
        }

        private static AssistantToolDescriptor MultiStepRoom()
        {
            var slots = new[]
            {
                new AssistantSlotDefinition("items", "array", true, "Rooms to create.", AssistantToolLimits.RoomCreateBatchMaxItems),
                new AssistantSlotDefinition("name", "string", true, "Room display name.", null),
                new AssistantSlotDefinition("tagInitials", "string", true, "Unique tag initials for new asset tags.", null)
            };

            return new AssistantToolDescriptor
            {
                Name = "room_create_batch",
                Description = "Create multiple rooms (slot-filled batch; Slice 4 executes).",
                Kind = AssistantToolKind.MultiStep,
                RequiredPermission = "Departments.Create",
                ParametersJsonSchema = RoomCreateBatchSchema(),
                Slots = slots,
                MaxItemsPerRequest = AssistantToolLimits.RoomCreateBatchMaxItems
            };
        }

        private static AssistantToolDescriptor MultiStepAsset()
        {
            var slots = new[]
            {
                new AssistantSlotDefinition("items", "array", true, "Assets to create.", AssistantToolLimits.AssetCreateBatchMaxItems),
                new AssistantSlotDefinition("assetName", "string", true, "Asset name.", null),
                new AssistantSlotDefinition("categoryId", "integer", true, "Asset category id.", null),
                new AssistantSlotDefinition("assetTypeId", "integer", true, "Asset type id.", null)
            };

            return new AssistantToolDescriptor
            {
                Name = "asset_create_batch",
                Description = "Create multiple assets (slot-filled batch; Slice 4 executes).",
                Kind = AssistantToolKind.MultiStep,
                RequiredPermission = "Assets.Create",
                ParametersJsonSchema = AssetCreateBatchSchema(),
                Slots = slots,
                MaxItemsPerRequest = AssistantToolLimits.AssetCreateBatchMaxItems
            };
        }

        private static JObject PageProps()
        {
            return new JObject
            {
                ["page"] = AssistantV1ToolSchemaBuilder.Integer(1, null, AssistantToolLimits.DefaultPage),
                ["pageSize"] = AssistantV1ToolSchemaBuilder.Integer(1, AssistantToolLimits.MaxPageSize, AssistantToolLimits.DefaultPageSize)
            };
        }

        private static string AssetSearchSchema()
        {
            var props = PageProps();
            props["search"] = AssistantV1ToolSchemaBuilder.StringProp(AssistantToolLimits.MaxSearchLength);
            props["departmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null);
            props["categoryId"] = AssistantV1ToolSchemaBuilder.Integer(1, null);
            props["assetTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null);
            props["assetSubTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null);
            props["status"] = AssistantV1ToolSchemaBuilder.AssetStatusEnum();
            props["unassignedOnly"] = AssistantV1ToolSchemaBuilder.BooleanProp();
            return AssistantV1ToolSchemaBuilder.ToSchema(props);
        }

        private static string AssetGetSchema()
        {
            var byId = new JObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JObject
                {
                    ["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null)
                },
                ["required"] = new JArray("assetId")
            };
            var byTag = new JObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JObject
                {
                    ["assetTag"] = AssistantV1ToolSchemaBuilder.StringProp(60)
                },
                ["required"] = new JArray("assetTag")
            };

            return AssistantV1ToolSchemaBuilder.ToSchema(new JObject(), oneOf: new JArray(byId, byTag));
        }

        private static string AssetCountSchema()
        {
            var props = new JObject
            {
                ["search"] = AssistantV1ToolSchemaBuilder.StringProp(AssistantToolLimits.MaxSearchLength),
                ["departmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["categoryId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["assetTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["assetSubTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["status"] = AssistantV1ToolSchemaBuilder.AssetStatusEnum(),
                ["unassignedOnly"] = AssistantV1ToolSchemaBuilder.BooleanProp()
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props);
        }

        private static string AssignmentHistorySchema()
        {
            var props = PageProps();
            props["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null);
            return AssistantV1ToolSchemaBuilder.ToSchema(props, new List<string> { "assetId" });
        }

        private static string AssignmentCheckSchema()
        {
            var props = new JObject
            {
                ["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null)
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props, new List<string> { "assetId" });
        }

        private static string PurchaseRequestListSchema()
        {
            var props = PageProps();
            props["search"] = AssistantV1ToolSchemaBuilder.StringProp(AssistantToolLimits.MaxSearchLength);
            return AssistantV1ToolSchemaBuilder.ToSchema(props);
        }

        private static string PurchaseRequestGetSchema()
        {
            var props = new JObject
            {
                ["purchaseRequestId"] = AssistantV1ToolSchemaBuilder.Integer(1, null)
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props, new List<string> { "purchaseRequestId" });
        }

        private static string MaintenanceListSchema()
        {
            var props = PageProps();
            props["search"] = AssistantV1ToolSchemaBuilder.StringProp(AssistantToolLimits.MaxSearchLength);
            props["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null);
            return AssistantV1ToolSchemaBuilder.ToSchema(props);
        }

        private static string KpiSummarySchema()
        {
            var props = new JObject
            {
                ["includeExpiryCounts"] = AssistantV1ToolSchemaBuilder.BooleanProp()
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props);
        }

        private static JObject PurchaseLineItemSchema()
        {
            return new JObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JObject
                {
                    ["itemName"] = AssistantV1ToolSchemaBuilder.StringProp(200),
                    ["description"] = AssistantV1ToolSchemaBuilder.StringProp(2000),
                    ["quantity"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["targetAssetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["assetCategoryId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["assetTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["assetSubTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null)
                },
                ["required"] = new JArray("description", "quantity")
            };
        }

        private static string PurchaseRequestSubmitSchema()
        {
            var props = new JObject
            {
                ["departmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["justification"] = AssistantV1ToolSchemaBuilder.StringProp(2000),
                ["requisitionTargetKind"] = AssistantV1ToolSchemaBuilder.StringProp(16, new[] { "Room", "Person" }),
                ["targetUserId"] = AssistantV1ToolSchemaBuilder.StringProp(128),
                ["targetPlacement"] = AssistantV1ToolSchemaBuilder.StringProp(24),
                ["requiredDate"] = new JObject { ["type"] = "string", ["format"] = "date-time" },
                ["notes"] = AssistantV1ToolSchemaBuilder.StringProp(2000),
                ["headerAssetCategoryId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["headerAssetTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["headerAssetSubTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["lines"] = new JObject
                {
                    ["type"] = "array",
                    ["maxItems"] = AssistantToolLimits.MaxPurchaseRequestLines,
                    ["minItems"] = 1,
                    ["items"] = PurchaseLineItemSchema()
                }
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props, new List<string> { "departmentId", "justification", "lines" });
        }

        private static string AssetAssignSchema()
        {
            var props = new JObject
            {
                ["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["toUserId"] = AssistantV1ToolSchemaBuilder.StringProp(128),
                ["toDepartmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["assignmentType"] = AssistantV1ToolSchemaBuilder.StringProp(40, new[] { "Permanent", "Temporary", "DepartmentPool" }),
                ["assignedDate"] = new JObject { ["type"] = "string", ["format"] = "date-time" },
                ["expectedReturnDate"] = new JObject { ["type"] = "string", ["format"] = "date-time" },
                ["departmentDisposition"] = AssistantV1ToolSchemaBuilder.StringProp(10, new[] { "Move", "Keep" }),
                ["picPlacementChoice"] = AssistantV1ToolSchemaBuilder.StringProp(10, new[] { "Pic", "Pool" }),
                ["conditionBeforeHandover"] = AssistantV1ToolSchemaBuilder.StringProp(200),
                ["handoverNotes"] = AssistantV1ToolSchemaBuilder.StringProp(1000)
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(
                props,
                new List<string> { "assetId", "assignmentType", "assignedDate" });
        }

        private static string AssetTransferSchema()
        {
            var props = new JObject
            {
                ["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["toUserId"] = AssistantV1ToolSchemaBuilder.StringProp(128),
                ["toDepartmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["departmentDisposition"] = AssistantV1ToolSchemaBuilder.StringProp(10, new[] { "Move", "Keep" }),
                ["reason"] = AssistantV1ToolSchemaBuilder.StringProp(1000),
                ["conditionBefore"] = AssistantV1ToolSchemaBuilder.StringProp(200),
                ["conditionAfter"] = AssistantV1ToolSchemaBuilder.StringProp(200),
                ["missingAccessories"] = AssistantV1ToolSchemaBuilder.BooleanProp(),
                ["damageNotes"] = AssistantV1ToolSchemaBuilder.StringProp(1000)
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props, new List<string> { "assetId" });
        }

        private static string AssetReturnSchema()
        {
            var props = new JObject
            {
                ["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["returnedById"] = AssistantV1ToolSchemaBuilder.StringProp(128),
                ["returnDate"] = new JObject { ["type"] = "string", ["format"] = "date-time" },
                ["returnCondition"] = AssistantV1ToolSchemaBuilder.StringProp(200),
                ["missingAccessories"] = AssistantV1ToolSchemaBuilder.BooleanProp(),
                ["damageNotes"] = AssistantV1ToolSchemaBuilder.StringProp(1000),
                ["notes"] = AssistantV1ToolSchemaBuilder.StringProp(1000)
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(
                props,
                new List<string> { "assetId", "returnDate", "returnCondition" });
        }

        private static string MaintenanceScheduleSchema()
        {
            var props = new JObject
            {
                ["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["reportedIssue"] = AssistantV1ToolSchemaBuilder.StringProp(1000),
                ["maintenanceType"] = AssistantV1ToolSchemaBuilder.StringProp(
                    40,
                    new[] { "Preventive", "Corrective", "VendorRepair", "InternalRepair" })
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(
                props,
                new List<string> { "assetId", "reportedIssue", "maintenanceType" });
        }

        private static string MaintenanceCompleteSchema()
        {
            var props = new JObject
            {
                ["maintenanceId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["completionDate"] = new JObject { ["type"] = "string", ["format"] = "date-time" },
                ["outcome"] = AssistantV1ToolSchemaBuilder.StringProp(1000),
                ["disposition"] = AssistantV1ToolSchemaBuilder.StringProp(
                    40,
                    new[] { "ReturnToPreviousOwner", "KeepInStore", "AssignToUser" }),
                ["conditionAfter"] = AssistantV1ToolSchemaBuilder.StringProp(200),
                ["toDepartmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["toUserId"] = AssistantV1ToolSchemaBuilder.StringProp(128),
                ["handoverNotes"] = AssistantV1ToolSchemaBuilder.StringProp(1000)
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(
                props,
                new List<string> { "maintenanceId", "completionDate", "outcome", "disposition" });
        }

        private static string AssetRequestDisposalSchema()
        {
            var props = new JObject
            {
                ["assetId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                ["disposalReason"] = AssistantV1ToolSchemaBuilder.StringProp(500),
                ["disposalMethod"] = AssistantV1ToolSchemaBuilder.StringProp(
                    20,
                    new[] { "Retire", "Sell", "Donate", "WriteOff", "Scrap" }),
                ["notes"] = AssistantV1ToolSchemaBuilder.StringProp(500)
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(
                props,
                new List<string> { "assetId", "disposalReason", "disposalMethod" });
        }

        private static string RoomCreateBatchSchema()
        {
            var item = new JObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JObject
                {
                    ["name"] = AssistantV1ToolSchemaBuilder.StringProp(120),
                    ["tagInitials"] = AssistantV1ToolSchemaBuilder.StringProp(20),
                    ["parentDepartmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["code"] = AssistantV1ToolSchemaBuilder.StringProp(20),
                    ["description"] = AssistantV1ToolSchemaBuilder.StringProp(500),
                    ["roomCustodianUserId"] = AssistantV1ToolSchemaBuilder.StringProp(128),
                    ["sectionId"] = AssistantV1ToolSchemaBuilder.Integer(1, null)
                },
                ["required"] = new JArray("name", "tagInitials")
            };

            var props = new JObject
            {
                ["items"] = new JObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["maxItems"] = AssistantToolLimits.RoomCreateBatchMaxItems,
                    ["items"] = item
                }
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props, new List<string> { "items" });
        }

        private static string AssetCreateBatchSchema()
        {
            var item = new JObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JObject
                {
                    ["assetName"] = AssistantV1ToolSchemaBuilder.StringProp(200),
                    ["assetTag"] = AssistantV1ToolSchemaBuilder.StringProp(60),
                    ["categoryId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["assetTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["assetSubTypeId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["departmentId"] = AssistantV1ToolSchemaBuilder.Integer(1, null),
                    ["brand"] = AssistantV1ToolSchemaBuilder.StringProp(120),
                    ["model"] = AssistantV1ToolSchemaBuilder.StringProp(120),
                    ["serialNumber"] = AssistantV1ToolSchemaBuilder.StringProp(120),
                    ["purchaseDate"] = new JObject { ["type"] = "string", ["format"] = "date-time" },
                    ["acquisitionCost"] = AssistantV1ToolSchemaBuilder.NumberProp()
                },
                ["required"] = new JArray("assetName", "categoryId", "assetTypeId")
            };

            var props = new JObject
            {
                ["items"] = new JObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["maxItems"] = AssistantToolLimits.AssetCreateBatchMaxItems,
                    ["items"] = item
                }
            };
            return AssistantV1ToolSchemaBuilder.ToSchema(props, new List<string> { "items" });
        }
    }
}