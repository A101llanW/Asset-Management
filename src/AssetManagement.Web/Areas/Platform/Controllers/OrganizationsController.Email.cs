using System;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Email;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services.Approvals;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Web.Filters;
using AssetManagement.Infrastructure.Security;
using AssetManagement.Web.Security;
using AssetManagement.Web.ViewModels;

namespace AssetManagement.Web.Areas.Platform.Controllers
{
    public partial class OrganizationsController
    {
        [PermissionAuthorize("Platform.Organizations.Manage")]
        [HttpGet]
        public ActionResult Email(int id)
        {
            EnsurePlatformAccess();
            var organization = _unitOfWork.Repository<Organization>().GetById(id);
            if (organization == null)
            {
                return HttpNotFound();
            }

            _organizationScope.SetOrganizationFilterOverride(id);
            try
            {
                return View(BuildPlatformSmtpViewModel(id, organization.Name, null));
            }
            finally
            {
                _organizationScope.SetOrganizationFilterOverride(null);
            }
        }

        [PermissionAuthorize("Platform.Organizations.Manage")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Email")]
        public ActionResult EmailPost(int id, CompanySmtpSettingsViewModel model)
        {
            EnsurePlatformAccess();
            var organization = _unitOfWork.Repository<Organization>().GetById(id);
            if (organization == null)
            {
                return HttpNotFound();
            }

            model = model ?? new CompanySmtpSettingsViewModel();
            _organizationScope.SetOrganizationFilterOverride(id);
            try
            {
                var store = ResolveSmtpStore();
                if (store == null || !store.IsAvailable())
                {
                    TempData["Error"] = "Company email settings are not available yet (database update 094 has not been applied). Emails use the platform default.";
                    return RedirectToAction("Email", new { id = id });
                }

                var before = store.Get(id);
                var after = before == null
                    ? new OrganizationSmtpSettingsRecord { OrganizationId = id }
                    : before.Clone();
                after.OrganizationId = id;
                after.Host = TrimOrNull(model.Host);
                after.Port = model.Port;
                after.UseSsl = model.UseSsl;
                after.Username = TrimOrNull(model.Username);
                after.FromAddress = TrimOrNull(model.FromAddress);
                after.FromDisplayName = TrimOrNull(model.FromDisplayName);
                after.IsEnabled = model.IsEnabled;
                after.IsActive = true;

                var passwordChange = SmtpSettingsAudit.PasswordUnchanged;
                if (model.ClearPassword)
                {
                    if (after.HasPassword)
                    {
                        passwordChange = SmtpSettingsAudit.PasswordCleared;
                    }

                    after.PasswordEncrypted = null;
                }
                else if (!string.IsNullOrEmpty(model.NewPassword))
                {
                    after.PasswordEncrypted = ResolveSecretProtector().Protect(model.NewPassword);
                    passwordChange = SmtpSettingsAudit.PasswordChanged;
                }

                if (after.FromAddress != null && !SmtpSettingsResolution.IsValidEmailAddress(after.FromAddress))
                {
                    ModelState.AddModelError("FromAddress", "Enter a valid From address (for example noreply@yourcompany.com).");
                }

                if (after.IsEnabled)
                {
                    var reason = SmtpSettingsResolution.GetIncompleteReason(after, true);
                    if (reason != null)
                    {
                        ModelState.AddModelError(string.Empty, reason + " Complete it, or untick \"Use own SMTP server for this company\" to keep the platform default.");
                    }
                }

                if (!ModelState.IsValid)
                {
                    return View("Email", BuildPlatformSmtpViewModel(id, organization.Name, model));
                }

                store.Save(after, User.GetUserId());
                SaveApprovalReminderDays(model.ApprovalReminderDays);

                if (_auditWriter != null)
                {
                    _auditWriter.Write(
                        SmtpSettingsAudit.ActionFor(before, after, passwordChange),
                        SmtpSettingsAudit.EntityType,
                        id.ToString(),
                        SmtpSettingsAudit.Snapshot(before),
                        SmtpSettingsAudit.Snapshot(after, passwordChange));
                }

                TempData["Message"] = after.IsEnabled
                    ? "Company email settings saved. Emails for this company now go through " + after.Host + ":" + after.Port + "."
                    : "Company email settings saved. Emails for this company use the platform default.";
                return RedirectToAction("Email", new { id = id });
            }
            finally
            {
                _organizationScope.SetOrganizationFilterOverride(null);
            }
        }

        [PermissionAuthorize("Platform.Organizations.Manage")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SendTestEmail(int id, string testRecipient)
        {
            EnsurePlatformAccess();
            var organization = _unitOfWork.Repository<Organization>().GetById(id);
            if (organization == null)
            {
                return HttpNotFound();
            }

            string recipient;
            string recipientError;
            if (!SmtpSettingsResolution.TryResolveTestRecipient(testRecipient, out recipient, out recipientError))
            {
                TempData["Error"] = recipientError;
                return RedirectToAction("Email", new { id = id });
            }

            var store = ResolveSmtpStore();
            var record = store == null ? null : store.Get(id);
            var settings = SmtpSettingsResolution.Resolve(record, null, ResolveSecretProtector(), false);
            if (settings == null)
            {
                TempData["Error"] = "Save the company SMTP host, port and From address first. "
                    + SmtpSettingsResolution.GetIncompleteReason(record, false);
                return RedirectToAction("Email", new { id = id });
            }

            var emailService = DependencyResolver.Current.GetService<IEmailService>();
            if (emailService == null)
            {
                TempData["Error"] = "Email service is unavailable.";
                return RedirectToAction("Email", new { id = id });
            }

            string errorMessage;
            var route = settings.DescribeRoute();
            if (emailService.ForSettings(settings).SendTestEmail(recipient, out errorMessage))
            {
                TempData["Message"] = "Test email sent to " + recipient + " through " + route + "."
                    + (record != null && record.IsEnabled ? string.Empty : " Company SMTP is still off, so other emails keep using the platform default until you turn it on.");
            }
            else
            {
                TempData["Error"] = "Test email through " + route + " failed: "
                    + (string.IsNullOrWhiteSpace(errorMessage) ? "unknown error." : errorMessage);
            }

            return RedirectToAction("Email", new { id = id });
        }

        private CompanySmtpSettingsViewModel BuildPlatformSmtpViewModel(int organizationId, string organizationName, CompanySmtpSettingsViewModel posted)
        {
            var store = ResolveSmtpStore();
            var available = store != null && store.IsAvailable();
            var record = available ? store.Get(organizationId) : null;
            var model = posted ?? new CompanySmtpSettingsViewModel();
            if (posted == null && record != null)
            {
                model.IsEnabled = record.IsEnabled;
                model.Host = record.Host;
                model.Port = record.Port;
                model.UseSsl = record.UseSsl;
                model.Username = record.Username;
                model.FromAddress = record.FromAddress;
                model.FromDisplayName = record.FromDisplayName;
            }

            model.NewPassword = null;
            model.ClearPassword = false;
            ModelState.Remove("NewPassword");
            ModelState.Remove("ClearPassword");
            if (posted == null)
            {
                model.TestRecipient = null;
            }

            model.OrganizationId = organizationId;
            model.OrganizationName = organizationName;
            if (posted == null)
            {
                var settingRows = _unitOfWork.Repository<SystemSetting>().GetAll();
                model.ApprovalReminderDays = NotificationSettingsHelper.GetApprovalReminderDays(settingRows);
            }
            else if (model.ApprovalReminderDays < 1)
            {
                model.ApprovalReminderDays = NotificationSettingsHelper.ApprovalReminderDaysDefault;
            }

            model.StoreAvailable = available;
            model.HasStoredPassword = record != null && record.HasPassword;
            model.UsesOwnSmtp = SmtpSettingsResolution.IsUsable(record);
            model.CanSendTest = SmtpSettingsResolution.GetIncompleteReason(record, false) == null;
            if (!available)
            {
                model.CurrentRouteLabel = "Platform default";
                model.CurrentRouteDetail = "Company email settings are not available yet (database update 094 pending).";
            }
            else if (model.UsesOwnSmtp)
            {
                model.CurrentRouteLabel = "Own SMTP";
                model.CurrentRouteDetail = "Emails for this company go through " + record.Host + ":" + record.Port + ".";
            }
            else
            {
                model.CurrentRouteLabel = "Platform default";
                model.CurrentRouteDetail = SmtpSettingsResolution.GetIncompleteReason(record, true) + " Emails for this company use the platform default.";
            }

            if (record != null)
            {
                var stamp = record.UpdatedAt ?? record.CreatedAt;
                model.LastUpdatedLabel = KenyaTimeHelper.FormatUtc(stamp) + " " + KenyaTimeHelper.DisplayAbbreviation;
            }

            return model;
        }

        private void SaveApprovalReminderDays(int days)
        {
            var repository = _unitOfWork.Repository<SystemSetting>();
            var settings = ApprovalWorkflowSettingsHelper.ToDictionary(repository.GetAll());
            var value = ApprovalReminderService.ClampReminderDays(days).ToString();
            var key = NotificationSettingsHelper.ApprovalReminderDaysKey;
            SystemSetting existing;
            if (!settings.TryGetValue(key, out existing) || existing == null)
            {
                existing = new SystemSetting
                {
                    SettingKey = key,
                    SettingValue = value,
                    Description = "Days a pending requisition or asset request waits before (and between) approval reminder emails."
                };
                repository.Add(existing);
            }
            else
            {
                existing.SettingValue = value;
                existing.Description = "Days a pending requisition or asset request waits before (and between) approval reminder emails.";
                repository.Update(existing);
            }

            _unitOfWork.SaveChanges();
        }

        private static IOrganizationSmtpSettingsStore ResolveSmtpStore()
        {
            return DependencyResolver.Current.GetService<IOrganizationSmtpSettingsStore>();
        }

        private static ISecretProtector ResolveSecretProtector()
        {
            return DependencyResolver.Current.GetService<ISecretProtector>() ?? new EncryptionHelperSecretProtector();
        }

        private static string TrimOrNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}