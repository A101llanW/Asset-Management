using AssetManagement.Application.Services.Assistant.Orchestration;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantForbiddenToolArgumentsTests
    {
        [Test]
        public void NestedOrganizationId_IsDetected()
        {
            string key;
            var json = "{\"meta\":{\"organizationId\":1}}";
            Assert.IsTrue(AssistantForbiddenToolArguments.ContainsForbiddenKey(json, out key));
            Assert.AreEqual("organizationId", key);
        }

        [Test]
        public void SafePayload_IsAllowed()
        {
            string key;
            Assert.IsFalse(AssistantForbiddenToolArguments.ContainsForbiddenKey("{\"assetId\":1}", out key));
        }
    }
}