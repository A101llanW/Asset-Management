using AssetManagement.Application.Services.Assistant.Security;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantRedactorTests
    {
        [Test]
        public void Redactor_StripsAuthorizationAndTokens()
        {
            var redactor = new AssistantRedactor();
            var output = redactor.Redact("Authorization: Bearer secret-token __RequestVerificationToken=abc confirmationToken=raw");
            StringAssert.DoesNotContain("secret-token", output);
            StringAssert.DoesNotContain("abc", output);
            StringAssert.Contains("[redacted]", output);
        }

        [Test]
        public void Redactor_StripsConnectionStringPassword()
        {
            var redactor = new AssistantRedactor();
            var output = redactor.Redact("Server=.;Password=SuperSecret;");
            StringAssert.DoesNotContain("SuperSecret", output);
        }
    }
}