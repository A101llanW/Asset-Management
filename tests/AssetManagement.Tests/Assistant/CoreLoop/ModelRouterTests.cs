using System;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Ollama;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class ModelRouterTests
    {
        [Test]
        public void FastOnly_ReturnsConfiguredFastTag_AndDisablesTools()
        {
            var router = new ModelRouter(new OllamaOptions { FastTag = "fast-model", AgentTag = "agent-model" });
            var route = router.Resolve(ModelTier.FastOnly);
            Assert.AreEqual("fast-model", route.OllamaTag);
            Assert.IsFalse(route.ToolsEnabled);
        }

        [Test]
        public void FastAndAgent_ReturnsConfiguredAgentTag_AndEnablesTools()
        {
            var router = new ModelRouter(new OllamaOptions { FastTag = "fast-model", AgentTag = "agent-model" });
            var route = router.Resolve(ModelTier.FastAndAgent);
            Assert.AreEqual("agent-model", route.OllamaTag);
            Assert.IsTrue(route.ToolsEnabled);
        }

        [Test]
        public void UnknownTier_FallsBackToFastOnly()
        {
            var router = new ModelRouter(new OllamaOptions { FastTag = "fast-model", AgentTag = "agent-model" });
            var route = router.Resolve((ModelTier)999);
            Assert.AreEqual("fast-model", route.OllamaTag);
            Assert.IsFalse(route.ToolsEnabled);
        }

        [Test]
        public void Resolve_DoesNotAcceptCallerSuppliedTag()
        {
            var router = new ModelRouter(new OllamaOptions { FastTag = "allowed", AgentTag = "allowed-agent" });
            Assert.Throws<InvalidOperationException>(() => new ModelRouter(new OllamaOptions { FastTag = " ", AgentTag = "x" }).Resolve(ModelTier.FastOnly));
        }
    }
}