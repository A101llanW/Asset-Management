using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace AssetManagement.Infrastructure.Persistence
{
    /// <summary>
    /// Normalizes SQL connection strings for Microsoft.Data.SqlClient 6.x legacy compatibility.
    /// </summary>
    public static class SqlConnectionStringHelper
    {
        private static readonly Regex EncryptKeyPattern = new Regex(
            @"(^|;)\s*Encrypt\s*=",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// SqlClient 6.x treats omitted <c>Encrypt</c> as <c>true</c>. Historically this app used implicit encryption off.
        /// When the connection string does not explicitly specify <c>Encrypt</c>, sets <c>Encrypt=false</c>.
        /// Explicit <c>Encrypt=true</c> or <c>Encrypt=false</c> in the source string are preserved.
        /// </summary>
        public static string ApplyLegacyEncryptDefault(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return connectionString;
            }

            var builder = new SqlConnectionStringBuilder(connectionString);
            if (!SpecifiesEncryptKeyword(connectionString))
            {
                builder.Encrypt = false;
            }

            return builder.ConnectionString;
        }

        internal static bool SpecifiesEncryptKeyword(string connectionString)
        {
            return !string.IsNullOrWhiteSpace(connectionString) && EncryptKeyPattern.IsMatch(connectionString);
        }
    }
}