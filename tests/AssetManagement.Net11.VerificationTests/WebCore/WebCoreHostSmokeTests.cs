using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using AssetManagement.Web.Core;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace AssetManagement.Net11.VerificationTests.WebCore
{
    [TestFixture]
    public class WebCoreHostSmokeTests
    {
        [Test]
        public async Task Health_ReturnsOkAndMigrationTag()
        {
            using var factory = new WebApplicationFactory<WebCoreEntryPoint>();
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

            var response = await client.GetAsync("/health").ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            StringAssert.Contains("net11-pr5-di-auth", body);
        }

        [Test]
        public async Task Slice_CurrentUser_ResolvesWithoutError()
        {
            using var factory = new WebApplicationFactory<WebCoreEntryPoint>();
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

            var response = await client.GetAsync("/slice/current-user").ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        }
    }
}