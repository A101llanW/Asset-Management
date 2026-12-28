using System.Collections.Generic;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Tests.Assistant.CoreLoop.Support;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class AssistantRoleAccessTests
    {
        [Test]
        public void EmptyAllowedRoleIds_FailClosed()
        {
            var context = AssistantCoreLoopTestComposition.DefaultContext();
            Assert.IsFalse(AssistantRoleAccess.IsRoleAllowed(context, new List<int>()));
            Assert.IsFalse(AssistantRoleAccess.IsRoleAllowed(context, null));
        }

        [Test]
        public void MatchingRole_Allowed()
        {
            var context = AssistantCoreLoopTestComposition.DefaultContext(roleId: 2);
            Assert.IsTrue(AssistantRoleAccess.IsRoleAllowed(context, new List<int> { 2, 3 }));
        }
    }
}