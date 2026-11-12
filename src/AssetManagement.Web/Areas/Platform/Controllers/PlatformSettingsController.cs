using System;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Security;
using AssetManagement.Domain.Entities;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;
using AssetManagement.Web.ViewModels;

namespace AssetManagement.Web.Areas.Platform.Controllers
{
    [PermissionAuthorize("Platform.Organizations.View")]
    public class PlatformSettingsController : Controller
    {
        private readonly IPlatformSettingsService _platformSettings;
        private readonly IEmailService _emailService;
        private readonly IAuditWriter _auditWriter;

        public PlatformSettingsController()
        {
            _platformSettings = DependencyResolver.Current.GetService<IPlatformSettingsService>();
            _emailService = DependencyResolver.Current.GetService<IEmailService>();
            _auditWriter = DependencyResolver.Current.GetService<IAuditWriter>();
        }

        [HttpGet]
        public ActionResult Email()
        {
            return View(BuildViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Email(PlatformEmailSettingsViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ApplyConfigurationStatus(model);
                return View(model);
            }

            if (_platformSettings == null)
            {
                TempData["Error"] = "Platform settings service is unavailable.";
                ApplyConfigurationStatus(model);
                return View(model);
            }

            _platformSettings.SetSetting("SmtpHost", model.SmtpHost, "SMTP server host");
            _platformSettings.SetSetting("SmtpPort", model.SmtpPort.ToString(), "SMTP server port");
            _platformSettings.SetSetting("SmtpUser", model.SmtpUser, "SMTP username");
            if (!string.IsNullOrWhiteSpace(model.SmtpPassword))
            {
                _platformSettings.SetSetting("SmtpPassword", model.SmtpPassword, "SMTP password");
            }

            _platformSettings.SetSetting("SmtpEnableSsl", model.SmtpEnableSsl.ToString(), "Enable SSL for SMTP");
            _platformSettings.SetSetting("FromEmail", model.FromEmail, "Outbound from email address");
            _platformSettings.SetSetting("FromName", model.FromName, "Outbound from display name");
            _platformSettings.SetSetting("ExternalBaseUrl", model.ExternalBaseUrl, "Public site base URL for password reset links");

            var urlWarning = AssetManagement.Application.Helpers.ExternalBaseUrlValidator.Validate(
                model.ExternalBaseUrl,
                Request == null ? null : Request.ApplicationPath);
            TempData["Message"] = urlWarning == null ? "Email settings saved." : "Email settings saved. Warning: " + urlWarning;
            return RedirectToAction("Email");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SendTestEmail(PlatformEmailSettingsViewModel model)
        {
            if (_emailService == null)
            {
                TempData["Error"] = "Email service is unavailable.";
                return RedirectToAction("Email");
            }

            string errorMessage;
            if (_emailService.SendTestEmail(model.TestRecipientEmail, out errorMessage))
            {
                TempData["Message"] = "Test email sent to " + model.TestRecipientEmail + ".";
            }
            else
            {
                TempData["Error"] = string.IsNullOrWhiteSpace(errorMessage)
                    ? "Test email could not be sent."
                    : errorMessage;
            }

            return RedirectToAction("Email");
        }

        [HttpGet]
        [PlatformAdminOnly]
        public ActionResult Analytics()
        {
            return View(BuildGa4ViewModel());
        }

        [HttpPost]
        [PlatformAdminOnly]
        [ValidateAntiForgeryToken]
        public ActionResult Analytics(PlatformGa4SettingsViewModel model)
        {
            if (model == null)
            {
                model = new PlatformGa4SettingsViewModel();
            }

            if (_platformSettings == null)
            {
                TempData["Error"] = "Platform settings service is unavailable.";
                return View(BuildGa4ViewModel(model));
            }

            string normalizedId;
            if (!Ga4AnalyticsRules.TryValidateMeasurementIdInput(model.MeasurementId, out normalizedId))
            {
                ModelState.AddModelError("MeasurementId", "Enter a GA4 measurement ID like G-XXXXXXXXXX (G- then letters or digits only, up to " + Ga4AnalyticsRules.MaxMeasurementIdLength + " characters), or leave it blank to use the Web.config ID.");
                model.MeasurementId = normalizedId;
                return View(BuildGa4ViewModel(model));
            }

            model.MeasurementId = normalizedId;

            string oldEnabled;
            string oldId;
            var hadEnabled = _platformSettings.TryGetSetting(Ga4AnalyticsRules.EnabledSettingKey, out oldEnabled);
            _platformSettings.TryGetSetting(Ga4AnalyticsRules.MeasurementIdKey, out oldId);
            var oldSummary = FormatGa4Audit(hadEnabled, oldEnabled, oldId);

            try
            {
                _platformSettings.SetSetting(
                    Ga4AnalyticsRules.EnabledSettingKey,
                    model.Enabled ? "true" : "false",
                    "GA4 analytics on/off (platform, SuperAdmin). false = off even when Web.config has an ID.");
                _platformSettings.SetSetting(
                    Ga4AnalyticsRules.MeasurementIdKey,
                    normalizedId,
                    "GA4 measurement ID (platform, SuperAdmin). Blank = use Web.config Ga4MeasurementId.");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Could not save GA4 settings. If this is the first save, run migration 113 (SystemSetting platform NULL) first. Details: " + ex.Message;
                return View(BuildGa4ViewModel(model));
            }

            var newSummary = FormatGa4Audit(true, model.Enabled ? "true" : "false", normalizedId);
            if (_auditWriter != null)
            {
                _auditWriter.Write(
                    "Platform.Ga4Settings.Update",
                    nameof(SystemSetting),
                    "Ga4",
                    oldSummary,
                    newSummary);
            }

            TempData["Message"] = !model.Enabled
                ? "GA4 settings saved. Analytics is off (no banner, no gtag script)."
                : (normalizedId.Length > 0
                    ? "GA4 settings saved. Using " + normalizedId + " on production hosts (consent still required)."
                    : "GA4 settings saved. No ID stored here, so the Web.config Ga4MeasurementId is used (off if that is empty).");
            return RedirectToAction("Analytics");
        }

        private static string FormatGa4Audit(bool managed, string enabledRaw, string measurementId)
        {
            if (!managed)
            {
                return "ManagedInDatabase=false";
            }

            return "ManagedInDatabase=true; Enabled=" + (Ga4AnalyticsRules.ParseFlag(enabledRaw) ? "true" : "false")
                + "; MeasurementId=" + (Ga4AnalyticsRules.NormalizeMeasurementId(measurementId) ?? "(none)");
        }

        private PlatformGa4SettingsViewModel BuildGa4ViewModel(PlatformGa4SettingsViewModel posted = null)
        {
            var model = posted ?? new PlatformGa4SettingsViewModel();
            var runtime = Ga4AnalyticsHelper.ResolveRuntimeConfig();

            if (posted == null && _platformSettings != null)
            {
                string dbEnabled;
                model.ManagedInDatabase = _platformSettings.TryGetSetting(Ga4AnalyticsRules.EnabledSettingKey, out dbEnabled);
                model.Enabled = !model.ManagedInDatabase || Ga4AnalyticsRules.ParseFlag(dbEnabled);
                string dbId;
                _platformSettings.TryGetSetting(Ga4AnalyticsRules.MeasurementIdKey, out dbId);
                model.MeasurementId = Ga4AnalyticsRules.NormalizeMeasurementId(dbId) ?? (dbId ?? string.Empty).Trim();
            }
            else if (posted != null && _platformSettings != null)
            {
                string ignored;
                model.ManagedInDatabase = _platformSettings.TryGetSetting(Ga4AnalyticsRules.EnabledSettingKey, out ignored);
            }

            model.EffectivelyOn = Ga4AnalyticsRules.IsEffectivelyOn(runtime);
            model.WebConfigFallbackId = Ga4AnalyticsRules.NormalizeMeasurementId(
                System.Configuration.ConfigurationManager.AppSettings[Ga4AnalyticsRules.MeasurementIdKey]);
            if (runtime.FromDatabase)
            {
                model.StatusSummary = model.EffectivelyOn
                    ? "On: using " + runtime.MeasurementId + " (set here by SuperAdmin). The banner and gtag load only on nanosoft.africa / www.nanosoft.africa."
                    : "Off (turned off here by SuperAdmin). No consent banner and no gtag script.";
            }
            else
            {
                model.StatusSummary = model.EffectivelyOn
                    ? "On: using " + runtime.MeasurementId + " from Web.config (no ID stored here). The banner and gtag load only on nanosoft.africa / www.nanosoft.africa."
                    : "Off: no ID stored here and no valid Ga4MeasurementId in Web.config.";
            }

            return model;
        }

        private PlatformEmailSettingsViewModel BuildViewModel()
        {
            if (_platformSettings == null)
            {
                return ApplyConfigurationStatus(new PlatformEmailSettingsViewModel());
            }

            int port;
            if (!int.TryParse(_platformSettings.GetSetting("SmtpPort", "587"), out port))
            {
                port = 587;
            }

            bool enableSsl;
            if (!bool.TryParse(_platformSettings.GetSetting("SmtpEnableSsl", "true"), out enableSsl))
            {
                enableSsl = true;
            }

            return ApplyConfigurationStatus(new PlatformEmailSettingsViewModel
            {
                SmtpHost = _platformSettings.GetSetting("SmtpHost", string.Empty),
                SmtpPort = port,
                SmtpUser = _platformSettings.GetSetting("SmtpUser", string.Empty),
                SmtpEnableSsl = enableSsl,
                FromEmail = _platformSettings.GetSetting("FromEmail", string.Empty),
                FromName = _platformSettings.GetSetting("FromName", "Asset Management Module"),
                ExternalBaseUrl = _platformSettings.GetExternalBaseUrl()
            });
        }

        private PlatformEmailSettingsViewModel ApplyConfigurationStatus(PlatformEmailSettingsViewModel model)
        {
            if (model == null)
            {
                model = new PlatformEmailSettingsViewModel();
            }

            if (_emailService == null)
            {
                model.ConfigurationSummary = "Email service is unavailable.";
                model.ConfigurationIsReady = false;
                model.ConfigurationIsBlocking = DeploymentSecuritySettings.RequiresSmtpForAuthEmails;
                return model;
            }

            var status = _emailService.GetConfigurationStatus();
            model.ConfigurationSummary = status.GetSummary();
            model.ConfigurationIsReady = status.IsReadyForAuthDelivery;
            model.ConfigurationIsBlocking = status.IsBlockingProductionAuth;
            return model;
        }
    }
}
