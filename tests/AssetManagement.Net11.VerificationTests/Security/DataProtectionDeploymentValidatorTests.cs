using AssetManagement.Web.Core.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Net11.VerificationTests.Security
{
    [TestFixture]
    public class DataProtectionDeploymentValidatorTests
    {
        [Test]
        public void WarnIfMissingInProduction_Development_DoesNotThrow()
        {
            var env = new Mock<IWebHostEnvironment>();
            env.Setup(x => x.EnvironmentName).Returns(Environments.Development);
            var options = Options.Create(new AssetManagementDataProtectionOptions());

            Assert.DoesNotThrow(() => DataProtectionDeploymentValidator.WarnIfMissingInProduction(env.Object, options));
        }

        [Test]
        public void WarnIfMissingInProduction_Production_EmptyKeyPath_DoesNotThrow()
        {
            var env = new Mock<IWebHostEnvironment>();
            env.Setup(x => x.EnvironmentName).Returns(Environments.Production);
            var options = Options.Create(new AssetManagementDataProtectionOptions { KeyPath = string.Empty });

            Assert.DoesNotThrow(() => DataProtectionDeploymentValidator.WarnIfMissingInProduction(env.Object, options));
        }
    }
}