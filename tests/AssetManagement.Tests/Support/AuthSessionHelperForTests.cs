using System;
using AssetManagement.Application.Contracts.Security;

namespace AssetManagement.Web.Security
{
    /// <summary>
    /// net11 test surface for log-off token rotation tests (full helper lives in legacy Web until PR 4).
    /// </summary>
    public static class AuthSessionHelper
    {
        public static bool RevokeUserAccessToken(IAccountSecurityService accountSecurity, string userId)
        {
            if (accountSecurity == null || string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            try
            {
                accountSecurity.RotateUserAccessToken(userId);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Log off: access token rotation failed for user " + userId + ": " + ex.Message);
                return false;
            }
        }

        public static string SessionCookieName() => "ASP.NET_SessionId";
    }
}