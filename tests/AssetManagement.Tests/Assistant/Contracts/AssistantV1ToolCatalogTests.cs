using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Models.Assistant;
using AssetManagement.Application.Services.Assistant.Registry;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Contracts
{
    [TestFixture]
    public class AssistantV1ToolCatalogTests
    {
        private static readonly string[] ExpectedNames =
        {
            "asset_search", "asset_get", "asset_count", "assignment_history", "assignment_check",
            "purchase_request_list", "purchase_request_get", "purchase_request_preview_paths",
            "maintenance_list", "kpi_summary", "asset_assign", "asset_transfer", "asset_return",
            "maintenance_schedule", "maintenance_complete", "purchase_request_submit",
            "asset_request_disposal", "room_create_batch", "asset_create_batch"
        };

        [Test]
        public void Catalog_contains_all_v1_tool_names()
        {
            var names = AssistantV1ToolCatalog.All.Select(t => t.Name).ToList();
            CollectionAssert.AreEquivalent(ExpectedNames, names);
        }

        [Test]
        public void Kpi_summary_uses_dashboard_query_service_and_dashboard_permission()
        {
            AssistantV1ToolCatalog.TryGet("kpi_summary", out var descriptor);
            StringAssert.Contains("IDashboardQueryService", descriptor.Description);
            Assert.AreEqual(AssistantPermissionMarkers.DashboardAny, descriptor.RequiredPermission);
        }

        [Test]
        public void Read_write_and_multi_step_kinds_are_set()
        {
            Assert.AreEqual(AssistantToolKind.Read, Get("asset_search").Kind);
            Assert.AreEqual(AssistantToolKind.Write, Get("asset_assign").Kind);
            Assert.AreEqual(AssistantToolKind.MultiStep, Get("room_create_batch").Kind);
            Assert.AreEqual(AssistantToolKind.MultiStep, Get("asset_create_batch").Kind);
        }

        [Test]
        public void Batch_caps_match_limits()
        {
            Assert.AreEqual(AssistantToolLimits.RoomCreateBatchMaxItems, Get("room_create_batch").MaxItemsPerRequest);
            Assert.AreEqual(AssistantToolLimits.AssetCreateBatchMaxItems, Get("asset_create_batch").MaxItemsPerRequest);
        }

        [Test]
        public void Multi_step_tools_expose_slots()
        {
            Assert.IsTrue(Get("room_create_batch").Slots.Count > 0);
            Assert.IsTrue(Get("asset_create_batch").Slots.Count > 0);
        }

        [Test]
        public void Items_maxItems_in_schemas_match_limits()
        {
            var roomSchema = Get("room_create_batch").ParametersJsonSchema;
            StringAssert.Contains("\"maxItems\": " + AssistantToolLimits.RoomCreateBatchMaxItems, roomSchema);
            var assetSchema = Get("asset_create_batch").ParametersJsonSchema;
            StringAssert.Contains("\"maxItems\": " + AssistantToolLimits.AssetCreateBatchMaxItems, assetSchema);
        }

        private static AssistantToolDescriptor Get(string name)
        {
            AssistantV1ToolCatalog.TryGet(name, out var descriptor);
            return descriptor;
        }
    }
}