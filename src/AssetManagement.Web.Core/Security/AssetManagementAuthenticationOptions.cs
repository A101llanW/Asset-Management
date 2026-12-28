namespace AssetManagement.Web.Core.Security
{
    public sealed class AssetManagementAuthenticationOptions
    {
        public const string SectionName = "Authentication";

        /// <summary>Forms-auth compatible cookie name (default <c>.ASPXAUTH</c>).</summary>
        public string CookieName { get; set; } = ".ASPXAUTH";

        public string LoginPath { get; set; } = "/Account/Login";

        public int ExpireMinutes { get; set; } = 120;

        public bool SlidingExpiration { get; set; } = true;

        public bool RequireSecureCookies { get; set; }
    }
}