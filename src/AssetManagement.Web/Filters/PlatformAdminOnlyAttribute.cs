using System;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using AssetManagement.Web.Helpers;

namespace AssetManagement.Web.Filters
{
    /// <summary>
    /// SuperAdmin (system "Platform Admin" role) only. Use together with the normal permission filter for pages that a
    /// granted permission alone must not open, e.g. Platform > GA4 Analytics. Anonymous users go to the login page;
    /// any other signed-in user gets the in-app 403 page (plain 403 for AJAX/JSON).
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
    public sealed class PlatformAdminOnlyAttribute : AuthorizeAttribute
    {
        public const string DeniedMessage = "Only a SuperAdmin can open this page.";

        private static Func<IPrincipal, bool> _isPlatformAdmin = PlatformAdminHelper.IsPlatformAdmin;

        /// <summary>Test seam: replaces the SuperAdmin check (default: PlatformAdminHelper.IsPlatformAdmin). Null restores the default.</summary>
        public static Func<IPrincipal, bool> IsPlatformAdminCheck
        {
            get { return _isPlatformAdmin; }
            set { _isPlatformAdmin = value ?? PlatformAdminHelper.IsPlatformAdmin; }
        }

        protected override bool AuthorizeCore(HttpContextBase httpContext)
        {
            if (httpContext == null || httpContext.User == null || httpContext.User.Identity == null
                || !httpContext.User.Identity.IsAuthenticated)
            {
                return false;
            }

            return _isPlatformAdmin(httpContext.User);
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            var user = filterContext.HttpContext == null ? null : filterContext.HttpContext.User;
            if (user == null || user.Identity == null || !user.Identity.IsAuthenticated)
            {
                TenantLoginRedirect.RedirectToLogin(filterContext);
                return;
            }

            filterContext.Result = ForbiddenResults.Create(filterContext, DeniedMessage);
        }
    }
}
