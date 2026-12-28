using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Enums;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Queries
{
    /// <summary>Retire and reuse tags (migration 118). Parks the stored tag and records AssetTagHistory.</summary>
    public class AssetTagHistoryStore : IAssetTagHistoryStore
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public AssetTagHistoryStore(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public AssetTagRetireOutcome Retire(int organizationId, int assetId, string reasonCode, string reasonNote, string actorUserId, string actorName)
        {
            var outcome = new AssetTagRetireOutcome { AssetId = assetId };
            using (var connection = Open())
            using (var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted))
            {
                try
                {
                    AcquireTenantLock(connection, tx, organizationId);
                    string currentTag;
                    int status;
                    bool isActive;
                    if (!ReadAsset(connection, tx, organizationId, assetId, out currentTag, out status, out isActive) || !isActive)
                    {
                        tx.Rollback();
                        outcome.Message = "Asset not found.";
                        return outcome;
                    }

                    if (status == (int)AssetStatus.Retired || status == (int)AssetStatus.Disposed)
                    {
                        tx.Rollback();
                        outcome.Message = "This asset is already retired or disposed.";
                        return outcome;
                    }

                    if (string.IsNullOrWhiteSpace(currentTag) || AssetTagRetireRules.IsParkedTag(currentTag))
                    {
                        tx.Rollback();
                        outcome.Message = "This asset has no live tag to retire.";
                        return outcome;
                    }

                    var parked = AssetTagRetireRules.ParkedTag(currentTag, assetId);
                    Exec(connection, tx,
                        "UPDATE [dbo].[Asset] SET [AssetTag] = @Parked, [CurrentStatus] = @Status, [UpdatedAt] = GETUTCDATE() WHERE [Id] = @Id AND [OrganizationId] = @Org",
                        P("@Parked", SqlDbType.NVarChar, parked, 60),
                        P("@Status", SqlDbType.Int, (int)AssetStatus.Retired),
                        P("@Id", SqlDbType.Int, assetId),
                        P("@Org", SqlDbType.Int, organizationId));

                    var historyId = Convert.ToInt32(Scalar(connection, tx, @"
INSERT INTO [dbo].[AssetTagHistory]
    ([OrganizationId],[AssetId],[OriginalTag],[ParkedTag],[ReasonCode],[ReasonNote],[ActorUserId],[ActorName],[OccurredAt],[EventType],[ReusedByAssetId])
OUTPUT INSERTED.[Id]
VALUES (@Org,@Id,@Original,@Parked,@Reason,@Note,@Actor,@ActorName,SYSUTCDATETIME(),@Event,NULL)",
                        P("@Org", SqlDbType.Int, organizationId),
                        P("@Id", SqlDbType.Int, assetId),
                        P("@Original", SqlDbType.NVarChar, currentTag.Trim(), 60),
                        P("@Parked", SqlDbType.NVarChar, parked, 60),
                        P("@Reason", SqlDbType.NVarChar, reasonCode, 40),
                        P("@Note", SqlDbType.NVarChar, string.IsNullOrWhiteSpace(reasonNote) ? (object)DBNull.Value : reasonNote.Trim(), 300),
                        P("@Actor", SqlDbType.NVarChar, (object)actorUserId ?? DBNull.Value, 128),
                        P("@ActorName", SqlDbType.NVarChar, (object)actorName ?? DBNull.Value, 200),
                        P("@Event", SqlDbType.NVarChar, AssetTagRetireRules.EventRetired, 20)));

                    tx.Commit();
                    outcome.Success = true;
                    outcome.OriginalTag = currentTag.Trim();
                    outcome.ParkedTag = parked;
                    outcome.HistoryId = historyId;
                    outcome.Message = "Asset retired. Tag " + currentTag.Trim() + " is free to reuse.";
                    return outcome;
                }
                catch
                {
                    SafeRollback(tx);
                    throw;
                }
            }
        }

        public void MarkReused(int organizationId, string tag, int newAssetId)
        {
            if (string.IsNullOrWhiteSpace(tag) || newAssetId <= 0)
            {
                return;
            }

            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
UPDATE h
SET h.[ReusedByAssetId] = @NewId
FROM [dbo].[AssetTagHistory] h
INNER JOIN (
    SELECT TOP 1 [Id]
    FROM [dbo].[AssetTagHistory]
    WHERE [OrganizationId] = @Org
      AND [OriginalTag] = @Tag
      AND [EventType] = @Event
      AND [ReusedByAssetId] IS NULL
      AND [AssetId] <> @NewId
    ORDER BY [Id] DESC
) latest ON latest.[Id] = h.[Id]";
                command.Parameters.Add("@NewId", SqlDbType.Int).Value = newAssetId;
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@Tag", SqlDbType.NVarChar, 60).Value = tag.Trim();
                command.Parameters.Add("@Event", SqlDbType.NVarChar, 20).Value = AssetTagRetireRules.EventRetired;
                command.ExecuteNonQuery();
            }
        }

        public int? FindRetiredAssetIdForCurrentTag(int organizationId, int currentAssetId, string currentTag)
        {
            if (string.IsNullOrWhiteSpace(currentTag))
            {
                return null;
            }

            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT TOP 1 [AssetId]
FROM [dbo].[AssetTagHistory]
WHERE [OrganizationId] = @Org
  AND [OriginalTag] = @Tag
  AND [EventType] = @Event
  AND [AssetId] <> @Current
  AND ([ReusedByAssetId] = @Current OR [ReusedByAssetId] IS NULL)
ORDER BY CASE WHEN [ReusedByAssetId] = @Current THEN 0 ELSE 1 END, [Id] DESC";
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@Tag", SqlDbType.NVarChar, 60).Value = currentTag.Trim();
                command.Parameters.Add("@Event", SqlDbType.NVarChar, 20).Value = AssetTagRetireRules.EventRetired;
                command.Parameters.Add("@Current", SqlDbType.Int).Value = currentAssetId;
                var value = command.ExecuteScalar();
                if (value == null || value == DBNull.Value)
                {
                    return null;
                }

                return Convert.ToInt32(value);
            }
        }

        public AssetTagRetiredListPage SearchRetired(int organizationId, string search, int skip, int take)
        {
            if (take <= 0)
            {
                take = 10;
            }

            if (skip < 0)
            {
                skip = 0;
            }

            var page = new AssetTagRetiredListPage
            {
                Items = new List<AssetTagHistoryRow>(),
                Skip = skip,
                Take = take
            };

            using (var connection = Open())
            {
                using (var count = connection.CreateCommand())
                {
                    count.CommandText = ListSql(true, search);
                    BindSearch(count, organizationId, search);
                    page.TotalCount = Convert.ToInt32(count.ExecuteScalar());
                }

                using (var command = connection.CreateCommand())
                {
                    command.CommandText = ListSql(false, search);
                    BindSearch(command, organizationId, search);
                    command.Parameters.Add("@Skip", SqlDbType.Int).Value = skip;
                    command.Parameters.Add("@Take", SqlDbType.Int).Value = take;
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            page.Items.Add(ReadRow(reader));
                        }
                    }
                }
            }

            return page;
        }

        public AssetTagHistoryRow GetRetired(int organizationId, int assetId)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = SelectRowSql() + @"
WHERE h.[OrganizationId] = @Org AND h.[AssetId] = @Id AND h.[EventType] = @Event
ORDER BY h.[Id] DESC";
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@Id", SqlDbType.Int).Value = assetId;
                command.Parameters.Add("@Event", SqlDbType.NVarChar, 20).Value = AssetTagRetireRules.EventRetired;
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return ReadRow(reader);
                    }
                }
            }

            return null;
        }

        private static string ListSql(bool countOnly, string search)
        {
            var sql = countOnly
                ? "SELECT COUNT(*) FROM [dbo].[AssetTagHistory] h INNER JOIN [dbo].[Asset] a ON a.[Id] = h.[AssetId] LEFT JOIN [dbo].[Department] d ON d.[Id] = a.[DepartmentId] "
                : SelectRowSql();
            sql += " WHERE h.[OrganizationId] = @Org AND h.[EventType] = @Event";
            if (!string.IsNullOrWhiteSpace(search))
            {
                sql += @" AND (
    h.[OriginalTag] LIKE @Search
    OR h.[OriginalTag] LIKE @Prefix
    OR a.[AssetName] LIKE @Search
    OR a.[SerialNumber] LIKE @Search
    OR d.[Name] LIKE @Search
    OR h.[ReasonCode] LIKE @Search
    OR h.[ReasonNote] LIKE @Search
)";
            }

            if (!countOnly)
            {
                sql += " ORDER BY h.[OccurredAt] DESC, h.[Id] DESC OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY";
            }

            return sql;
        }

        private static string SelectRowSql()
        {
            return @"
SELECT h.[Id], h.[OrganizationId], h.[AssetId], h.[OriginalTag], h.[ParkedTag], h.[ReasonCode], h.[ReasonNote],
       h.[ActorUserId], h.[ActorName], h.[OccurredAt], h.[EventType], h.[ReusedByAssetId],
       a.[AssetName], a.[SerialNumber], a.[DepartmentId], d.[Name],
       reused.[AssetName], reused.[AssetTag]
FROM [dbo].[AssetTagHistory] h
INNER JOIN [dbo].[Asset] a ON a.[Id] = h.[AssetId]
LEFT JOIN [dbo].[Department] d ON d.[Id] = a.[DepartmentId]
LEFT JOIN [dbo].[Asset] reused ON reused.[Id] = h.[ReusedByAssetId]
";
        }

        private static void BindSearch(SqlCommand command, int organizationId, string search)
        {
            command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
            command.Parameters.Add("@Event", SqlDbType.NVarChar, 20).Value = AssetTagRetireRules.EventRetired;
            if (!string.IsNullOrWhiteSpace(search))
            {
                var trimmed = search.Trim();
                command.Parameters.Add("@Search", SqlDbType.NVarChar, 80).Value = "%" + EscapeLike(trimmed) + "%";
                command.Parameters.Add("@Prefix", SqlDbType.NVarChar, 80).Value = EscapeLike(trimmed) + "%";
            }
        }

        private static AssetTagHistoryRow ReadRow(SqlDataReader reader)
        {
            return new AssetTagHistoryRow
            {
                Id = reader.GetInt32(0),
                OrganizationId = reader.GetInt32(1),
                AssetId = reader.GetInt32(2),
                OriginalTag = reader.IsDBNull(3) ? null : reader.GetString(3),
                ParkedTag = reader.IsDBNull(4) ? null : reader.GetString(4),
                ReasonCode = reader.IsDBNull(5) ? null : reader.GetString(5),
                ReasonNote = reader.IsDBNull(6) ? null : reader.GetString(6),
                ActorUserId = reader.IsDBNull(7) ? null : reader.GetString(7),
                ActorName = reader.IsDBNull(8) ? null : reader.GetString(8),
                OccurredAt = reader.GetDateTime(9),
                EventType = reader.IsDBNull(10) ? null : reader.GetString(10),
                ReusedByAssetId = reader.IsDBNull(11) ? (int?)null : reader.GetInt32(11),
                AssetName = reader.IsDBNull(12) ? null : reader.GetString(12),
                SerialNumber = reader.IsDBNull(13) ? null : reader.GetString(13),
                DepartmentId = reader.IsDBNull(14) ? (int?)null : reader.GetInt32(14),
                DepartmentName = reader.IsDBNull(15) ? null : reader.GetString(15),
                ReusedByAssetName = reader.IsDBNull(16) ? null : reader.GetString(16),
                ReusedByAssetTag = reader.IsDBNull(17) ? null : reader.GetString(17)
            };
        }

        private static bool ReadAsset(SqlConnection connection, SqlTransaction tx, int organizationId, int assetId, out string tag, out int status, out bool isActive)
        {
            tag = null;
            status = 0;
            isActive = false;
            using (var command = Command(connection, tx,
                "SELECT [AssetTag], [CurrentStatus], [IsActive] FROM [dbo].[Asset] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = @Id AND [OrganizationId] = @Org",
                P("@Id", SqlDbType.Int, assetId), P("@Org", SqlDbType.Int, organizationId)))
            using (var reader = command.ExecuteReader())
            {
                if (!reader.Read())
                {
                    return false;
                }

                tag = reader.IsDBNull(0) ? null : reader.GetString(0);
                status = reader.GetInt32(1);
                isActive = reader.GetBoolean(2);
                return true;
            }
        }

        private SqlConnection Open()
        {
            var connection = _connectionFactory.CreateConnection();
            connection.Open();
            return connection;
        }

        private static void AcquireTenantLock(SqlConnection connection, SqlTransaction tx, int organizationId)
        {
            using (var command = Command(connection, tx, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource = @Res, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000; SELECT @r;",
                P("@Res", SqlDbType.NVarChar, "AssetTagRename:" + organizationId, 255)))
            {
                var result = Convert.ToInt32(command.ExecuteScalar());
                if (result < 0)
                {
                    throw new InvalidOperationException("Another tag change is running for this organisation. Try again in a moment.");
                }
            }
        }

        private static SqlParameter P(string name, SqlDbType type, object value, int size = 0)
        {
            var p = size > 0 ? new SqlParameter(name, type, size) : new SqlParameter(name, type);
            p.Value = value ?? DBNull.Value;
            return p;
        }

        private static SqlCommand Command(SqlConnection connection, SqlTransaction tx, string sql, params SqlParameter[] parameters)
        {
            var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = sql;
            command.CommandTimeout = 120;
            command.Parameters.AddRange(parameters);
            return command;
        }

        private static object Scalar(SqlConnection connection, SqlTransaction tx, string sql, params SqlParameter[] parameters)
        {
            using (var command = Command(connection, tx, sql, parameters))
            {
                var value = command.ExecuteScalar();
                return value == DBNull.Value ? null : value;
            }
        }

        private static void Exec(SqlConnection connection, SqlTransaction tx, string sql, params SqlParameter[] parameters)
        {
            using (var command = Command(connection, tx, sql, parameters))
            {
                command.ExecuteNonQuery();
            }
        }

        private static void SafeRollback(SqlTransaction tx)
        {
            try
            {
                if (tx.Connection != null)
                {
                    tx.Rollback();
                }
            }
            catch (InvalidOperationException)
            {
            }
        }

        private static string EscapeLike(string value)
        {
            return (value ?? string.Empty).Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
        }
    }
}
