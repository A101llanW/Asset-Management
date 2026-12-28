using System;
using System.Diagnostics;
using AssetManagement.Infrastructure.Identity;
using AssetManagement.Infrastructure.Persistence;
using AssetManagement.Infrastructure.Security;

namespace AssetManagement.Web.Core.Security
{
    /// <summary>
    /// Port of legacy <c>RoleAccessGuard</c> without System.Web MVC dependencies.
    /// </summary>
    public sealed class TenantRoleAccessGuard
    {
        public const string LoginDeniedEventType = "AUTH_DENIED_ROLE_INACTIVE";
        public const string SessionEndedEventType = "AUTH_SESSION_ENDED_ROLE_INACTIVE";

        private readonly ISqlConnectionFactory _connectionFactory;

        public TenantRoleAccessGuard(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public bool IsBlocked(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId) || _connectionFactory == null)
            {
                return false;
            }

            return new UserAccountRepository(_connectionFactory).IsTenantUserRoleInactive(userId);
        }

        public void RecordDenied(string eventType, string email, string ipAddress, int? organizationId)
        {
            try
            {
                if (_connectionFactory == null)
                {
                    return;
                }

                new SecurityEventRepository(_connectionFactory).Record(eventType, email, ipAddress, organizationId);
            }
            catch (Exception ex)
            {
                Trace.TraceWarning("TenantRoleAccessGuard: could not record security event " + eventType + ": " + ex.Message);
            }
        }
    }
}