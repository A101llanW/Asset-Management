using System;
using System.Security.Claims;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Security;
using AssetManagement.Infrastructure.Hosting;
using AssetManagement.Infrastructure.Identity;
using AssetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace AssetManagement.Web.Core.Security
{
    /// <summary>
    /// Cookie validation mirroring <c>Global.asax.cs</c> <c>Application_PostAuthenticateRequest</c> (MVC redirects deferred to PR 6).
    /// </summary>
    public sealed class AssetManagementCookiePrincipalValidator
    {
        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly IAccountSecurityService _accountSecurity;
        private readonly TenantRoleAccessGuard _roleAccessGuard;

        public AssetManagementCookiePrincipalValidator(
            ISqlConnectionFactory connectionFactory,
            IAccountSecurityService accountSecurity,
            TenantRoleAccessGuard roleAccessGuard)
        {
            _connectionFactory = connectionFactory;
            _accountSecurity = accountSecurity;
            _roleAccessGuard = roleAccessGuard;
        }

        public async Task ValidateAsync(CookieValidatePrincipalContext context)
        {
            if (context == null || context.Principal == null || context.Principal.Identity == null
                || !context.Principal.Identity.IsAuthenticated)
            {
                return;
            }

            var path = context.Request.Path.Value ?? string.Empty;
            if (IsPublicAuthPath(path))
            {
                return;
            }

            var userData = context.Principal.FindFirst(ClaimTypes.UserData)?.Value;
            if (!AuthTicketHelper.HasServerAccessToken(userData))
            {
                await RejectAsync(context).ConfigureAwait(false);
                return;
            }

            string userId;
            int? organizationId;
            string accessToken;
            string uaHash;
            bool requirePasswordChange;
            if (!AuthTicketHelper.TryParseUserData(userData, out userId, out organizationId, out accessToken, out uaHash, out requirePasswordChange))
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                if (_connectionFactory == null)
                {
                    await RejectAsync(context).ConfigureAwait(false);
                    return;
                }

                var repository = new UserAccountRepository(_connectionFactory);
                if (!repository.ValidateAccessToken(userId, organizationId, accessToken))
                {
                    await RejectAsync(context).ConfigureAwait(false);
                    return;
                }

                if (!ValidateUserAgentFingerprint(context.Request, uaHash))
                {
                    await RejectAsync(context).ConfigureAwait(false);
                    return;
                }

                var name = context.Principal.Identity.Name;
                if (_accountSecurity != null
                    && !string.IsNullOrWhiteSpace(name)
                    && _accountSecurity.IsAccountLocked(name, organizationId))
                {
                    await RejectAsync(context).ConfigureAwait(false);
                    return;
                }
            }

            if (!string.IsNullOrWhiteSpace(userId) && _roleAccessGuard.IsBlocked(userId))
            {
                _roleAccessGuard.RecordDenied(
                    TenantRoleAccessGuard.SessionEndedEventType,
                    context.Principal.Identity.Name,
                    context.Request.HttpContext.Connection.RemoteIpAddress?.ToString(),
                    organizationId);
                await RejectAsync(context).ConfigureAwait(false);
                return;
            }

            if (requirePasswordChange && !IsPasswordChangeExemptPath(path))
            {
                await RejectAsync(context).ConfigureAwait(false);
                return;
            }

            if (organizationId.HasValue)
            {
                context.HttpContext.Items[RequestAmbient.ItemsKeyAuthenticatedOrganizationId] = organizationId.Value;
            }

            await Task.CompletedTask.ConfigureAwait(false);
        }

        private static async Task RejectAsync(CookieValidatePrincipalContext context)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        }

        private static bool ValidateUserAgentFingerprint(HttpRequest request, string storedUaHash)
        {
            if (string.IsNullOrEmpty(storedUaHash))
            {
                return true;
            }

            var currentUaHash = UserAgentFingerprint.Compute(request.Headers.UserAgent.ToString());
            return string.Equals(currentUaHash, storedUaHash, StringComparison.Ordinal);
        }

        private static bool IsPublicAuthPath(string requestPath)
        {
            if (string.IsNullOrEmpty(requestPath))
            {
                return false;
            }

            var path = requestPath.ToLowerInvariant();
            return path.Contains("/account/login")
                || path.Contains("/account/register")
                || path.Contains("/account/forgotpassword")
                || path.Contains("/account/resetpassword")
                || path.Contains("/account/verifymfa")
                || path.Contains("/account/setupmfa")
                || path.Contains("/account/verifyemail")
                || path.Contains("/account/confirmlegalconsent")
                || path.Contains("/account/changepassword")
                || path.Contains("/account/downloadadmincredentials")
                || path.Contains("/home/privacy")
                || path.Contains("/home/terms")
                || path.Contains("/content/")
                || path.Contains("/scripts/")
                || path.Equals("/health", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith("/health", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsPasswordChangeExemptPath(string requestPath)
        {
            if (string.IsNullOrEmpty(requestPath))
            {
                return false;
            }

            var path = requestPath.ToLowerInvariant();
            return path.Contains("/account/changepassword")
                || path.Contains("/account/logoff")
                || path.Contains("/content/")
                || path.Contains("/scripts/")
                || path.Contains("/captcha/");
        }
    }
}