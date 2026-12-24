using System.Configuration;
using Microsoft.Data.SqlClient;

namespace AssetManagement.Infrastructure.Persistence
{
    public class SqlConnectionFactory : ISqlConnectionFactory
    {
        private readonly string _connectionString;

        public SqlConnectionFactory()
            : this("AssetManagementConnection")
        {
        }

        public SqlConnectionFactory(string connectionStringName)
        {
            var raw = ConfigurationManager.ConnectionStrings[connectionStringName].ConnectionString;
            _connectionString = SqlConnectionStringHelper.ApplyLegacyEncryptDefault(raw);
        }

        public SqlConnection CreateConnection()
        {
            return new SqlConnection(_connectionString);
        }
    }
}
