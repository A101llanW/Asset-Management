using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Tests.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantRateLimiterTests
    {
        [Test]
        public void T30_EmptyKey_NeverCallsInnerLimiter()
        {
            var inner = new Mock<AssetManagement.Application.Contracts.Security.IDistributedRateLimiter>();
            var limiter = new AssistantRateLimiter(inner.Object);
            Assert.IsFalse(limiter.TryAcquireTurn(0, "user", 10, 100));
            Assert.IsFalse(limiter.TryAcquireTurn(1, " ", 10, 100));
            inner.Verify(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<System.TimeSpan>()), Times.Never());
        }

        [Test]
        public void T30_ValidKey_CallsInnerLimiter()
        {
            var inner = new Mock<AssetManagement.Application.Contracts.Security.IDistributedRateLimiter>();
            inner.Setup(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<System.TimeSpan>())).Returns(true);
            var limiter = new AssistantRateLimiter(inner.Object);
            Assert.IsTrue(limiter.TryAcquireTurn(13, "user-a", 30, 200));
        }
    }
}