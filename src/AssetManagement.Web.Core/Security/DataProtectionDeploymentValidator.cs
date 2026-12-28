using System;
using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AssetManagement.Web.Core.Security
{
    /// <summary>
    /// Warns when Release builds lack an explicit Data Protection key ring (ASP.NET Core equivalent of machineKey.config).
    /// </summary>
    public static class DataProtectionDeploymentValidator
    {
        private const string PlaceholderToken = "REPLACE_WITH_";

        public static void WarnIfMissingInProduction(
            IWebHostEnvironment environment,
            IOptions<AssetManagementDataProtectionOptions> options)
        {
            if (environment.IsDevelopment())
            {
                return;
            }

            var settings = options?.Value;
            var keyPath = settings == null ? null : settings.KeyPath;

            if (string.IsNullOrWhiteSpace(keyPath))
            {
                Trace.TraceWarning(
                    "AssetManagement: DataProtection:KeyPath is not configured. Authentication cookies may fail across app restarts or web-farm nodes. "
                    + "Set DataProtection:KeyPath to a shared folder (see dataProtection.config.example) and deploy the same key ring to every IIS node.");
                return;
            }

            if (ContainsPlaceholder(keyPath))
            {
                Trace.TraceWarning(
                    "AssetManagement: DataProtection:KeyPath still contains placeholder values. Replace REPLACE_WITH_* tokens before go-live.");
            }
        }

        private static bool ContainsPlaceholder(string value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && value.IndexOf(PlaceholderToken, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}