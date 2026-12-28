using AssetManagement.Application.Models.Assistant;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Contracts
{
    [TestFixture]
    public class AssistantCreationContractTests
    {
        [Test]
        public void Default_page_size_is_ten()
        {
            Assert.AreEqual(10, AssistantToolLimits.DefaultPageSize);
        }

        [Test]
        public void Room_and_asset_batch_caps_match_plan()
        {
            Assert.AreEqual(10, AssistantToolLimits.RoomCreateBatchMaxItems);
            Assert.AreEqual(10, AssistantToolLimits.AssetCreateBatchMaxItems);
        }
    }
}