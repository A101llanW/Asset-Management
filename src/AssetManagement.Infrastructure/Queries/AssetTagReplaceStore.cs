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
    /// <summary>Replace tag: list Spare Tags room rows and swap in one locked transaction. No schema change.</summary>
    public class AssetTagReplaceStore : IAssetTagReplaceStore
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public AssetTagReplaceStore(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public IList<AssetTagSpareCandidate> ListSpareTags(int organizationId, string search, ICollection<int> departmentIds, bool bypassScope)
        {
            var result = new List<AssetTagSpareCandidate>();
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT a.[Id], a.[AssetTag], a.[AssetName], a.[DepartmentId], d.[Name]
FROM [dbo].[Asset] a
INNER JOIN [dbo].[Department] d ON d.[Id] = a.[DepartmentId]
WHERE a.[OrganizationId] = @Org
  AND a.[IsActive] = 1
  AND a.[CurrentStatus] <> @Retired
  AND a.[CurrentStatus] <> @Disposed
  AND UPPER(LTRIM(RTRIM(d.[Name]))) = UPPER(@Spare)
  AND a.[AssetTag] IS NOT NULL AND LTRIM(RTRIM(a.[AssetTag])) <> N''";
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@Retired", SqlDbType.Int).Value = (int)AssetStatus.Retired;
                command.Parameters.Add("@Disposed", SqlDbType.Int).Value = (int)AssetStatus.Disposed;
                command.Parameters.Add("@Spare", SqlDbType.NVarChar, 200).Value = AssetTagReplaceRules.SpareRoomName;

                if (!bypassScope)
                {
                    var ids = departmentIds == null ? new int[0] : new List<int>(departmentIds).ToArray();
                    if (ids.Length == 0)
                    {
                        return result;
                    }

                    var names = new List<string>();
                    for (var i = 0; i < ids.Length; i++)
                    {
                        names.Add("@d" + i);
                        command.Parameters.Add("@d" + i, SqlDbType.Int).Value = ids[i];
                    }

                    command.CommandText += " AND a.[DepartmentId] IN (" + string.Join(",", names) + ")";
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    command.CommandText += " AND (a.[AssetTag] LIKE @Search OR a.[AssetName] LIKE @Search)";
                    command.Parameters.Add("@Search", SqlDbType.NVarChar, 80).Value = "%" + EscapeLike(search.Trim()) + "%";
                }

                command.CommandText += " ORDER BY a.[AssetTag]";
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new AssetTagSpareCandidate
                        {
                            AssetId = reader.GetInt32(0),
                            AssetTag = reader.IsDBNull(1) ? null : reader.GetString(1),
                            AssetName = reader.IsDBNull(2) ? null : reader.GetString(2),
                            DepartmentId = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3),
                            DepartmentName = reader.IsDBNull(4) ? null : reader.GetString(4)
                        });
                    }
                }
            }

            return result;
        }

        public AssetTagReplaceOutcome Apply(int organizationId, int assetId, int spareAssetId, string expectedCurrentTag, string actorUserId)
        {
            var outcome = new AssetTagReplaceOutcome { AssetId = assetId, SpareAssetId = spareAssetId };
            using (var connection = Open())
            using (var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted))
            {
                try
                {
                    AcquireTenantLock(connection, tx, organizationId);

                    string currentTag;
                    int? assetDept;
                    int assetStatus;
                    bool assetActive;
                    if (!ReadAsset(connection, tx, organizationId, assetId, out currentTag, out assetDept, out assetStatus, out assetActive)
                        || !assetActive
                        || assetStatus == (int)AssetStatus.Retired
                        || assetStatus == (int)AssetStatus.Disposed)
                    {
                        tx.Rollback();
                        outcome.Message = "This asset cannot take a replacement tag.";
                        return outcome;
                    }

                    if (!AssetTagReplaceRules.CurrentTagMatches(expectedCurrentTag, currentTag))
                    {
                        tx.Rollback();
                        outcome.Message = "The current tag you typed does not match this asset.";
                        return outcome;
                    }

                    string spareTag;
                    int? spareDept;
                    int spareStatus;
                    bool spareActive;
                    if (!ReadAsset(connection, tx, organizationId, spareAssetId, out spareTag, out spareDept, out spareStatus, out spareActive)
                        || !spareActive
                        || spareAssetId == assetId)
                    {
                        tx.Rollback();
                        outcome.Message = AssetTagReplaceRules.ConcurrentSpareMessage;
                        return outcome;
                    }

                    if (!SpareRoomStillHoldsTag(connection, tx, organizationId, spareAssetId, spareTag))
                    {
                        tx.Rollback();
                        outcome.Message = AssetTagReplaceRules.ConcurrentSpareMessage;
                        return outcome;
                    }

                    if (TagTaken(connection, tx, organizationId, spareTag, assetId, spareAssetId))
                    {
                        tx.Rollback();
                        outcome.Message = AssetTagReplaceRules.ConcurrentSpareMessage;
                        return outcome;
                    }

                    var archived = AssetTagReplaceRules.ArchivedSpareTag(spareTag, spareAssetId);
                    Exec(connection, tx,
                        "UPDATE [dbo].[Asset] SET [AssetTag] = @New, [UpdatedAt] = GETUTCDATE() WHERE [Id] = @Id AND [OrganizationId] = @Org",
                        P("@New", SqlDbType.NVarChar, spareTag, 60),
                        P("@Id", SqlDbType.Int, assetId),
                        P("@Org", SqlDbType.Int, organizationId));
                    Exec(connection, tx,
                        "UPDATE [dbo].[Asset] SET [IsActive] = 0, [AssetTag] = @Archived, [UpdatedAt] = GETUTCDATE() WHERE [Id] = @Id AND [OrganizationId] = @Org AND [IsActive] = 1",
                        P("@Archived", SqlDbType.NVarChar, archived, 60),
                        P("@Id", SqlDbType.Int, spareAssetId),
                        P("@Org", SqlDbType.Int, organizationId));

                    var batchId = Convert.ToInt32(Scalar(connection, tx,
                        "INSERT INTO [dbo].[AssetTagRenameBatch] ([OrganizationId],[ScopeDepartmentId],[ScopeLabel],[AssetCount],[Status],[AppliedById],[AppliedAt]) OUTPUT INSERTED.[Id] VALUES (@Org,@Scope,@Label,1,@Status,@Actor,SYSUTCDATETIME())",
                        P("@Org", SqlDbType.Int, organizationId),
                        P("@Scope", SqlDbType.Int, assetDept.HasValue ? (object)assetDept.Value : DBNull.Value),
                        P("@Label", SqlDbType.NVarChar, "Replace tag", 400),
                        P("@Status", SqlDbType.NVarChar, AssetTagReplaceRules.BatchStatus, 20),
                        P("@Actor", SqlDbType.NVarChar, (object)actorUserId ?? DBNull.Value, 128)));

                    Exec(connection, tx,
                        "INSERT INTO [dbo].[AssetTagAlias] ([OrganizationId],[AssetId],[BatchId],[AliasTag],[NewTag],[IsActive],[CreatedAt]) VALUES (@Org,@Id,@Batch,@Old,@New,1,SYSUTCDATETIME())",
                        P("@Org", SqlDbType.Int, organizationId),
                        P("@Id", SqlDbType.Int, assetId),
                        P("@Batch", SqlDbType.Int, batchId),
                        P("@Old", SqlDbType.NVarChar, currentTag, 60),
                        P("@New", SqlDbType.NVarChar, spareTag, 60));

                    tx.Commit();
                    outcome.Success = true;
                    outcome.OldTag = currentTag;
                    outcome.NewTag = spareTag;
                    outcome.BatchId = batchId;
                    outcome.Message = "Tag replaced. The old tag still finds this asset.";
                    return outcome;
                }
                catch
                {
                    SafeRollback(tx);
                    throw;
                }
            }
        }

        private static bool ReadAsset(SqlConnection connection, SqlTransaction tx, int organizationId, int assetId, out string tag, out int? departmentId, out int status, out bool isActive)
        {
            tag = null;
            departmentId = null;
            status = 0;
            isActive = false;
            using (var command = Command(connection, tx,
                "SELECT [AssetTag], [DepartmentId], [CurrentStatus], [IsActive] FROM [dbo].[Asset] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = @Id AND [OrganizationId] = @Org",
                P("@Id", SqlDbType.Int, assetId), P("@Org", SqlDbType.Int, organizationId)))
            using (var reader = command.ExecuteReader())
            {
                if (!reader.Read())
                {
                    return false;
                }

                tag = reader.IsDBNull(0) ? null : reader.GetString(0);
                departmentId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1);
                status = reader.GetInt32(2);
                isActive = reader.GetBoolean(3);
                return true;
            }
        }

        private static bool SpareRoomStillHoldsTag(SqlConnection connection, SqlTransaction tx, int organizationId, int spareAssetId, string spareTag)
        {
            var count = Scalar(connection, tx, @"
SELECT COUNT(*)
FROM [dbo].[Asset] a WITH (UPDLOCK, HOLDLOCK)
INNER JOIN [dbo].[Department] d ON d.[Id] = a.[DepartmentId]
WHERE a.[Id] = @Id AND a.[OrganizationId] = @Org AND a.[IsActive] = 1
  AND a.[AssetTag] = @Tag
  AND UPPER(LTRIM(RTRIM(d.[Name]))) = UPPER(@Spare)",
                P("@Id", SqlDbType.Int, spareAssetId),
                P("@Org", SqlDbType.Int, organizationId),
                P("@Tag", SqlDbType.NVarChar, spareTag, 60),
                P("@Spare", SqlDbType.NVarChar, AssetTagReplaceRules.SpareRoomName, 200));
            return Convert.ToInt32(count) > 0;
        }

        private static bool TagTaken(SqlConnection connection, SqlTransaction tx, int organizationId, string tag, int exceptAssetId, int exceptSpareId)
        {
            var count = Scalar(connection, tx, @"
SELECT (SELECT COUNT(*) FROM [dbo].[Asset] WITH (UPDLOCK, HOLDLOCK) WHERE [OrganizationId] = @Org AND [AssetTag] = @Tag AND [Id] <> @ExAsset AND [Id] <> @ExSpare)
     + (SELECT COUNT(*) FROM [dbo].[AssetTagAlias] WITH (UPDLOCK, HOLDLOCK) WHERE [OrganizationId] = @Org AND [IsActive] = 1 AND [AliasTag] = @Tag)",
                P("@Org", SqlDbType.Int, organizationId),
                P("@Tag", SqlDbType.NVarChar, tag, 60),
                P("@ExAsset", SqlDbType.Int, exceptAssetId),
                P("@ExSpare", SqlDbType.Int, exceptSpareId));
            return Convert.ToInt32(count) > 0;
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
