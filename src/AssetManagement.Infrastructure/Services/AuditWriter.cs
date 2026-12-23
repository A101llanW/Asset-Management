using System;
using System.Configuration;
using System.Data;
using Microsoft.Data.SqlClient;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Outbox;
using AssetManagement.Domain.Entities;
using AssetManagement.Infrastructure.Identity;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Services
{
    public class AuditWriter : IAuditWriter
    {
        private readonly IOutboxWriter _outboxWriter;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserContext _currentUser;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly UserAccountRepository _users;

        public AuditWriter(
            IOutboxWriter outboxWriter,
            IUnitOfWork unitOfWork,
            ICurrentUserContext currentUser,
            IOrganizationScopeService organizationScope,
            ISqlConnectionFactory connectionFactory)
        {
            _outboxWriter = outboxWriter;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _organizationScope = organizationScope;
            _connectionFactory = connectionFactory;
            _users = new UserAccountRepository(connectionFactory);
        }

        public void Write(string action, string entityType, string entityId, string oldValues, string newValues)
        {
            bool allowNullOrganization;
            var organizationId = ResolveOrganizationId(entityType, entityId, out allowNullOrganization);
            if (!organizationId.HasValue && !allowNullOrganization)
            {
                throw new InvalidOperationException(
                    string.Format(
                        "Cannot write audit log for action '{0}' on {1} {2}: organization context is required.",
                        action,
                        entityType,
                        entityId));
            }

            var payload = OutboxPayloadFactory.BuildAuditPayload(
                action,
                entityType,
                entityId,
                oldValues,
                newValues,
                _currentUser == null ? null : _currentUser.UserId,
                _currentUser == null ? null : _currentUser.IPAddress,
                organizationId);

            if (ShouldWriteAuditSynchronously())
            {
                var parsed = OutboxPayloadBuilder.ParseAuditPayload(payload);
                var auditLog = new AuditLog
                {
                    OrganizationId = parsed.OrganizationId ?? organizationId,
                    ActorUserId = parsed.ActorUserId,
                    Action = parsed.Action,
                    EntityType = parsed.EntityType,
                    EntityId = parsed.EntityId,
                    OldValues = parsed.OldValues,
                    NewValues = parsed.NewValues,
                    Timestamp = DateTime.UtcNow,
                    IPAddress = parsed.IPAddress,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                };
                // Isolated connection: never call shared UoW.SaveChanges() here.
                // SyncAuditWrites previously flushed unrelated dirty entities (often with
                // DateTime.MinValue) and caused SqlDateTime overflow on Assignments/Create
                // and Maintenance/Create after OnActionExecuted.
                InsertAuditLogIsolated(auditLog);
                return;
            }

            _outboxWriter.Enqueue(OutboxMessageTypes.AuditLog, payload);
        }

        private void InsertAuditLogIsolated(AuditLog auditLog)
        {
            if (auditLog == null)
            {
                return;
            }

            var map = EntityMapRegistry.GetMap(typeof(AuditLog));

            // When the caller is inside a unit-of-work transaction (e.g. OrganizationService.CreateOrganization
            // -> MembershipService.CreateUser), write the audit row on that same connection/transaction.
            // A separate connection would block on FK_AuditLog_Organization (and similar FKs) waiting for
            // the still-uncommitted parent row held by our own transaction => self-deadlock until timeout.
            // This is a direct INSERT of the audit row only; it does not call UoW.SaveChanges(), so
            // unrelated dirty tracked entities are still never flushed here.
            SqlConnection enlistedConnection;
            SqlTransaction enlistedTransaction;
            if (TryGetEnlistedTransaction(out enlistedConnection, out enlistedTransaction))
            {
                EntitySqlWriter.Insert(enlistedConnection, map, auditLog, new SqlWriteOptions { Transaction = enlistedTransaction });
                return;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                EntitySqlWriter.Insert(connection, map, auditLog, null);
            }
        }

        private bool TryGetEnlistedTransaction(out SqlConnection connection, out SqlTransaction transaction)
        {
            connection = null;
            transaction = null;

            var enlistment = _unitOfWork as IUnitOfWorkEnlistment;
            if (enlistment == null)
            {
                return false;
            }

            IDbConnection activeConnection;
            IDbTransaction activeTransaction;
            if (!enlistment.TryGetActiveTransaction(out activeConnection, out activeTransaction))
            {
                return false;
            }

            connection = activeConnection as SqlConnection;
            transaction = activeTransaction as SqlTransaction;
            return connection != null && transaction != null;
        }

        private int? ResolveOrganizationId(string entityType, string entityId, out bool allowNullOrganization)
        {
            allowNullOrganization = false;

            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (organizationId.HasValue)
            {
                return organizationId;
            }

            if (string.IsNullOrWhiteSpace(entityType) || string.IsNullOrWhiteSpace(entityId))
            {
                return null;
            }

            if (string.Equals(entityType, nameof(ApplicationUser), StringComparison.OrdinalIgnoreCase))
            {
                var user = _users.FindById(entityId);
                if (user == null)
                {
                    return null;
                }

                allowNullOrganization = !user.OrganizationId.HasValue;
                return user.OrganizationId;
            }


            // Platform SystemSetting rows (OrganizationId IS NULL), e.g. SuperAdmin GA4 / email settings.
            if (string.Equals(entityType, nameof(SystemSetting), StringComparison.OrdinalIgnoreCase))
            {
                allowNullOrganization = true;
                return null;
            }

            int parsedId;
            if (!int.TryParse(entityId, out parsedId))
            {
                return null;
            }

            if (string.Equals(entityType, "Organization", StringComparison.OrdinalIgnoreCase))
            {
                return parsedId;
            }

            if (string.Equals(entityType, "OrganizationLicense", StringComparison.OrdinalIgnoreCase))
            {
                var license = _unitOfWork.Repository<OrganizationLicense>().GetById(parsedId);
                return license == null ? null : (int?)license.OrganizationId;
            }

            if (string.Equals(entityType, "ImpersonationRequest", StringComparison.OrdinalIgnoreCase))
            {
                var request = _unitOfWork.Repository<ImpersonationRequest>().GetById(parsedId);
                return request == null ? null : request.OrganizationId;
            }

            return null;
        }

        /// <summary>
        /// Audit rows are written synchronously in the web app by default (rel1009g): the outbox path needs the
        /// AssetManagement.Runner outbox-worker, which is not deployed, so queued audit rows never reached AuditLog.
        /// SyncAuditWrites is no longer needed; queueing happens only when AuditWritesViaOutbox="true" is set
        /// explicitly (for a deployment that really runs the worker).
        /// </summary>
        public static bool ShouldWriteAuditSynchronously()
        {
            var viaOutbox = ConfigurationManager.AppSettings["AuditWritesViaOutbox"];
            return viaOutbox == null || !viaOutbox.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
        }
    }
}
