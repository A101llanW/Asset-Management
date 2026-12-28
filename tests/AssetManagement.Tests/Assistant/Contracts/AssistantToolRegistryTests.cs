using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Registry;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Contracts
{
    [TestFixture]
    public class AssistantToolRegistryTests
    {
        private readonly AssistantToolRegistry _registry = new AssistantToolRegistry();

        [Test]
        public void Allowed_tool_names_count_is_19()
        {
            Assert.AreEqual(19, _registry.AllowedToolNames.Count);
        }

        [Test]
        public void IsAllowed_recognizes_catalog_tools()
        {
            Assert.IsTrue(_registry.IsAllowed("asset_search"));
            Assert.IsFalse(_registry.IsAllowed("drop_table"));
        }

        [Test]
        public void ValidateArguments_unknown_tool_is_invalid()
        {
            var result = _registry.ValidateArguments("nope", "{}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("Unknown tool", result.Message);
        }

        [Test]
        public void ExportOllamaToolsJson_is_array_of_19()
        {
            var json = _registry.ExportOllamaToolsJson();
            var array = JArray.Parse(json);
            Assert.AreEqual(19, array.Count);
        }

        [Test]
        public void ExportOllamaToolsJson_each_entry_has_function_shape()
        {
            var array = JArray.Parse(_registry.ExportOllamaToolsJson());
            foreach (var token in array)
            {
                Assert.AreEqual("function", token["type"]?.Value<string>());
                var function = token["function"] as JObject;
                Assert.IsNotNull(function);
                Assert.IsFalse(string.IsNullOrWhiteSpace(function["name"]?.Value<string>()));
                var parameters = function["parameters"] as JObject;
                Assert.IsNotNull(parameters);
                Assert.IsFalse(parameters["additionalProperties"]?.Value<bool>() ?? true);
            }
        }

        [Test]
        public void ExportOllamaToolsJson_contains_no_tenant_smuggling_fields()
        {
            var lower = _registry.ExportOllamaToolsJson().ToLowerInvariant();
            StringAssert.DoesNotContain("organizationid", lower);
            StringAssert.DoesNotContain("organizationwide", lower);
        }

        [Test]
        public void Write_schemas_do_not_include_confirm_or_idempotencyKey()
        {
            var writeNames = new[]
            {
                "asset_assign", "asset_transfer", "asset_return", "maintenance_schedule",
                "maintenance_complete", "purchase_request_submit", "asset_request_disposal"
            };

            foreach (var name in writeNames)
            {
                _registry.TryGet(name, out var descriptor);
                var lower = descriptor.ParametersJsonSchema.ToLowerInvariant();
                StringAssert.DoesNotContain("\"confirm\"", lower);
                StringAssert.DoesNotContain("\"idempotencykey\"", lower);
            }
        }
    }
}