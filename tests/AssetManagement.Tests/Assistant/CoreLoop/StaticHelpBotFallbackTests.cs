using AssetManagement.Application.Services.Assistant.Orchestration;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class StaticHelpBotFallbackTests
    {
        [Test]
        public void Answer_ReturnsNonEmptyStaticText()
        {
            var bot = new StaticHelpBotFallback();
            var text = bot.Answer("how do I assign assets?");
            Assert.IsFalse(string.IsNullOrWhiteSpace(text));
        }
    }
}