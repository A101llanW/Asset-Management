namespace AssetManagement.Web.Core.Security
{
    /// <summary>
    /// ASP.NET Core Data Protection settings (production equivalent of legacy machineKey.config).
    /// </summary>
    public sealed class AssetManagementDataProtectionOptions
    {
        public const string SectionName = "DataProtection";

        public string ApplicationName { get; set; } = "AssetManagement";

        /// <summary>Shared directory for the key ring (web farms). Mirrors deploying machineKey.config to every node.</summary>
        public string KeyPath { get; set; }
    }
}