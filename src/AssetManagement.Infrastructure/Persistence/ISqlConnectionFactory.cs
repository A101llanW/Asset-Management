using Microsoft.Data.SqlClient;

namespace AssetManagement.Infrastructure.Persistence
{
    public interface ISqlConnectionFactory
    {
        SqlConnection CreateConnection();
    }
}
