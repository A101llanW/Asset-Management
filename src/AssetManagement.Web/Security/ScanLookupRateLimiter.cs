using System;
using System.Web;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Web.Helpers;

namespace AssetManagement.Web.Security
{
    public static class ScanLookupRateLimiter
    {
        /// <summary>Public QR page (signed out): per tenant + IP, unchanged.</summary>
        public const int PublicLimitPerMinute = 30;

        /// <summary>
        /// 2026-11-12 16:15 EAT (QA): signed-in staff got HTTP 429 on Lookup / LookupJson because everyone on the school network
        /// shares one IP and one 30/min bucket with the public QR page (plus the scan card photo request). Signed-in users now
        /// get their own per-user bucket with a higher limit; the signed-out public bucket is unchanged.
        /// </summary>
        public const int SignedInLimitPerMinute = 240;

        public static bool TryAcquire(HttpContextBase context, IDistributedRateLimiter limiter)
        {
            if (context == null || context.Request == null)
            {
                return true;
            }

            var tenant = TenantUrlHelper.GetTenantToken(context);
            var address = context.Request.UserHostAddress ?? "unknown";
            var identity = context.User == null ? null : context.User.Identity;
            var signedIn = identity != null && identity.IsAuthenticated && !string.IsNullOrWhiteSpace(identity.Name);
            return Acquire(limiter, tenant, address, signedIn ? identity.Name : null);
        }

        /// <summary>Key + limit choice (unit tested). userName null/empty = signed out.</summary>
        public static bool Acquire(IDistributedRateLimiter limiter, string tenant, string address, string userName)
        {
            if (limiter == null)
            {
                return false;
            }

            var scope = string.IsNullOrWhiteSpace(tenant) ? "global" : tenant;
            if (!string.IsNullOrWhiteSpace(userName))
            {
                return limiter.TryAcquire("scan-lookup-user|" + scope + "|" + userName.Trim().ToLowerInvariant(), SignedInLimitPerMinute, TimeSpan.FromMinutes(1));
            }

            return limiter.TryAcquire("scan-lookup|" + scope + "|" + (address ?? "unknown"), PublicLimitPerMinute, TimeSpan.FromMinutes(1));
        }
    }
}
