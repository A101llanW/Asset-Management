using System.ComponentModel.DataAnnotations;

namespace AssetManagement.Web.ViewModels
{
    public class PlatformGa4SettingsViewModel
    {
        [Display(Name = "Enable GA4 analytics")]
        public bool Enabled { get; set; }

        [Display(Name = "Measurement ID")]
        [StringLength(32)]
        public string MeasurementId { get; set; }

        /// <summary>True when a platform Ga4Enabled SystemSetting row already exists.</summary>
        public bool ManagedInDatabase { get; set; }

        public bool EffectivelyOn { get; set; }

        /// <summary>Valid Web.config Ga4MeasurementId (the fallback when no ID is stored here), or null.</summary>
        public string WebConfigFallbackId { get; set; }

        public string StatusSummary { get; set; }
    }
}