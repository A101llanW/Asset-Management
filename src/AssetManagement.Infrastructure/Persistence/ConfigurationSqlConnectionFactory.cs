using Microsoft.Extensions.Configuration;

namespace AssetManagement.Infrastructure.Persistence
{
    /// <summary>
    /// Resolves SQL connection strings from <see cref="IConfiguration"/> (ASP.NET Core host).
    /// Applies the same legacy Encrypt default as <see cref="SqlConnectionFactory"/>.
    /// </summary>
    public sealed class ConfigurationSqlConnectionFactory : ISqlConnectionFactory
    {
        private readonly string _connectionString;

        public ConfigurationSqlConnectionFactory(IConfiguration configuration)
            : this(configuration, "AssetManagement")
        {
        }

        public ConfigurationSqlConnectionFactory(IConfiguration configuration, string connectionStringKey)
        {
            var raw = configuration.GetConnectionString(connectionStringKey);
            if (string.IsNullOrWhiteSpace(raw))
            {
                raw = configuration.GetConnectionString("AssetManagementConnection");
            }

            _connectionString = SqlConnectionStringHelper.ApplyLegacyEncryptDefault(raw ?? string.Empty);
        }

        public Microsoft.Data.SqlClient.SqlConnection CreateConnection()
        {
            return new Microsoft.Data.SqlClient.SqlConnection(_connectionString);
        }
    }
}