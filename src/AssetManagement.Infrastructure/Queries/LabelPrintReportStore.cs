using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Queries
{
    public class LabelPrintReportStore : ILabelPrintReportStore
    {
        private const string UserNameSql = "COALESCE(NULLIF(LTRIM(RTRIM(ISNULL(u.[FirstName], N'') + N' ' + ISNULL(u.[LastName], N''))), N''), u.[UserName])";

        private readonly ISqlConnectionFactory _connectionFactory;

        public LabelPrintReportStore(ISqlConnectionFactory connectionFactory)
        {
            if (connectionFactory == null)
            {
                throw new ArgumentNullException("connectionFactory");
            }

            _connectionFactory = connectionFactory;
        }

        public IList<LabelPrintReportEvent> GetEvents(int organizationId, DateTime? fromUtc, DateTime? toUtcExclusive)
        {
            var result = new List<LabelPrintReportEvent>();
            var sql =
                "SELECT al.[Timestamp], al.[ActorUserId], " + UserNameSql + @", al.[Action],
       COALESCE(NULLIF(LTRIM(RTRIM(t.[Name])), N''), N'(Unknown type)')
FROM [dbo].[AuditLog] al
LEFT JOIN [dbo].[Users] u ON u.[Id] = al.[ActorUserId]
LEFT JOIN [dbo].[Asset] a ON a.[OrganizationId] = @Org AND a.[Id] = TRY_CAST(al.[EntityId] AS INT)
LEFT JOIN [dbo].[AssetType] t ON t.[Id] = a.[AssetTypeId]
WHERE al.[OrganizationId] = @Org
  AND al.[EntityType] = N'Asset'
  AND al.[Action] IN (@ActPrint, @ActReprint)
  AND (@FromUtc IS NULL OR al.[Timestamp] >= @FromUtc)
  AND (@ToUtcExclusive IS NULL OR al.[Timestamp] < @ToUtcExclusive)
ORDER BY al.[Timestamp] ASC, al.[Id] ASC;";

            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = sql;
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@ActPrint", SqlDbType.NVarChar, 200).Value = LabelPrintAuditActions.Print;
                command.Parameters.Add("@ActReprint", SqlDbType.NVarChar, 200).Value = LabelPrintAuditActions.Reprint;
                var fromParam = command.Parameters.Add("@FromUtc", SqlDbType.DateTime2);
                fromParam.Value = fromUtc.HasValue ? (object)fromUtc.Value : DBNull.Value;
                var toParam = command.Parameters.Add("@ToUtcExclusive", SqlDbType.DateTime2);
                toParam.Value = toUtcExclusive.HasValue ? (object)toUtcExclusive.Value : DBNull.Value;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var action = reader.IsDBNull(3) ? null : reader.GetString(3);
                        result.Add(new LabelPrintReportEvent
                        {
                            TimestampUtc = DateTime.SpecifyKind(reader.GetDateTime(0), DateTimeKind.Utc),
                            ActorUserId = reader.IsDBNull(1) ? null : reader.GetString(1),
                            ActorName = reader.IsDBNull(2) ? null : reader.GetString(2),
                            Action = action,
                            AssetTypeName = reader.IsDBNull(4) ? null : reader.GetString(4),
                            IsReprint = string.Equals(action, LabelPrintAuditActions.Reprint, StringComparison.OrdinalIgnoreCase)
                        });
                    }
                }
            }

            return result;
        }
    }
}