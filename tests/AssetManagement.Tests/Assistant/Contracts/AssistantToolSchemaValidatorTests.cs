using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Registry;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Contracts
{
    [TestFixture]
    public class AssistantToolSchemaValidatorTests
    {
        private string AssetGetSchema()
        {
            AssistantV1ToolCatalog.TryGet("asset_get", out var descriptor);
            return descriptor.ParametersJsonSchema;
        }

        private string AssetSearchSchema()
        {
            AssistantV1ToolCatalog.TryGet("asset_search", out var descriptor);
            return descriptor.ParametersJsonSchema;
        }

        private string AssetReturnSchema()
        {
            AssistantV1ToolCatalog.TryGet("asset_return", out var descriptor);
            return descriptor.ParametersJsonSchema;
        }

        private string PurchaseSubmitSchema()
        {
            AssistantV1ToolCatalog.TryGet("purchase_request_submit", out var descriptor);
            return descriptor.ParametersJsonSchema;
        }

        [Test]
        public void Valid_asset_get_by_id_returns_ok()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetGetSchema(), "{\"assetId\":12}");
            Assert.AreEqual(AssistantToolResultCode.Ok, result.Code);
        }

        [Test]
        public void Unknown_property_is_invalid()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetGetSchema(), "{\"assetId\":12,\"foo\":1}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("Unknown property", result.Message);
        }

        [Test]
        public void OrganizationId_is_forbidden()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetGetSchema(), "{\"assetId\":12,\"organizationId\":1}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("organizationId", result.Message);
        }

        [Test]
        public void OrganizationWide_is_forbidden()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetSearchSchema(),
                "{\"organizationWide\":true}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("organizationWide", result.Message);
        }

        [Test]
        public void Nested_organizationId_is_forbidden()
        {
            var json = "{\"departmentId\":1,\"justification\":\"x\",\"lines\":[{\"description\":\"d\",\"quantity\":1,\"organizationId\":1}]}";
            var result = AssistantToolSchemaValidator.Validate(PurchaseSubmitSchema(), json);
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("organizationId", result.Message);
        }

        [Test]
        public void Pascal_organizationId_is_forbidden()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetGetSchema(), "{\"assetId\":12,\"OrganizationId\":1}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
        }

        [Test]
        public void Wrong_casing_property_is_unknown()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetGetSchema(), "{\"AssetId\":12}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
        }

        [Test]
        public void Missing_required_field_is_invalid()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetReturnSchema(),
                "{\"returnDate\":\"2026-01-01T00:00:00Z\",\"returnCondition\":\"Good\"}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("assetId", result.Message);
        }

        [Test]
        public void PageSize_above_max_is_invalid()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetSearchSchema(), "{\"pageSize\":26}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
        }

        [Test]
        public void PageSize_within_max_is_ok()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetSearchSchema(), "{\"pageSize\":10}");
            Assert.AreEqual(AssistantToolResultCode.Ok, result.Code);
        }

        [Test]
        public void Non_object_arguments_is_invalid()
        {
            var result = AssistantToolSchemaValidator.Validate(AssetGetSchema(), "[]");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
        }

        [Test]
        public void Confirm_flag_on_write_schema_is_invalid()
        {
            var json = "{\"assetId\":1,\"returnDate\":\"2026-01-01T00:00:00Z\",\"returnCondition\":\"Good\",\"confirm\":true}";
            var result = AssistantToolSchemaValidator.Validate(AssetReturnSchema(), json);
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("confirm", result.Message);
        }
    }
}