using AssetManagement.Application.Contracts;
using AssetManagement.Infrastructure.Hosting;
using AssetManagement.Infrastructure.Security;

namespace AssetManagement.Infrastructure.Services
{
    public class HttpCurrentUserContext : ICurrentUserContext
    {
        public string UserId
        {
            get
            {
                var principal = RequestAmbient.Principal;
                return principal == null ? null : FormsAuthHelper.GetUserId(principal);
            }
        }

        public string UserName
        {
            get
            {
                var principal = RequestAmbient.Principal;
                return principal != null && principal.Identity != null && principal.Identity.IsAuthenticated
                    ? principal.Identity.Name
                    : null;
            }
        }

        public string IPAddress
        {
            get { return RequestAmbient.UserHostAddress; }
        }
    }
}