using Microsoft.Data.SqlClient;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Queries
{
    /// <summary>
    /// Linked items (migration 114): true only when both tables exist on this database. Until 114 runs, the link
    /// screens say so, reports / the grouped list / search behave exactly as before, and no SQL touches the tables.
    /// "Present" is cached for the app domain; "missing" is re-checked every 60 seconds (OptionalTableProbe).
    /// </summary>
    public class AssetSubTypeLinkAvailability : IAssetSubTypeLinkAvailability
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public AssetSubTypeLinkAvailability(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public bool IsAvailable()
        {
            if (_connectionFactory == null)
            {
                return false;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                return TablesExist(connection);
            }
        }

        /// <summary>Both migration-114 tables exist (uses the caller's open connection).</summary>
        public static bool TablesExist(SqlConnection connection)
        {
            return connection != null
                && OptionalTableProbe.Exists(connection, null, AssetSubTypeLinkRules.GroupTable)
                && OptionalTableProbe.Exists(connection, null, AssetSubTypeLinkRules.MemberTable);
        }

        /// <summary>LEFT JOINs that put the asset's linked item (if any) on alias lg; alias a is the asset.</summary>
        internal const string LinkJoinSql = @"
LEFT JOIN [AssetSubTypeLinkMember] lm ON lm.[AssetSubTypeId] = a.[AssetSubTypeId] AND lm.[OrganizationId] = a.[OrganizationId]
LEFT JOIN [AssetSubTypeLinkGroup] lg ON lg.[Id] = lm.[GroupId] AND lg.[OrganizationId] = a.[OrganizationId] AND lg.[IsActive] = 1";
    }
}
