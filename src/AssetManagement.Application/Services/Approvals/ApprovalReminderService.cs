using System;
using System.Globalization;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;

namespace AssetManagement.Application.Services.Approvals
{
    public static class ApprovalReminderItemTypes
    {
        public const string Requisition = "Requisition";
        public const string AssetRequest = "AssetRequest";
    }

    public class ApprovalReminderService : IApprovalReminderService
    {
        public const int DefaultReminderDays = 5;
        public const int MaxReminderDays = 365;

        private readonly IApprovalReminderSource _source;
        private readonly IApprovalReminderSentLogStore _sentLog;
        private readonly IEmailService _emailService;
        private readonly Func<DateTime> _utcNow;
        private readonly string _externalBaseUrl;

        public ApprovalReminderService(
            IApprovalReminderSource source,
            IApprovalReminderSentLogStore sentLog,
            IEmailService emailService,
            Func<DateTime> utcNow,
            string externalBaseUrl)
        {
            if (source == null)
            {
                throw new ArgumentNullException("source");
            }

            if (sentLog == null)
            {
                throw new ArgumentNullException("sentLog");
            }

            if (emailService == null)
            {
                throw new ArgumentNullException("emailService");
            }

            _source = source;
            _sentLog = sentLog;
            _emailService = emailService;
            _utcNow = utcNow ?? new Func<DateTime>(() => DateTime.UtcNow);
            _externalBaseUrl = externalBaseUrl;
        }

        public static int ClampReminderDays(int days)
        {
            if (days < 1)
            {
                return DefaultReminderDays;
            }

            if (days > MaxReminderDays)
            {
                return MaxReminderDays;
            }

            return days;
        }

        public static int AgeDays(DateTime clockStartUtc, DateTime utcNow)
        {
            var start = clockStartUtc.Kind == DateTimeKind.Utc
                ? clockStartUtc
                : DateTime.SpecifyKind(clockStartUtc, DateTimeKind.Utc);
            var now = utcNow.Kind == DateTimeKind.Utc
                ? utcNow
                : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
            var days = (int)(now - start).TotalDays;
            return days < 0 ? 0 : days;
        }

        /// <summary>
        /// Period 0 means not due yet. Period 1 is the first reminder (age &gt;= N), period 2 the repeat at 2N, and so on.
        /// </summary>
        public static int PeriodIndex(int ageDays, int reminderDays)
        {
            var n = ClampReminderDays(reminderDays);
            if (ageDays < n)
            {
                return 0;
            }

            return ageDays / n;
        }

        public ApprovalReminderRunResult RunOnce(DateTime? utcNow)
        {
            var result = new ApprovalReminderRunResult();
            if (_sentLog.IsAvailable() == false)
            {
                return result;
            }

            var now = utcNow.HasValue ? utcNow.Value : _utcNow();
            var orgIds = _source.GetOrganizationIds() ?? new int[0];
            for (var i = 0; i < orgIds.Count; i++)
            {
                result.OrganizationsScanned++;
                ProcessOrganization(orgIds[i], now, result);
            }

            return result;
        }

        private void ProcessOrganization(int organizationId, DateTime utcNow, ApprovalReminderRunResult result)
        {
            var reminderDays = ClampReminderDays(_source.GetReminderDays(organizationId));
            var candidates = _source.GetPending(organizationId) ?? new ApprovalReminderCandidate[0];
            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (candidate == null)
                {
                    continue;
                }

                if (!string.Equals(candidate.ItemType, ApprovalReminderItemTypes.Requisition, StringComparison.Ordinal)
                    && !string.Equals(candidate.ItemType, ApprovalReminderItemTypes.AssetRequest, StringComparison.Ordinal))
                {
                    continue;
                }

                var age = AgeDays(candidate.ClockStartUtc, utcNow);
                var period = PeriodIndex(age, reminderDays);
                if (period < 1)
                {
                    continue;
                }

                var recipients = candidate.Recipients ?? new ApprovalReminderRecipient[0];
                for (var r = 0; r < recipients.Count; r++)
                {
                    var recipient = recipients[r];
                    if (recipient == null || string.IsNullOrWhiteSpace(recipient.Email) || string.IsNullOrWhiteSpace(recipient.UserId))
                    {
                        continue;
                    }

                    result.CandidatesDue++;
                    var stage = candidate.StageNumber < 1 ? 1 : candidate.StageNumber;
                    if (_sentLog.HasSent(organizationId, candidate.ItemType, candidate.ItemId, stage, recipient.UserId, period))
                    {
                        result.SkippedDuplicate++;
                        continue;
                    }

                    string error;
                    var sender = _emailService.ForOrganization(organizationId) ?? _emailService;
                    var subject = BuildSubject(candidate);
                    var body = BuildBody(candidate, recipient, age, reminderDays, period);
                    if (!sender.TrySendMessage(recipient.Email.Trim(), subject, body, out error))
                    {
                        result.Failed++;
                        continue;
                    }

                    _sentLog.Record(organizationId, candidate.ItemType, candidate.ItemId, stage, recipient.UserId, period, reminderDays, utcNow);
                    result.Sent++;
                }
            }
        }

        public static string BuildSubject(ApprovalReminderCandidate candidate)
        {
            var title = candidate == null || string.IsNullOrWhiteSpace(candidate.Title)
                ? "an item"
                : candidate.Title.Trim();
            if (candidate != null && string.Equals(candidate.ItemType, ApprovalReminderItemTypes.AssetRequest, StringComparison.Ordinal))
            {
                return "Reminder: asset request " + title + " is waiting for your approval";
            }

            return "Reminder: requisition " + title + " is waiting for your approval";
        }

        private string BuildBody(ApprovalReminderCandidate candidate, ApprovalReminderRecipient recipient, int ageDays, int reminderDays, int period)
        {
            var name = recipient != null && !string.IsNullOrWhiteSpace(recipient.DisplayName)
                ? recipient.DisplayName.Trim()
                : "there";
            var title = candidate == null || string.IsNullOrWhiteSpace(candidate.Title) ? "this item" : candidate.Title.Trim();
            var org = candidate == null || string.IsNullOrWhiteSpace(candidate.OrganizationName)
                ? "your company"
                : candidate.OrganizationName.Trim();
            var link = BuildLink(candidate);
            var kind = candidate != null && string.Equals(candidate.ItemType, ApprovalReminderItemTypes.AssetRequest, StringComparison.Ordinal)
                ? "asset request"
                : "requisition";
            return string.Format(
                CultureInfo.InvariantCulture,
                "<p>Hello {0},</p><p>The {1} <strong>{2}</strong> at {3} has been waiting for your approval for {4} day(s). This is reminder {5} (every {6} day(s) until it is completed).</p><p><a href=\"{7}\">Open the item</a></p><p>If you have already acted, you can ignore this message.</p>",
                System.Security.SecurityElement.Escape(name),
                kind,
                System.Security.SecurityElement.Escape(title),
                System.Security.SecurityElement.Escape(org),
                ageDays,
                period,
                reminderDays,
                System.Security.SecurityElement.Escape(link));
        }

        private string BuildLink(ApprovalReminderCandidate candidate)
        {
            if (candidate == null)
            {
                return "/PendingApprovals";
            }

            var path = "/PendingApprovals";
            if (!string.IsNullOrWhiteSpace(candidate.OrganizationSlug))
            {
                if (string.Equals(candidate.ItemType, ApprovalReminderItemTypes.Requisition, StringComparison.Ordinal))
                {
                    path = "/" + candidate.OrganizationSlug.Trim() + "/PurchaseRequests/Details/" + candidate.ItemId.ToString(CultureInfo.InvariantCulture);
                }
                else if (string.Equals(candidate.ItemType, ApprovalReminderItemTypes.AssetRequest, StringComparison.Ordinal))
                {
                    path = "/" + candidate.OrganizationSlug.Trim() + "/AssetRequests/Details/" + candidate.ItemId.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    path = "/" + candidate.OrganizationSlug.Trim() + "/PendingApprovals";
                }
            }

            if (string.IsNullOrWhiteSpace(_externalBaseUrl))
            {
                return path;
            }

            return _externalBaseUrl.TrimEnd('/') + path;
        }
    }
}