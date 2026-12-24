using System;
using System.Data;
using Microsoft.Data.SqlClient;
using AssetManagement.Application.Contracts;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Persistence
{
    public class ApprovalReminderSentLogStore : IApprovalReminderSentLogStore
    {
        public const string TableName = "ApprovalReminderSentLog";

        private readonly ISqlConnectionFactory _connectionFactory;

        public ApprovalReminderSentLogStore(ISqlConnectionFactory connectionFactory)
        {
            if (connectionFactory == null)
            {
                throw new ArgumentNullException("connectionFactory");
            }

            _connectionFactory = connectionFactory;
        }

        public bool IsAvailable()
        {
            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.ApprovalReminderSentLog', N'U') IS NULL THEN 0 ELSE 1 END";
                connection.Open();
                return Convert.ToInt32(command.ExecuteScalar()) == 1;
            }
        }

        public bool HasSent(int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex)
        {
            if (!IsAvailable())
            {
                return false;
            }

            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT TOP 1 1
FROM [dbo].[ApprovalReminderSentLog]
WHERE [OrganizationId] = @Org
  AND [ItemType] = @ItemType
  AND [ItemId] = @ItemId
  AND [StageNumber] = @Stage
  AND [RecipientUserId] = @Recipient
  AND [PeriodIndex] = @Period;";
                AddParams(command, organizationId, itemType, itemId, stageNumber, recipientUserId, periodIndex, null, null);
                connection.Open();
                var value = command.ExecuteScalar();
                return value != null && value != DBNull.Value;
            }
        }

        public void Record(int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex, int reminderDays, DateTime sentAtUtc)
        {
            if (!IsAvailable())
            {
                throw new InvalidOperationException("ApprovalReminderSentLog is not available (migration 115 has not been applied).");
            }

            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
IF NOT EXISTS (
    SELECT 1 FROM [dbo].[ApprovalReminderSentLog]
    WHERE [OrganizationId] = @Org AND [ItemType] = @ItemType AND [ItemId] = @ItemId
      AND [StageNumber] = @Stage AND [RecipientUserId] = @Recipient AND [PeriodIndex] = @Period)
BEGIN
    INSERT INTO [dbo].[ApprovalReminderSentLog]
        ([OrganizationId], [ItemType], [ItemId], [StageNumber], [RecipientUserId], [PeriodIndex], [ReminderDays], [SentAt])
    VALUES (@Org, @ItemType, @ItemId, @Stage, @Recipient, @Period, @Days, @SentAt);
END";
                AddParams(command, organizationId, itemType, itemId, stageNumber, recipientUserId, periodIndex, reminderDays, sentAtUtc);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        private static void AddParams(SqlCommand command, int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex, int? reminderDays, DateTime? sentAtUtc)
        {
            command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
            command.Parameters.Add("@ItemType", SqlDbType.NVarChar, 40).Value = itemType ?? (object)DBNull.Value;
            command.Parameters.Add("@ItemId", SqlDbType.Int).Value = itemId;
            command.Parameters.Add("@Stage", SqlDbType.Int).Value = stageNumber;
            command.Parameters.Add("@Recipient", SqlDbType.NVarChar, 256).Value = recipientUserId ?? (object)DBNull.Value;
            command.Parameters.Add("@Period", SqlDbType.Int).Value = periodIndex;
            if (reminderDays.HasValue)
            {
                command.Parameters.Add("@Days", SqlDbType.Int).Value = reminderDays.Value;
            }

            if (sentAtUtc.HasValue)
            {
                command.Parameters.Add("@SentAt", SqlDbType.DateTime2).Value = sentAtUtc.Value;
            }
        }
    }
}