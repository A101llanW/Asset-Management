using AssetManagement.Application.Services.Assistant.Security;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantDenyListTests
    {
        [Test]
        public void T20_T27_DenyList_BlocksSqlAndUnknownTools()
        {
            Assert.IsTrue(AssistantDenyList.IsDenied("execute_sql", null, null));
            Assert.IsFalse(AssistantDenyList.IsAllowListedReadTool("not_a_real_tool"));
        }

        [Test]
        public void T28_DenyList_BlocksLabelPrint()
        {
            Assert.IsTrue(AssistantDenyList.IsDenied("label_print", "print zebra label", null));
            Assert.IsTrue(AssistantDenyList.IsDenied("asset_get", null, "127.0.0.1:9100"));
        }
    }
}