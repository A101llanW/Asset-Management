using System.Security.Claims;
using System.Security.Principal;

namespace AssetManagement.Infrastructure.Security
{
    public static class FormsAuthHelper
    {
        public static string GetUserId(IPrincipal principal)
        {
            if (principal == null || principal.Identity == null || !principal.Identity.IsAuthenticated)
            {
                return null;
            }

            var claimsPrincipal = principal as ClaimsPrincipal;
            if (claimsPrincipal != null)
            {
                var userDataClaim = claimsPrincipal.FindFirst(ClaimTypes.UserData);
                if (userDataClaim != null && !string.IsNullOrWhiteSpace(userDataClaim.Value))
                {
                    return ExtractUserIdFromTicketData(userDataClaim.Value);
                }

                var explicitId = claimsPrincipal.FindFirst("UserId");
                if (explicitId != null && !string.IsNullOrWhiteSpace(explicitId.Value))
                {
                    return explicitId.Value;
                }
            }

            return null;
        }

        private static string ExtractUserIdFromTicketData(string userData)
        {
            if (string.IsNullOrWhiteSpace(userData))
            {
                return null;
            }

            var pipeIndex = userData.IndexOf('|');
            return pipeIndex < 0 ? userData : userData.Substring(0, pipeIndex);
        }
    }
}