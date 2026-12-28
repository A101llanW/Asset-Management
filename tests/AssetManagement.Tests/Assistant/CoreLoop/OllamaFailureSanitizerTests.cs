using AssetManagement.Application.Services.Assistant.Ollama;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class OllamaFailureSanitizerTests
    {
        [Test]
        public void Redact_StripsSqlConnectionStringFragments()
        {
            var raw = "connect failed Server=db.internal;User ID=sa;Password=Secret!;";
            var redacted = OllamaFailureSanitizer.Redact(raw);
            StringAssert.DoesNotContain("db.internal", redacted);
            StringAssert.DoesNotContain("Secret!", redacted);
            StringAssert.Contains("Server=[redacted]", redacted);
            StringAssert.Contains("User ID=[redacted]", redacted);
            StringAssert.Contains("Password=[redacted]", redacted);
        }

        [Test]
        public void Redact_StripsOdbcStyleDataSourceAndPwd()
        {
            var raw = "ODBC Data Source=PROD;Pwd=s3cret;";
            var redacted = OllamaFailureSanitizer.Redact(raw);
            StringAssert.DoesNotContain("PROD", redacted);
            StringAssert.DoesNotContain("s3cret", redacted);
            StringAssert.Contains("Data Source=[redacted]", redacted);
            StringAssert.Contains("Pwd=[redacted]", redacted);
        }
    }
}