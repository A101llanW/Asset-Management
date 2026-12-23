using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.Services.Approvals;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Queries
{
    public class ApprovalReminderSource : IApprovalReminderSource
    {
        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly IUserService _userService;
        private readonly IAuthorizationService _authorizationService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IOrganizationScopeService _organizationScope;

        public ApprovalReminderSource(
            ISqlConnectionFactory connectionFactory,
            IUserService userService,
            IAuthorizationService authorizationService,
            IUnitOfWork unitOfWork,
            IOrganizationScopeService organizationScope)
        {
            if (connectionFactory == null)
            {
                throw new ArgumentNullException("connectionFactory");
            }

            _connectionFactory = connectionFactory;
            _userService = userService;
            _authorizationService = authorizationService;
            _unitOfWork = unitOfWork;
            _organizationScope = organizationScope;
        }

        public IList<int> GetOrganizationIds()
        {
            var ids = new List<int>();
            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT [Id] FROM [dbo].[Organization] WHERE [IsActive] = 1 ORDER BY [Id]";
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        ids.Add(reader.GetInt32(0));
                    }
                }
            }

            return ids;
        }

        public int GetReminderDays(int organizationId)
        {
            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT TOP 1 [SettingValue]
FROM [dbo].[SystemSetting]
WHERE [OrganizationId] = @Org
  AND [SettingKey] = @Key
  AND [IsActive] = 1
ORDER BY [Id] DESC;";
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@Key", SqlDbType.NVarChar, 200).Value = NotificationSettingsHelper.ApprovalReminderDaysKey;
                connection.Open();
                var value = command.ExecuteScalar();
                if (value == null || value == DBNull.Value)
                {
                    return ApprovalReminderService.DefaultReminderDays;
                }

                int parsed;
                if (!int.TryParse(Convert.ToString(value), out parsed))
                {
                    return ApprovalReminderService.DefaultReminderDays;
                }

                return ApprovalReminderService.ClampReminderDays(parsed);
            }
        }

        public IList<ApprovalReminderCandidate> GetPending(int organizationId)
        {
            var result = new List<ApprovalReminderCandidate>();
            string orgName = null;
            string orgSlug = null;
            LoadOrganization(organizationId, out orgName, out orgSlug);

            if (_organizationScope != null)
            {
                _organizationScope.SetOrganizationFilterOverride(organizationId);
            }

            try
            {
                LoadPendingRequisitions(organizationId, orgName, orgSlug, result);
                LoadPendingAssetRequests(organizationId, orgName, orgSlug, result);
                return result;
            }
            finally
            {
                if (_organizationScope != null)
                {
                    _organizationScope.SetOrganizationFilterOverride(null);
                }
            }
        }

        private void LoadOrganization(int organizationId, out string name, out string slug)
        {
            name = null;
            slug = null;
            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT [Name], [Slug] FROM [dbo].[Organization] WHERE [Id] = @Org";
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        name = reader.IsDBNull(0) ? null : reader.GetString(0);
                        slug = reader.IsDBNull(1) ? null : reader.GetString(1);
                    }
                }
            }
        }

        private void LoadPendingRequisitions(int organizationId, string orgName, string orgSlug, IList<ApprovalReminderCandidate> result)
        {
            const string sql = @"
SELECT
    p.[Id],
    COALESCE(NULLIF(LTRIM(RTRIM(p.[RequestNumber])), N''), N'REQ-' + CAST(p.[Id] AS nvarchar(20))),
    CASE WHEN p.[CurrentApprovalStage] IS NULL OR p.[CurrentApprovalStage] <= 0 THEN 1 ELSE p.[CurrentApprovalStage] END,
    p.[ApprovalStageRoleIds],
    p.[ApprovalStageUserIds],
    p.[DepartmentId],
    p.[ApprovalFlowSource],
    p.[RequestedById],
    COALESCE(
        CASE
            WHEN ISNULL(p.[CurrentApprovalStage], 1) <= 1 THEN NULL
            ELSE (
                SELECT MAX(a.[DecisionDate])
                FROM [dbo].[PurchaseApprovalAction] a
                WHERE a.[PurchaseRequestId] = p.[Id]
                  AND a.[OrganizationId] = p.[OrganizationId]
                  AND a.[StageNumber] = p.[CurrentApprovalStage] - 1
                  AND a.[Decision] = @Approved
            )
        END,
        p.[CreatedAt]
    ) AS ClockStartUtc
FROM [dbo].[PurchaseRequest] p
WHERE p.[OrganizationId] = @Org
  AND p.[IsActive] = 1
  AND p.[ApprovalStatus] = @Pending;";

            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = sql;
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@Pending", SqlDbType.Int).Value = (int)ApprovalStatus.Pending;
                command.Parameters.Add("@Approved", SqlDbType.Int).Value = (int)ApprovalStatus.Approved;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var requestedById = reader.IsDBNull(7) ? null : reader.GetString(7);
                        var candidate = new ApprovalReminderCandidate
                        {
                            OrganizationId = organizationId,
                            OrganizationName = orgName,
                            OrganizationSlug = orgSlug,
                            ItemType = ApprovalReminderItemTypes.Requisition,
                            ItemId = reader.GetInt32(0),
                            Title = reader.IsDBNull(1) ? null : reader.GetString(1),
                            StageNumber = reader.GetInt32(2),
                            ClockStartUtc = DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc)
                        };
                        var roleIds = reader.IsDBNull(3) ? null : reader.GetString(3);
                        var userIds = reader.IsDBNull(4) ? null : reader.GetString(4);
                        var departmentId = reader.IsDBNull(5) ? (int?)null : reader.GetInt32(5);
                        var flowSource = reader.IsDBNull(6) ? null : reader.GetString(6);
                        candidate.Recipients = ResolveRequisitionRecipients(candidate.StageNumber, roleIds, userIds, departmentId, flowSource, requestedById);
                        result.Add(candidate);
                    }
                }
            }
        }

        private void LoadPendingAssetRequests(int organizationId, string orgName, string orgSlug, IList<ApprovalReminderCandidate> result)
        {
            const string sql = @"
SELECT
    r.[Id],
    COALESCE(NULLIF(LTRIM(RTRIM(r.[RequestedAssetTag])), N''), N'REQ-' + CAST(r.[Id] AS nvarchar(20))),
    r.[RequestedById],
    r.[CreatedAt]
FROM [dbo].[AssetRequest] r
WHERE r.[OrganizationId] = @Org
  AND r.[IsActive] = 1
  AND r.[Status] = @Pending;";

            using (var connection = _connectionFactory.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = sql;
                command.Parameters.Add("@Org", SqlDbType.Int).Value = organizationId;
                command.Parameters.Add("@Pending", SqlDbType.Int).Value = (int)AssetRequestStatus.Pending;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var requestedById = reader.IsDBNull(2) ? null : reader.GetString(2);
                        var candidate = new ApprovalReminderCandidate
                        {
                            OrganizationId = organizationId,
                            OrganizationName = orgName,
                            OrganizationSlug = orgSlug,
                            ItemType = ApprovalReminderItemTypes.AssetRequest,
                            ItemId = reader.GetInt32(0),
                            Title = reader.IsDBNull(1) ? null : reader.GetString(1),
                            StageNumber = 1,
                            ClockStartUtc = DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc)
                        };
                        candidate.Recipients = ResolveAssetRequestRecipients(requestedById);
                        result.Add(candidate);
                    }
                }
            }
        }

        private IList<ApprovalReminderRecipient> ResolveRequisitionRecipients(
            int stageNumber,
            string stageRoleIds,
            string stageUserIds,
            int? departmentId,
            string approvalFlowSource,
            string requestedById)
        {
            var recipients = new List<ApprovalReminderRecipient>();
            if (_userService == null)
            {
                return recipients;
            }

            var stageRoleId = ApprovalWorkflowSettingsHelper.TryGetCurrentStageRoleId(stageRoleIds, stageNumber);
            var stageUserId = ApprovalWorkflowSettingsHelper.TryGetCurrentStageUserId(stageUserIds, stageNumber);
            if (!stageRoleId.HasValue && string.IsNullOrWhiteSpace(stageUserId))
            {
                return recipients;
            }

            var catalogPathFirst = CatalogRequisitionFlowResolver.IsCatalogSource(approvalFlowSource);
            var scope = StageApproverScopeResolver.ResolveFor(
                _unitOfWork,
                _userService,
                stageRoleId.HasValue ? stageRoleId.Value : 0,
                stageUserId,
                departmentId,
                catalogPathFirst);
            var userIds = scope == null || scope.UserIds == null ? new string[0] : scope.UserIds;
            return ToRecipients(userIds, requestedById);
        }

        private IList<ApprovalReminderRecipient> ResolveAssetRequestRecipients(string requestedById)
        {
            if (_userService == null || _authorizationService == null)
            {
                return new List<ApprovalReminderRecipient>();
            }

            var ids = new List<string>();
            foreach (var user in _userService.GetAll() ?? Enumerable.Empty<UserVm>())
            {
                if (user == null || !user.IsActive || string.IsNullOrWhiteSpace(user.Id))
                {
                    continue;
                }

                if (!_authorizationService.HasPermission(user.Id, "Assets.Request.Approve"))
                {
                    continue;
                }

                ids.Add(user.Id);
            }

            return ToRecipients(ids, requestedById);
        }

        private IList<ApprovalReminderRecipient> ToRecipients(IEnumerable<string> userIds, string requestedById)
        {
            var recipients = new List<ApprovalReminderRecipient>();
            if (userIds == null || _userService == null)
            {
                return recipients;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var userId in userIds)
            {
                if (string.IsNullOrWhiteSpace(userId) || !seen.Add(userId))
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(requestedById)
                    && string.Equals(userId.Trim(), requestedById.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var user = _userService.GetById(userId);
                if (user == null || !user.IsActive || string.IsNullOrWhiteSpace(user.Email))
                {
                    continue;
                }

                var display = ((user.FirstName + " " + user.LastName) ?? string.Empty).Trim();
                recipients.Add(new ApprovalReminderRecipient
                {
                    UserId = user.Id,
                    Email = user.Email.Trim(),
                    DisplayName = string.IsNullOrWhiteSpace(display) ? user.Email.Trim() : display
                });
            }

            return recipients;
        }
    }
}