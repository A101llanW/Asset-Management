using System;
using System.IO;
using AssetManagement.Web.Core.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssetManagement.Web.Core.DependencyInjection
{
    public static class AssetManagementAuthenticationExtensions
    {
        public static IServiceCollection AddAssetManagementAuthentication(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            services.Configure<AssetManagementAuthenticationOptions>(configuration.GetSection(AssetManagementAuthenticationOptions.SectionName));
            services.Configure<AssetManagementDataProtectionOptions>(configuration.GetSection(AssetManagementDataProtectionOptions.SectionName));

            var authSection = configuration.GetSection(AssetManagementAuthenticationOptions.SectionName);
            var authOptions = authSection.Get<AssetManagementAuthenticationOptions>() ?? new AssetManagementAuthenticationOptions();
            var requireSecure = authOptions.RequireSecureCookies
                || string.Equals(configuration["RequireSecureCookies"], "true", StringComparison.OrdinalIgnoreCase);

            var dataProtection = services.AddDataProtection();
            var dpOptions = configuration.GetSection(AssetManagementDataProtectionOptions.SectionName).Get<AssetManagementDataProtectionOptions>()
                ?? new AssetManagementDataProtectionOptions();
            if (!string.IsNullOrWhiteSpace(dpOptions.ApplicationName))
            {
                dataProtection.SetApplicationName(dpOptions.ApplicationName);
            }

            if (!string.IsNullOrWhiteSpace(dpOptions.KeyPath) && !environment.IsDevelopment())
            {
                var keyDirectory = new DirectoryInfo(dpOptions.KeyPath);
                if (!keyDirectory.Exists)
                {
                    keyDirectory.Create();
                }

                dataProtection.PersistKeysToFileSystem(keyDirectory);
            }

            services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = authOptions.CookieName ?? ".ASPXAUTH";
                    options.LoginPath = authOptions.LoginPath ?? "/Account/Login";
                    options.ExpireTimeSpan = TimeSpan.FromMinutes(authOptions.ExpireMinutes > 0 ? authOptions.ExpireMinutes : 120);
                    options.SlidingExpiration = authOptions.SlidingExpiration;
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = requireSecure
                        ? CookieSecurePolicy.Always
                        : CookieSecurePolicy.SameAsRequest;
                    options.Events.OnValidatePrincipal = async context =>
                    {
                        var validator = context.HttpContext.RequestServices.GetRequiredService<AssetManagementCookiePrincipalValidator>();
                        await validator.ValidateAsync(context).ConfigureAwait(false);
                    };
                });

            services.AddScoped<AssetManagementCookiePrincipalValidator>();

            return services;
        }
    }
}