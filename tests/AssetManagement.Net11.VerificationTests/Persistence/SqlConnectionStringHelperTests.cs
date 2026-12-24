using AssetManagement.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using NUnit.Framework;

namespace AssetManagement.Net11.VerificationTests.Persistence
{
    [TestFixture]
    public class SqlConnectionStringHelperTests
    {
        [Test]
        public void ApplyLegacyEncryptDefault_WithoutEncryptKeyword_SetsEncryptFalse()
        {
            const string cs = "Data Source=localhost;Initial Catalog=AssetDb;Integrated Security=True";

            var normalized = SqlConnectionStringHelper.ApplyLegacyEncryptDefault(cs);
            var builder = new SqlConnectionStringBuilder(normalized);

            Assert.IsFalse(builder.Encrypt);
        }

        [Test]
        public void ApplyLegacyEncryptDefault_ExplicitEncryptTrue_Preserved()
        {
            const string cs = "Data Source=localhost;Initial Catalog=AssetDb;Encrypt=True;Trust Server Certificate=True";

            var normalized = SqlConnectionStringHelper.ApplyLegacyEncryptDefault(cs);
            var builder = new SqlConnectionStringBuilder(normalized);

            Assert.IsTrue(builder.Encrypt);
        }

        [Test]
        public void ApplyLegacyEncryptDefault_ExplicitEncryptFalse_Preserved()
        {
            const string cs = "Data Source=localhost;Initial Catalog=AssetDb;Encrypt=False";

            var normalized = SqlConnectionStringHelper.ApplyLegacyEncryptDefault(cs);
            var builder = new SqlConnectionStringBuilder(normalized);

            Assert.IsFalse(builder.Encrypt);
        }
    }
}