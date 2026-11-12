namespace AssetManagement.Application.Contracts
{
    /// <summary>
    /// Platform-level settings (OrganizationId IS NULL) with Web.config fallback.
    /// Web.config keys: SmtpHost, SmtpPort, SmtpUser, SmtpPassword, SmtpEnableSsl, FromEmail, FromName, ExternalBaseUrl
    /// Also used for GA4 (Ga4Enabled / Ga4MeasurementId) once migration 113 allows NULL OrganizationId on SystemSetting.
    /// </summary>
    public interface IPlatformSettingsService
    {
        string GetSetting(string key, string defaultValue);

        /// <summary>
        /// True when a platform SystemSetting row exists for the key (OrganizationId IS NULL), even if the value is blank.
        /// False when no row exists (or the lookup failed). Used by GA4 so "no DB row" can fall back to Web.config.
        /// </summary>
        bool TryGetSetting(string key, out string value);

        void SetSetting(string key, string value, string description);

        string GetExternalBaseUrl();
    }
}
