using System;
using System.Collections.Generic;
using System.Data;
using AssetManagement.Application.Helpers;
using Microsoft.Data.SqlClient;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Identity
{
    public class UserAccountRepository
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public UserAccountRepository(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public void Insert(ApplicationUser user)
        {
            Insert(user, null, null);
        }

        public void Insert(ApplicationUser user, SqlConnection connection, SqlTransaction transaction)
        {
            if (user == null)
            {
                throw new ArgumentNullException("user");
            }

            if (string.IsNullOrWhiteSpace(user.Id))
            {
                user.Id = Guid.NewGuid().ToString();
            }

            if (user.CreatedAt == default(DateTime))
            {
                user.CreatedAt = DateTime.UtcNow;
            }

            user.IsActive = true;

            var ownsConnection = connection == null;
            if (ownsConnection)
            {
                using (var localConnection = _connectionFactory.CreateConnection())
                {
                    localConnection.Open();
                    ExecuteInsert(localConnection, null, user);
                }

                AssetManagement.Infrastructure.Queries.ReferenceDataCache.InvalidateUsersForOrganization(user.OrganizationId);
                return;
            }

            ExecuteInsert(connection, transaction, user);
            AssetManagement.Infrastructure.Queries.ReferenceDataCache.InvalidateUsersForOrganization(user.OrganizationId);
        }

        private void ExecuteInsert(SqlConnection connection, SqlTransaction transaction, ApplicationUser user)
        {
            using (var command = connection.CreateCommand())
            {
                if (transaction != null)
                {
                    command.Transaction = transaction;
                }

                command.CommandText = @"
INSERT INTO [Users]
    ([Id],[Email],[EmailConfirmed],[PasswordHash],[SecurityStamp],[PhoneNumber],[PhoneNumberConfirmed],[TwoFactorEnabled],[MfaMethod],[TwoFactorCode],[TwoFactorExpiryUtc],
     [PrivacyAcceptedAt],[TermsAcceptedAt],[PrivacyVersion],[TermsVersion],
     [LockoutEndDateUtc],[LockoutEnabled],[AccessFailedCount],[UserName],
     [EmployeeNumber],[FirstName],[LastName],[Phone],[DepartmentId],[PositionTitle],[IsActive],[RoleId],[OrganizationId],
     [AccessToken],[RequirePasswordChange],[LastPasswordChange],[IsEmailVerified],[EmailVerificationCode],[EmailVerificationExpiryUtc],
     [CreatedAt],[UpdatedAt])
VALUES
    (@Id,@Email,@EmailConfirmed,@PasswordHash,@SecurityStamp,@PhoneNumber,@PhoneNumberConfirmed,@TwoFactorEnabled,@MfaMethod,@TwoFactorCode,@TwoFactorExpiryUtc,
     @PrivacyAcceptedAt,@TermsAcceptedAt,@PrivacyVersion,@TermsVersion,
     @LockoutEndDateUtc,@LockoutEnabled,@AccessFailedCount,@UserName,
     @EmployeeNumber,@FirstName,@LastName,@Phone,@DepartmentId,@PositionTitle,@IsActive,@RoleId,@OrganizationId,
     @AccessToken,@RequirePasswordChange,@LastPasswordChange,@IsEmailVerified,@EmailVerificationCode,@EmailVerificationExpiryUtc,
     @CreatedAt,@UpdatedAt)";
                AddUserParameters(command, user);
                command.ExecuteNonQuery();
            }
        }

        public void Update(ApplicationUser user)
        {
            if (user == null)
            {
                throw new ArgumentNullException("user");
            }

            user.UpdatedAt = DateTime.UtcNow;

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
UPDATE [Users] SET
    [Email]=@Email,[EmailConfirmed]=@EmailConfirmed,[PasswordHash]=@PasswordHash,[SecurityStamp]=@SecurityStamp,[PhoneNumber]=@PhoneNumber,[PhoneNumberConfirmed]=@PhoneNumberConfirmed,
    [TwoFactorEnabled]=@TwoFactorEnabled,[MfaMethod]=@MfaMethod,[TwoFactorCode]=@TwoFactorCode,[TwoFactorExpiryUtc]=@TwoFactorExpiryUtc,
    [PrivacyAcceptedAt]=@PrivacyAcceptedAt,[TermsAcceptedAt]=@TermsAcceptedAt,[PrivacyVersion]=@PrivacyVersion,[TermsVersion]=@TermsVersion,
    [LockoutEndDateUtc]=@LockoutEndDateUtc,[LockoutEnabled]=@LockoutEnabled,[AccessFailedCount]=@AccessFailedCount,[UserName]=@UserName,
    [EmployeeNumber]=@EmployeeNumber,[FirstName]=@FirstName,[LastName]=@LastName,[Phone]=@Phone,[DepartmentId]=@DepartmentId,[PositionTitle]=@PositionTitle,
    [IsActive]=@IsActive,[RoleId]=@RoleId,[OrganizationId]=@OrganizationId,
    [AccessToken]=@AccessToken,[RequirePasswordChange]=@RequirePasswordChange,[LastPasswordChange]=@LastPasswordChange,
    [IsEmailVerified]=@IsEmailVerified,[EmailVerificationCode]=@EmailVerificationCode,[EmailVerificationExpiryUtc]=@EmailVerificationExpiryUtc,
    [UpdatedAt]=@UpdatedAt
WHERE [Id]=@Id";
                    AddUserParameters(command, user);
                    command.ExecuteNonQuery();
                }
            }

            // Profile/department/role/active-state edits must be visible in user dropdowns immediately.
            AssetManagement.Infrastructure.Queries.ReferenceDataCache.InvalidateUsersForOrganization(user.OrganizationId);
        }

        public System.Collections.Generic.IList<ApplicationUser> FindActiveByEmail(string email, int? organizationId)
        {
            var results = new System.Collections.Generic.List<ApplicationUser>();
            if (string.IsNullOrWhiteSpace(email))
            {
                return results;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = organizationId.HasValue
                        ? "SELECT * FROM [Users] WHERE LOWER(LTRIM(RTRIM([Email])))=LOWER(LTRIM(RTRIM(@Email))) AND [OrganizationId]=@OrganizationId AND [IsActive]=1 ORDER BY [Id]"
                        : "SELECT * FROM [Users] WHERE LOWER(LTRIM(RTRIM([Email])))=LOWER(LTRIM(RTRIM(@Email))) AND [IsActive]=1 ORDER BY [Id]";
                    AddParameter(command, "@Email", email);
                    if (organizationId.HasValue)
                    {
                        AddParameter(command, "@OrganizationId", organizationId.Value);
                    }

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            results.Add(MapUser(reader));
                        }
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// rel1009i: deactivated accounts for an email (optionally one organisation). Used ONLY after the password check to
        /// tell a deactivated user why sign-in is refused; never used for the portal picker (that stays active-only).
        /// </summary>
        public System.Collections.Generic.IList<ApplicationUser> FindInactiveByEmail(string email, int? organizationId)
        {
            var results = new System.Collections.Generic.List<ApplicationUser>();
            if (string.IsNullOrWhiteSpace(email))
            {
                return results;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = organizationId.HasValue
                        ? "SELECT * FROM [Users] WHERE LOWER(LTRIM(RTRIM([Email])))=LOWER(LTRIM(RTRIM(@Email))) AND [OrganizationId]=@OrganizationId AND [IsActive]=0 ORDER BY [Id]"
                        : "SELECT * FROM [Users] WHERE LOWER(LTRIM(RTRIM([Email])))=LOWER(LTRIM(RTRIM(@Email))) AND [IsActive]=0 ORDER BY [Id]";
                    AddParameter(command, "@Email", email);
                    if (organizationId.HasValue)
                    {
                        AddParameter(command, "@OrganizationId", organizationId.Value);
                    }

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            results.Add(MapUser(reader));
                        }
                    }
                }
            }

            return results;
        }

        public bool ValidateAccessToken(string userId, int? organizationId, string accessToken)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(accessToken))
            {
                return false;
            }

            var user = FindById(userId);
            if (user == null || !user.IsActive || string.IsNullOrWhiteSpace(user.AccessToken))
            {
                return false;
            }

            if (organizationId.HasValue)
            {
                if (!user.OrganizationId.HasValue || user.OrganizationId.Value != organizationId.Value)
                {
                    return false;
                }
            }
            else if (user.OrganizationId.HasValue)
            {
                return false;
            }

            return string.Equals(user.AccessToken, accessToken, StringComparison.Ordinal);
        }

        public string FindOrganizationSlugById(int organizationId)
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT TOP 1 [Slug] FROM [Organization] WHERE [Id]=@Id AND [IsActive]=1";
                    AddParameter(command, "@Id", organizationId);
                    var result = command.ExecuteScalar();
                    return result == null || result == DBNull.Value ? null : result.ToString();
                }
            }
        }

        public string FindOrganizationNameById(int organizationId)
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT TOP 1 [Name] FROM [Organization] WHERE [Id]=@Id";
                    AddParameter(command, "@Id", organizationId);
                    var result = command.ExecuteScalar();
                    return result == null || result == DBNull.Value ? null : result.ToString();
                }
            }
        }

        public ApplicationUser FindById(string userId)
        {
            return FindUser("WHERE [Id]=@Id", "@Id", userId);
        }

        public ApplicationUser FindById(string userId, int organizationId)
        {
            var user = FindById(userId);
            if (user == null)
            {
                return null;
            }

            if (!user.OrganizationId.HasValue || user.OrganizationId.Value != organizationId)
            {
                return null;
            }

            return user;
        }

        public ApplicationUser FindByEmail(string email)
        {
            return FindUserByNormalizedEmail(email, null);
        }

        public ApplicationUser FindActiveUserByEmail(string email)
        {
            // Unscoped single-user lookup: never pick an arbitrary tenant row when the same
            // email exists in multiple orgs. Prefer platform; else require a unique match.
            var matches = FindActiveByEmail(email, null);
            var candidates = new List<UserEmailCandidate>();
            foreach (var match in matches)
            {
                candidates.Add(new UserEmailCandidate
                {
                    Id = match.Id,
                    OrganizationId = match.OrganizationId,
                    IsActive = match.IsActive
                });
            }

            var resolvedId = UserEmailLookupRules.ResolveUnscopedUserId(candidates, true);
            if (string.IsNullOrWhiteSpace(resolvedId))
            {
                return null;
            }

            for (var i = 0; i < matches.Count; i++)
            {
                if (string.Equals(matches[i].Id, resolvedId, StringComparison.Ordinal))
                {
                    return matches[i];
                }
            }

            return null;
        }

        public ApplicationUser FindByEmailAndOrganization(string email, int organizationId)
        {
            return FindUserByNormalizedEmail(email, organizationId);
        }

        public int CountActiveUsersInOrganization(int organizationId)
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT COUNT(*) FROM [Users] WHERE [OrganizationId] = @OrganizationId AND [IsActive] = 1";
                    AddParameter(command, "@OrganizationId", organizationId);
                    return Convert.ToInt32(command.ExecuteScalar());
                }
            }
        }

        public int RotateAllAccessTokens(int? organizationId)
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
UPDATE [Users]
SET [AccessToken] = LOWER(REPLACE(CONVERT(NVARCHAR(36), NEWID()), '-', ''))
                    + LOWER(REPLACE(CONVERT(NVARCHAR(36), NEWID()), '-', '')),
    [UpdatedAt] = GETUTCDATE()
WHERE [IsActive] = 1
  AND (@OrganizationId IS NULL OR [OrganizationId] = @OrganizationId)";
                    AddParameter(command, "@OrganizationId", organizationId.HasValue ? (object)organizationId.Value : DBNull.Value);
                    return command.ExecuteNonQuery();
                }
            }
        }

        public int ExpireActiveImpersonationRequests(int? organizationId)
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    // ImpersonationRequestStatus: Approved = 1, Active = 5
                    command.CommandText = @"
UPDATE [ImpersonationRequest]
SET [Status] = 4,
    [UpdatedAt] = GETUTCDATE()
WHERE [IsActive] = 1
  AND [Status] IN (1, 5)
  AND (@OrganizationId IS NULL OR [OrganizationId] = @OrganizationId)";
                    AddParameter(command, "@OrganizationId", organizationId.HasValue ? (object)organizationId.Value : DBNull.Value);
                    return command.ExecuteNonQuery();
                }
            }
        }

        public void UpdateImpersonationEmailReferences(string oldEmail, string newEmail)
        {
            if (string.IsNullOrWhiteSpace(oldEmail) || string.IsNullOrWhiteSpace(newEmail))
            {
                return;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
UPDATE [ImpersonationRequest]
SET [RequestedBy] = @NewEmail,
    [UpdatedAt] = GETUTCDATE()
WHERE LOWER(LTRIM(RTRIM([RequestedBy]))) = LOWER(LTRIM(RTRIM(@OldEmail)))";
                    AddParameter(command, "@OldEmail", oldEmail);
                    AddParameter(command, "@NewEmail", newEmail);
                    command.ExecuteNonQuery();
                }

                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
UPDATE [ImpersonationRequest]
SET [RequestedFrom] = @NewEmail,
    [UpdatedAt] = GETUTCDATE()
WHERE LOWER(LTRIM(RTRIM([RequestedFrom]))) = LOWER(LTRIM(RTRIM(@OldEmail)))";
                    AddParameter(command, "@OldEmail", oldEmail);
                    AddParameter(command, "@NewEmail", newEmail);
                    command.ExecuteNonQuery();
                }
            }
        }

        public ApplicationUser FindPlatformAdminByEmail(string email)
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText =
                        "SELECT TOP 1 * FROM [Users] WHERE LOWER(LTRIM(RTRIM([Email])))=LOWER(LTRIM(RTRIM(@Email))) AND [OrganizationId] IS NULL AND [IsActive]=1 ORDER BY [Id]";
                    AddParameter(command, "@Email", email);
                    using (var reader = command.ExecuteReader())
                    {
                        return reader.Read() ? MapUser(reader) : null;
                    }
                }
            }
        }

        public string FindRoleNameByUserId(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT r.[Name]
FROM [Users] u
INNER JOIN [Roles] r ON r.[Id] = u.[RoleId]
    AND (r.[OrganizationId] IS NULL OR r.[OrganizationId] = u.[OrganizationId])
WHERE u.[Id]=@Id";
                    AddParameter(command, "@Id", userId);
                    var result = command.ExecuteScalar();
                    return result == null || result == DBNull.Value ? null : result.ToString();
                }
            }
        }

        

        /// <summary>
        /// Returns role name and IsSystemRole for authorization checks that must not
        /// grant on display-name alone.
        /// </summary>
        /// <summary>
        /// Role Active flag: true when a tenant user's role (Roles.IsActive) is inactive. Platform users and
        /// platform roles (OrganizationId NULL, e.g. Platform Admin) are never reported as inactive.
        /// </summary>
        public bool IsTenantUserRoleInactive(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT CASE WHEN EXISTS (
    SELECT 1
    FROM [Users] u
    INNER JOIN [Roles] r ON r.[Id] = u.[RoleId]
    WHERE u.[Id] = @Id
      AND u.[OrganizationId] IS NOT NULL
      AND r.[OrganizationId] IS NOT NULL
      AND r.[IsActive] = 0) THEN 1 ELSE 0 END";
                    AddParameter(command, "@Id", userId);
                    return Convert.ToInt32(command.ExecuteScalar()) == 1;
                }
            }
        }

        public bool TryGetRoleInfoByUserId(string userId, out string roleName, out bool isSystemRole)
        {
            roleName = null;
            isSystemRole = false;
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT r.[Name], r.[IsSystemRole]
FROM [Users] u
INNER JOIN [Roles] r ON r.[Id] = u.[RoleId]
    AND (r.[OrganizationId] IS NULL OR r.[OrganizationId] = u.[OrganizationId])
WHERE u.[Id]=@Id";
                    AddParameter(command, "@Id", userId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            return false;
                        }

                        roleName = reader["Name"] == null || reader["Name"] == DBNull.Value
                            ? null
                            : reader["Name"].ToString();
                        isSystemRole = reader["IsSystemRole"] != null
                            && reader["IsSystemRole"] != DBNull.Value
                            && Convert.ToBoolean(reader["IsSystemRole"]);
                        return !string.IsNullOrWhiteSpace(roleName);
                    }
                }
            }
        }

        public System.Collections.Generic.IList<string> ListActivePlatformAdminEmails()
        {
            var emails = new System.Collections.Generic.List<string>();
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT u.[Email]
FROM [Users] u
INNER JOIN [Roles] r ON r.[Id] = u.[RoleId]
WHERE u.[IsActive] = 1
  AND u.[OrganizationId] IS NULL
  AND r.[IsSystemRole] = 1
  AND r.[Name] = N'Platform Admin'
  AND u.[Email] IS NOT NULL
  AND LTRIM(RTRIM(u.[Email])) <> N''";
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var email = reader["Email"] == null || reader["Email"] == DBNull.Value
                                ? null
                                : reader["Email"].ToString();
                            if (!string.IsNullOrWhiteSpace(email))
                            {
                                emails.Add(email.Trim());
                            }
                        }
                    }
                }
            }

            return emails;
        }
public int? FindOrganizationIdBySlug(string slug)
        {
            return FindOrganizationIdByTenantToken(slug);
        }

        public int? FindOrganizationIdByTenantToken(string tenantToken)
        {
            if (string.IsNullOrWhiteSpace(tenantToken))
            {
                return null;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT TOP 1 [Id]
FROM [Organization]
WHERE [IsActive] = 1
  AND (
        LOWER(LTRIM(RTRIM([Slug]))) = LOWER(LTRIM(RTRIM(@Token)))
     OR UPPER(LTRIM(RTRIM([AccessToken]))) = UPPER(LTRIM(RTRIM(@Token)))
     OR UPPER(LTRIM(RTRIM([Code]))) = UPPER(LTRIM(RTRIM(@Token)))
  )
ORDER BY [Id]";
                    AddParameter(command, "@Token", tenantToken.Trim());
                    var result = command.ExecuteScalar();
                    return result == null || result == DBNull.Value ? (int?)null : Convert.ToInt32(result);
                }
            }
        }

        private ApplicationUser FindUser(string whereClause, string parameterName, string parameterValue)
        {
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT TOP 1 * FROM [Users] " + whereClause;
                    AddParameter(command, parameterName, parameterValue);
                    using (var reader = command.ExecuteReader())
                    {
                        return reader.Read() ? MapUser(reader) : null;
                    }
                }
            }
        }

        private ApplicationUser FindUserByNormalizedEmail(string email, int? organizationId)
        {
            if (organizationId.HasValue)
            {
                using (var connection = _connectionFactory.CreateConnection())
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText =
                            "SELECT TOP 1 * FROM [Users] WHERE LOWER(LTRIM(RTRIM([Email])))=LOWER(LTRIM(RTRIM(@Email))) AND [OrganizationId]=@OrganizationId ORDER BY [Id]";
                        AddParameter(command, "@Email", email);
                        AddParameter(command, "@OrganizationId", organizationId.Value);
                        using (var reader = command.ExecuteReader())
                        {
                            return reader.Read() ? MapUser(reader) : null;
                        }
                    }
                }
            }

            // Unscoped: load all email matches then apply ambiguity-safe resolution.
            var matches = new List<ApplicationUser>();
            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText =
                        "SELECT * FROM [Users] WHERE LOWER(LTRIM(RTRIM([Email])))=LOWER(LTRIM(RTRIM(@Email))) ORDER BY [Id]";
                    AddParameter(command, "@Email", email);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            matches.Add(MapUser(reader));
                        }
                    }
                }
            }

            var candidates = new List<UserEmailCandidate>();
            foreach (var match in matches)
            {
                candidates.Add(new UserEmailCandidate
                {
                    Id = match.Id,
                    OrganizationId = match.OrganizationId,
                    IsActive = match.IsActive
                });
            }

            var resolvedId = UserEmailLookupRules.ResolveUnscopedUserId(candidates, false);
            if (string.IsNullOrWhiteSpace(resolvedId))
            {
                return null;
            }

            for (var i = 0; i < matches.Count; i++)
            {
                if (string.Equals(matches[i].Id, resolvedId, StringComparison.Ordinal))
                {
                    return matches[i];
                }
            }

            return null;
        }

        private static ApplicationUser MapUser(IDataRecord record)
        {
            return new ApplicationUser
            {
                Id = record["Id"].ToString(),
                Email = GetString(record, "Email"),
                EmailConfirmed = GetBool(record, "EmailConfirmed"),
                PasswordHash = GetString(record, "PasswordHash"),
                SecurityStamp = GetString(record, "SecurityStamp"),
                PhoneNumber = GetString(record, "PhoneNumber"),
                PhoneNumberConfirmed = GetBool(record, "PhoneNumberConfirmed"),
                TwoFactorEnabled = GetBool(record, "TwoFactorEnabled"),
                MfaMethod = GetString(record, "MfaMethod"),
                TwoFactorCode = GetString(record, "TwoFactorCode"),
                TwoFactorExpiryUtc = GetNullableDateTime(record, "TwoFactorExpiryUtc"),
                PrivacyAcceptedAt = GetNullableDateTime(record, "PrivacyAcceptedAt"),
                TermsAcceptedAt = GetNullableDateTime(record, "TermsAcceptedAt"),
                PrivacyVersion = GetString(record, "PrivacyVersion"),
                TermsVersion = GetString(record, "TermsVersion"),
                LockoutEndDateUtc = GetNullableDateTime(record, "LockoutEndDateUtc"),
                LockoutEnabled = GetBool(record, "LockoutEnabled"),
                AccessFailedCount = GetInt(record, "AccessFailedCount"),
                UserName = GetString(record, "UserName"),
                EmployeeNumber = GetString(record, "EmployeeNumber"),
                FirstName = GetString(record, "FirstName"),
                LastName = GetString(record, "LastName"),
                Phone = GetString(record, "Phone"),
                DepartmentId = GetNullableInt(record, "DepartmentId"),
                PositionTitle = GetString(record, "PositionTitle"),
                IsActive = GetBool(record, "IsActive"),
                RoleId = GetNullableInt(record, "RoleId"),
                OrganizationId = GetNullableInt(record, "OrganizationId"),
                AccessToken = GetString(record, "AccessToken"),
                RequirePasswordChange = GetBool(record, "RequirePasswordChange"),
                LastPasswordChange = GetNullableDateTime(record, "LastPasswordChange"),
                IsEmailVerified = GetBool(record, "IsEmailVerified"),
                EmailVerificationCode = GetString(record, "EmailVerificationCode"),
                EmailVerificationExpiryUtc = GetNullableDateTime(record, "EmailVerificationExpiryUtc"),
                CreatedAt = GetDateTime(record, "CreatedAt"),
                UpdatedAt = GetNullableDateTime(record, "UpdatedAt")
            };
        }

        private static void AddUserParameters(IDbCommand command, ApplicationUser user)
        {
            AddParameter(command, "@Id", user.Id);
            AddParameter(command, "@Email", user.Email);
            AddParameter(command, "@EmailConfirmed", user.EmailConfirmed);
            AddParameter(command, "@PasswordHash", user.PasswordHash);
            AddParameter(command, "@SecurityStamp", user.SecurityStamp);
            AddParameter(command, "@PhoneNumber", user.PhoneNumber);
            AddParameter(command, "@PhoneNumberConfirmed", user.PhoneNumberConfirmed);
            AddParameter(command, "@TwoFactorEnabled", user.TwoFactorEnabled);
            AddParameter(command, "@MfaMethod", user.MfaMethod);
            AddParameter(command, "@TwoFactorCode", user.TwoFactorCode);
            AddParameter(command, "@TwoFactorExpiryUtc", user.TwoFactorExpiryUtc);
            AddParameter(command, "@PrivacyAcceptedAt", user.PrivacyAcceptedAt);
            AddParameter(command, "@TermsAcceptedAt", user.TermsAcceptedAt);
            AddParameter(command, "@PrivacyVersion", user.PrivacyVersion);
            AddParameter(command, "@TermsVersion", user.TermsVersion);
            AddParameter(command, "@LockoutEndDateUtc", user.LockoutEndDateUtc);
            AddParameter(command, "@LockoutEnabled", user.LockoutEnabled);
            AddParameter(command, "@AccessFailedCount", user.AccessFailedCount);
            AddParameter(command, "@UserName", user.UserName);
            AddParameter(command, "@EmployeeNumber", user.EmployeeNumber);
            AddParameter(command, "@FirstName", user.FirstName);
            AddParameter(command, "@LastName", user.LastName);
            AddParameter(command, "@Phone", user.Phone);
            AddParameter(command, "@DepartmentId", user.DepartmentId);
            AddParameter(command, "@PositionTitle", user.PositionTitle);
            AddParameter(command, "@IsActive", user.IsActive);
            AddParameter(command, "@RoleId", user.RoleId);
            AddParameter(command, "@OrganizationId", user.OrganizationId);
            AddParameter(command, "@AccessToken", user.AccessToken);
            AddParameter(command, "@RequirePasswordChange", user.RequirePasswordChange);
            AddParameter(command, "@LastPasswordChange", user.LastPasswordChange);
            AddParameter(command, "@IsEmailVerified", user.IsEmailVerified);
            AddParameter(command, "@EmailVerificationCode", user.EmailVerificationCode);
            AddParameter(command, "@EmailVerificationExpiryUtc", user.EmailVerificationExpiryUtc);
            AddParameter(command, "@CreatedAt", user.CreatedAt);
            AddParameter(command, "@UpdatedAt", user.UpdatedAt);
        }

        private static void AddParameter(IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }

        private static string GetString(IDataRecord record, string name)
        {
            var value = record[name];
            return value == DBNull.Value ? null : value.ToString();
        }

        private static bool GetBool(IDataRecord record, string name)
        {
            var value = record[name];
            return value != DBNull.Value && Convert.ToBoolean(value);
        }

        private static int GetInt(IDataRecord record, string name)
        {
            return Convert.ToInt32(record[name]);
        }

        private static int? GetNullableInt(IDataRecord record, string name)
        {
            var value = record[name];
            if (value == DBNull.Value)
            {
                return null;
            }

            try
            {
                return Convert.ToInt32(value);
            }
            catch
            {
                return null;
            }
        }

        private static DateTime GetDateTime(IDataRecord record, string name)
        {
            return Convert.ToDateTime(record[name]);
        }

        private static DateTime? GetNullableDateTime(IDataRecord record, string name)
        {
            var value = record[name];
            return value == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(value);
        }
    }
}
