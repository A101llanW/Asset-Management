using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using AssetManagement.Application.Security;
using AssetManagement.Domain.Entities;
using AssetManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AssetManagement.Web.Core.Security
{
    public interface IAssetManagementAuthCookieIssuer
    {
        Task SignInAsync(HttpContext httpContext, ApplicationUser user, bool rememberMe, bool requirePasswordChange);
    }

    /// <summary>
    /// ASP.NET Core cookie sign-in mirroring <c>CurrentUserExtensions.SetAuthCookie</c> (Forms ticket userData shape).
    /// </summary>
    public sealed class AssetManagementAuthCookieIssuer : IAssetManagementAuthCookieIssuer
    {
        private readonly AssetManagementAuthenticationOptions _authOptions;

        public AssetManagementAuthCookieIssuer(IOptions<AssetManagementAuthenticationOptions> authOptions)
        {
            _authOptions = authOptions.Value;
        }

        public Task SignInAsync(HttpContext httpContext, ApplicationUser user, bool rememberMe, bool requirePasswordChange)
        {
            if (user == null || string.IsNullOrWhiteSpace(user.Id))
            {
                return Task.CompletedTask;
            }

            var userAgent = httpContext.Request.Headers.UserAgent.ToString();
            var uaHash = UserAgentFingerprint.Compute(userAgent);
            var userData = AuthTicketHelper.BuildUserData(
                user.Id,
                user.OrganizationId,
                user.AccessToken,
                uaHash,
                requirePasswordChange);

            var name = string.IsNullOrWhiteSpace(user.Email) ? user.Id : user.Email;
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.UserData, userData),
                new Claim("UserId", user.Id)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);
            var expires = DateTimeOffset.UtcNow.AddMinutes(_authOptions.ExpireMinutes);

            var props = new AuthenticationProperties
            {
                IsPersistent = rememberMe,
                ExpiresUtc = rememberMe ? expires : null,
                AllowRefresh = _authOptions.SlidingExpiration
            };

            return httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, props);
        }
    }
}