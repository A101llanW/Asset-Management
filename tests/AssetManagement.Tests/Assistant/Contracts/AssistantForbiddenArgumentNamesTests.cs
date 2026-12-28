using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Registry;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Contracts
{
    [TestFixture]
    public class AssistantForbiddenArgumentNamesTests
    {
        private static readonly string[] ServerOwnedFields =
        {
            "organizationId",
            "organizationWide",
            "userId",
            "impersonatedByUserId",
            "impersonationStamp",
            "permissions",
            "roleId"
        };

        private string AssetGetSchema()
        {
            AssistantV1ToolCatalog.TryGet("asset_get", out var descriptor);
            return descriptor.ParametersJsonSchema;
        }

        [Test]
        public void All_lists_exactly_seven_server_owned_fields()
        {
            Assert.AreEqual(7, AssistantForbiddenArgumentNames.All.Count);
            CollectionAssert.AreEquivalent(ServerOwnedFields, AssistantForbiddenArgumentNames.All.ToArray());
        }

        [Test]
        public void OrganizationId_is_forbidden_case_insensitive()
        {
            Assert.IsTrue(AssistantForbiddenArgumentNames.IsForbidden("organizationId"));
            Assert.IsTrue(AssistantForbiddenArgumentNames.IsForbidden("OrganizationId"));
        }

        [Test]
        public void OrganizationWide_is_forbidden_in_tool_arguments()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetGetSchema(),
                "{\"assetId\":1,\"organizationWide\":true}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("organizationWide", result.Message);
        }

        [Test]
        public void UserId_is_forbidden_in_tool_arguments()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetGetSchema(),
                "{\"assetId\":1,\"userId\":\"attacker\"}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("userId", result.Message);
        }

        [Test]
        public void ImpersonatedByUserId_is_forbidden_in_tool_arguments()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetGetSchema(),
                "{\"assetId\":1,\"impersonatedByUserId\":\"admin\"}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("impersonatedByUserId", result.Message);
        }

        [Test]
        public void ImpersonationStamp_is_forbidden_in_tool_arguments()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetGetSchema(),
                "{\"assetId\":1,\"impersonationStamp\":\"forged\"}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("impersonationStamp", result.Message);
        }

        [Test]
        public void Permissions_is_forbidden_in_tool_arguments()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetGetSchema(),
                "{\"assetId\":1,\"permissions\":[\"Assets.Edit\"]}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("permissions", result.Message);
        }

        [Test]
        public void RoleId_is_forbidden_in_tool_arguments()
        {
            var result = AssistantToolSchemaValidator.Validate(
                AssetGetSchema(),
                "{\"assetId\":1,\"roleId\":99}");
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("roleId", result.Message);
        }

        [Test]
        public void OrganizationId_is_forbidden_in_nested_tool_arguments()
        {
            AssistantV1ToolCatalog.TryGet("purchase_request_submit", out var descriptor);
            var json = "{\"departmentId\":1,\"justification\":\"x\",\"lines\":[{\"description\":\"d\",\"quantity\":1,\"organizationId\":1}]}";
            var result = AssistantToolSchemaValidator.Validate(descriptor.ParametersJsonSchema, json);
            Assert.AreEqual(AssistantToolResultCode.Invalid, result.Code);
            StringAssert.Contains("organizationId", result.Message);
        }
    }
}