using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Queries
{
    /// <summary>Help and Feedback chat tables from migration 119.</summary>
    public class FeedbackStore : IFeedbackStore
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public FeedbackStore(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public int CreateThread(FeedbackCreateRequest request)
        {
            using (var connection = Open())
            using (var tx = connection.BeginTransaction())
            {
                var now = DateTime.UtcNow;
                int feedbackId;
                using (var command = Command(connection, tx, @"
INSERT INTO [dbo].[Feedback]
    ([OrganizationId],[CreatedById],[CreatedByName],[CreatedByEmail],[FeedbackType],[Status],[Subject],[PageUrl],[UserAgent],
     [CreatedAt],[LastMessageAt],[UserLastReadAt],[AdminLastReadAt],[StatusChangedAt],[StatusChangedById])
OUTPUT INSERTED.[Id]
VALUES (@Org,@User,@Name,@Email,@Type,@Status,@Subject,@Page,@Agent,@Now,@Now,@Now,NULL,NULL,NULL)",
                    P("@Org", SqlDbType.Int, request.OrganizationId),
                    P("@User", SqlDbType.NVarChar, request.CreatedById, 128),
                    P("@Name", SqlDbType.NVarChar, request.CreatedByName, 200),
                    P("@Email", SqlDbType.NVarChar, request.CreatedByEmail, 256),
                    P("@Type", SqlDbType.NVarChar, request.FeedbackType, 20),
                    P("@Status", SqlDbType.NVarChar, FeedbackRules.StatusNew, 20),
                    P("@Subject", SqlDbType.NVarChar, FeedbackRules.SubjectFromBody(request.Body), 200),
                    P("@Page", SqlDbType.NVarChar, FeedbackRules.Truncate(request.PageUrl, FeedbackRules.MaxPageUrlLength), 500),
                    P("@Agent", SqlDbType.NVarChar, FeedbackRules.Truncate(request.UserAgent, FeedbackRules.MaxUserAgentLength), 400),
                    P("@Now", SqlDbType.DateTime2, now)))
                {
                    feedbackId = Convert.ToInt32(command.ExecuteScalar());
                }

                InsertMessage(connection, tx, feedbackId, request.OrganizationId, request.CreatedById, request.CreatedByName, false,
                    request.Body, request.PageUrl, request.UserAgent, request.ScreenshotOriginalName, request.ScreenshotStoredName,
                    request.ScreenshotContentType, request.ScreenshotSizeBytes, now);
                tx.Commit();
                return feedbackId;
            }
        }

        public int AddMessage(FeedbackReplyRequest request)
        {
            using (var connection = Open())
            using (var tx = connection.BeginTransaction())
            {
                var now = DateTime.UtcNow;
                var messageId = InsertMessage(connection, tx, request.FeedbackId, request.OrganizationId, request.AuthorId, request.AuthorName,
                    request.IsFromAdmin, request.Body, request.PageUrl, request.UserAgent, request.ScreenshotOriginalName,
                    request.ScreenshotStoredName, request.ScreenshotContentType, request.ScreenshotSizeBytes, now);
                using (var command = Command(connection, tx,
                    "UPDATE [dbo].[Feedback] SET [LastMessageAt] = @Now WHERE [Id] = @Id",
                    P("@Now", SqlDbType.DateTime2, now),
                    P("@Id", SqlDbType.Int, request.FeedbackId)))
                {
                    command.ExecuteNonQuery();
                }

                tx.Commit();
                return messageId;
            }
        }

        public FeedbackThreadInfo GetThread(int feedbackId)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = ThreadSelect() + " WHERE f.[Id] = @Id";
                command.Parameters.Add("@Id", SqlDbType.Int).Value = feedbackId;
                using (var reader = command.ExecuteReader())
                {
                    return reader.Read() ? ReadThread(reader) : null;
                }
            }
        }

        public IList<FeedbackMessageInfo> GetMessages(int feedbackId)
        {
            var list = new List<FeedbackMessageInfo>();
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = MessageSelect() + " WHERE m.[FeedbackId] = @Id ORDER BY m.[Id]";
                command.Parameters.Add("@Id", SqlDbType.Int).Value = feedbackId;
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadMessage(reader));
                    }
                }
            }

            return list;
        }

        public IList<FeedbackThreadInfo> ListForUser(int organizationId, string userId)
        {
            var list = new List<FeedbackThreadInfo>();
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = ThreadSelect() + " WHERE f.[OrganizationId] = @Org AND f.[CreatedById] = @User ORDER BY f.[LastMessageAt] DESC";
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@User", SqlDbType.NVarChar, 128).Value = userId ?? string.Empty;
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadThread(reader));
                    }
                }
            }

            return list;
        }

        public IList<FeedbackThreadInfo> ListForAdmin(string status, string feedbackType, int? organizationId)
        {
            var list = new List<FeedbackThreadInfo>();
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = ThreadSelect() + " WHERE 1 = 1";
                if (!string.IsNullOrWhiteSpace(status))
                {
                    command.CommandText += " AND f.[Status] = @Status";
                    command.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = status.Trim();
                }

                if (!string.IsNullOrWhiteSpace(feedbackType))
                {
                    command.CommandText += " AND f.[FeedbackType] = @Type";
                    command.Parameters.Add("@Type", SqlDbType.NVarChar, 20).Value = feedbackType.Trim();
                }

                if (organizationId.HasValue)
                {
                    command.CommandText += " AND f.[OrganizationId] = @Org";
                    command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId.Value;
                }

                command.CommandText += " ORDER BY f.[LastMessageAt] DESC";
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadThread(reader));
                    }
                }
            }

            return list;
        }

        public int CountUnreadForUser(int organizationId, string userId)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT COUNT(*)
FROM [dbo].[Feedback] f
WHERE f.[OrganizationId] = @Org AND f.[CreatedById] = @User
  AND EXISTS (
        SELECT 1 FROM [dbo].[FeedbackMessage] m
        WHERE m.[FeedbackId] = f.[Id] AND m.[IsFromAdmin] = 1
          AND (f.[UserLastReadAt] IS NULL OR m.[CreatedAt] > f.[UserLastReadAt])
  )";
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@User", SqlDbType.NVarChar, 128).Value = userId ?? string.Empty;
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        public void MarkUserRead(int feedbackId, int organizationId, string userId)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "UPDATE [dbo].[Feedback] SET [UserLastReadAt] = SYSUTCDATETIME() WHERE [Id] = @Id AND [OrganizationId] = @Org AND [CreatedById] = @User";
                command.Parameters.Add("@Id", SqlDbType.Int).Value = feedbackId;
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@User", SqlDbType.NVarChar, 128).Value = userId ?? string.Empty;
                command.ExecuteNonQuery();
            }
        }

        public void MarkAdminSeen(int feedbackId, string adminUserId)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
UPDATE [dbo].[Feedback]
SET [AdminLastReadAt] = SYSUTCDATETIME(),
    [Status] = CASE WHEN [Status] = N'New' THEN N'Seen' ELSE [Status] END,
    [StatusChangedAt] = CASE WHEN [Status] = N'New' THEN SYSUTCDATETIME() ELSE [StatusChangedAt] END,
    [StatusChangedById] = CASE WHEN [Status] = N'New' THEN @Admin ELSE [StatusChangedById] END
WHERE [Id] = @Id";
                command.Parameters.Add("@Id", SqlDbType.Int).Value = feedbackId;
                command.Parameters.Add("@Admin", SqlDbType.NVarChar, 128).Value = (object)adminUserId ?? DBNull.Value;
                command.ExecuteNonQuery();
            }
        }

        public void SetStatus(int feedbackId, string status, string adminUserId)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "UPDATE [dbo].[Feedback] SET [Status] = @Status, [StatusChangedAt] = SYSUTCDATETIME(), [StatusChangedById] = @Admin WHERE [Id] = @Id";
                command.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = status;
                command.Parameters.Add("@Admin", SqlDbType.NVarChar, 128).Value = (object)adminUserId ?? DBNull.Value;
                command.Parameters.Add("@Id", SqlDbType.Int).Value = feedbackId;
                command.ExecuteNonQuery();
            }
        }

        public void SetMessageEmailAlert(int messageId, string status, string error)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "UPDATE [dbo].[FeedbackMessage] SET [EmailAlertStatus] = @Status, [EmailAlertError] = @Error, [EmailAlertAt] = SYSUTCDATETIME() WHERE [Id] = @Id";
                command.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = (object)status ?? DBNull.Value;
                command.Parameters.Add("@Error", SqlDbType.NVarChar, 400).Value = string.IsNullOrWhiteSpace(error) ? (object)DBNull.Value : FeedbackRules.Truncate(error, 400);
                command.Parameters.Add("@Id", SqlDbType.Int).Value = messageId;
                command.ExecuteNonQuery();
            }
        }

        public FeedbackMessageInfo GetMessage(int messageId)
        {
            using (var connection = Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = MessageSelect() + " WHERE m.[Id] = @Id";
                command.Parameters.Add("@Id", SqlDbType.Int).Value = messageId;
                using (var reader = command.ExecuteReader())
                {
                    return reader.Read() ? ReadMessage(reader) : null;
                }
            }
        }

        private static int InsertMessage(SqlConnection connection, SqlTransaction tx, int feedbackId, int organizationId, string authorId, string authorName,
            bool isFromAdmin, string body, string pageUrl, string userAgent, string originalName, string storedName, string contentType, int? sizeBytes, DateTime now)
        {
            using (var command = Command(connection, tx, @"
INSERT INTO [dbo].[FeedbackMessage]
    ([FeedbackId],[OrganizationId],[AuthorId],[AuthorName],[IsFromAdmin],[Body],[PageUrl],[UserAgent],
     [ScreenshotOriginalName],[ScreenshotStoredName],[ScreenshotContentType],[ScreenshotSizeBytes],[CreatedAt],
     [EmailAlertStatus],[EmailAlertError],[EmailAlertAt])
OUTPUT INSERTED.[Id]
VALUES (@Feedback,@Org,@Author,@Name,@Admin,@Body,@Page,@Agent,@Orig,@Stored,@Content,@Size,@Now,NULL,NULL,NULL)",
                P("@Feedback", SqlDbType.Int, feedbackId),
                P("@Org", SqlDbType.Int, organizationId),
                P("@Author", SqlDbType.NVarChar, authorId, 128),
                P("@Name", SqlDbType.NVarChar, authorName, 200),
                P("@Admin", SqlDbType.Bit, isFromAdmin),
                P("@Body", SqlDbType.NVarChar, body, -1),
                P("@Page", SqlDbType.NVarChar, FeedbackRules.Truncate(pageUrl, FeedbackRules.MaxPageUrlLength), 500),
                P("@Agent", SqlDbType.NVarChar, FeedbackRules.Truncate(userAgent, FeedbackRules.MaxUserAgentLength), 400),
                P("@Orig", SqlDbType.NVarChar, originalName, 200),
                P("@Stored", SqlDbType.NVarChar, storedName, 80),
                P("@Content", SqlDbType.NVarChar, contentType, 80),
                P("@Size", SqlDbType.Int, sizeBytes.HasValue ? (object)sizeBytes.Value : DBNull.Value),
                P("@Now", SqlDbType.DateTime2, now)))
            {
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        private static string ThreadSelect()
        {
            return @"
SELECT f.[Id], f.[OrganizationId], f.[CreatedById], f.[CreatedByName], f.[CreatedByEmail], f.[FeedbackType], f.[Status], f.[Subject],
       f.[PageUrl], f.[UserAgent], f.[CreatedAt], f.[LastMessageAt], f.[UserLastReadAt], f.[AdminLastReadAt], f.[StatusChangedAt], f.[StatusChangedById],
       o.[Name]
FROM [dbo].[Feedback] f
LEFT JOIN [dbo].[Organization] o ON o.[Id] = f.[OrganizationId]";
        }

        private static string MessageSelect()
        {
            return @"
SELECT m.[Id], m.[FeedbackId], m.[OrganizationId], m.[AuthorId], m.[AuthorName], m.[IsFromAdmin], m.[Body], m.[PageUrl], m.[UserAgent],
       m.[ScreenshotOriginalName], m.[ScreenshotStoredName], m.[ScreenshotContentType], m.[ScreenshotSizeBytes], m.[CreatedAt],
       m.[EmailAlertStatus], m.[EmailAlertError], m.[EmailAlertAt]
FROM [dbo].[FeedbackMessage] m";
        }

        private static FeedbackThreadInfo ReadThread(SqlDataReader reader)
        {
            var thread = new FeedbackThreadInfo
            {
                Id = reader.GetInt32(0),
                OrganizationId = reader.GetInt32(1),
                CreatedById = reader.IsDBNull(2) ? null : reader.GetString(2),
                CreatedByName = reader.IsDBNull(3) ? null : reader.GetString(3),
                CreatedByEmail = reader.IsDBNull(4) ? null : reader.GetString(4),
                FeedbackType = reader.IsDBNull(5) ? null : reader.GetString(5),
                Status = reader.IsDBNull(6) ? null : reader.GetString(6),
                Subject = reader.IsDBNull(7) ? null : reader.GetString(7),
                PageUrl = reader.IsDBNull(8) ? null : reader.GetString(8),
                UserAgent = reader.IsDBNull(9) ? null : reader.GetString(9),
                CreatedAt = reader.GetDateTime(10),
                LastMessageAt = reader.GetDateTime(11),
                UserLastReadAt = reader.IsDBNull(12) ? (DateTime?)null : reader.GetDateTime(12),
                AdminLastReadAt = reader.IsDBNull(13) ? (DateTime?)null : reader.GetDateTime(13),
                StatusChangedAt = reader.IsDBNull(14) ? (DateTime?)null : reader.GetDateTime(14),
                StatusChangedById = reader.IsDBNull(15) ? null : reader.GetString(15),
                OrganizationName = reader.IsDBNull(16) ? null : reader.GetString(16)
            };
            return thread;
        }

        private static FeedbackMessageInfo ReadMessage(SqlDataReader reader)
        {
            return new FeedbackMessageInfo
            {
                Id = reader.GetInt32(0),
                FeedbackId = reader.GetInt32(1),
                OrganizationId = reader.GetInt32(2),
                AuthorId = reader.IsDBNull(3) ? null : reader.GetString(3),
                AuthorName = reader.IsDBNull(4) ? null : reader.GetString(4),
                IsFromAdmin = reader.GetBoolean(5),
                Body = reader.IsDBNull(6) ? null : reader.GetString(6),
                PageUrl = reader.IsDBNull(7) ? null : reader.GetString(7),
                UserAgent = reader.IsDBNull(8) ? null : reader.GetString(8),
                ScreenshotOriginalName = reader.IsDBNull(9) ? null : reader.GetString(9),
                ScreenshotStoredName = reader.IsDBNull(10) ? null : reader.GetString(10),
                ScreenshotContentType = reader.IsDBNull(11) ? null : reader.GetString(11),
                ScreenshotSizeBytes = reader.IsDBNull(12) ? (int?)null : reader.GetInt32(12),
                CreatedAt = reader.GetDateTime(13),
                EmailAlertStatus = reader.IsDBNull(14) ? null : reader.GetString(14),
                EmailAlertError = reader.IsDBNull(15) ? null : reader.GetString(15),
                EmailAlertAt = reader.IsDBNull(16) ? (DateTime?)null : reader.GetDateTime(16)
            };
        }

        private SqlConnection Open()
        {
            var connection = _connectionFactory.CreateConnection();
            connection.Open();
            return connection;
        }

        private static SqlParameter P(string name, SqlDbType type, object value, int size = 0)
        {
            SqlParameter p;
            if (size == -1)
            {
                p = new SqlParameter(name, SqlDbType.NVarChar, -1);
            }
            else if (size > 0)
            {
                p = new SqlParameter(name, type, size);
            }
            else
            {
                p = new SqlParameter(name, type);
            }

            p.Value = value ?? DBNull.Value;
            return p;
        }

        private static SqlCommand Command(SqlConnection connection, SqlTransaction tx, string sql, params SqlParameter[] parameters)
        {
            var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = sql;
            command.Parameters.AddRange(parameters);
            return command;
        }
    }
}
