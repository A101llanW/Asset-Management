using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Email;
using AssetManagement.Application.Security;
using AssetManagement.Application.Services.Approvals;
using NUnit.Framework;

namespace AssetManagement.Tests.Approvals
{
    [TestFixture]
    public class ApprovalReminderServiceTests
    {
        [Test]
        public void ClampReminderDays_DefaultsAndCaps()
        {
            Assert.AreEqual(5, ApprovalReminderService.ClampReminderDays(0));
            Assert.AreEqual(5, ApprovalReminderService.ClampReminderDays(-3));
            Assert.AreEqual(365, ApprovalReminderService.ClampReminderDays(400));
            Assert.AreEqual(7, ApprovalReminderService.ClampReminderDays(7));
        }

        [Test]
        public void PeriodIndex_NotDueUntilN_ThenRepeatsEveryN()
        {
            Assert.AreEqual(0, ApprovalReminderService.PeriodIndex(4, 5));
            Assert.AreEqual(1, ApprovalReminderService.PeriodIndex(5, 5));
            Assert.AreEqual(1, ApprovalReminderService.PeriodIndex(9, 5));
            Assert.AreEqual(2, ApprovalReminderService.PeriodIndex(10, 5));
            Assert.AreEqual(3, ApprovalReminderService.PeriodIndex(15, 5));
        }

        [Test]
        public void RunOnce_SendsFirstReminder_SkipsDuplicate_ThenRepeatsNextPeriod()
        {
            var clock = new DateTime(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);
            var source = new FakeSource
            {
                ReminderDays = 5,
                OrganizationIds = new List<int> { 13 },
                Pending = new List<ApprovalReminderCandidate>
                {
                    Candidate(ApprovalReminderItemTypes.Requisition, 41, clock.AddDays(-5), "REQ-41")
                }
            };
            var sentLog = new MemorySentLog();
            var email = new CapturingEmailService();
            var service = new ApprovalReminderService(source, sentLog, email, () => clock, "https://app.test");

            var first = service.RunOnce(clock);
            Assert.AreEqual(1, first.Sent);
            Assert.AreEqual(0, first.SkippedDuplicate);
            Assert.AreEqual(1, email.Sent.Count);
            StringAssert.Contains("requisition", email.Sent[0].Subject.ToLowerInvariant());
            StringAssert.Contains("/acme/PurchaseRequests/Details/41", email.Sent[0].Body);
            Assert.AreEqual("approver@example.test", email.Sent[0].To);
            Assert.AreEqual(13, email.OrganizationIds[0]);

            var againSamePeriod = service.RunOnce(clock.AddDays(2));
            Assert.AreEqual(0, againSamePeriod.Sent);
            Assert.AreEqual(1, againSamePeriod.SkippedDuplicate);

            var repeat = service.RunOnce(clock.AddDays(5));
            Assert.AreEqual(1, repeat.Sent);
            Assert.AreEqual(2, email.Sent.Count);
            Assert.AreEqual(2, sentLog.Rows.Count);
        }

        [Test]
        public void RunOnce_IgnoresTransfersAndItemsWithoutEmail_AndRecordsFailures()
        {
            var clock = new DateTime(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);
            var source = new FakeSource
            {
                ReminderDays = 5,
                OrganizationIds = new List<int> { 13 },
                Pending = new List<ApprovalReminderCandidate>
                {
                    Candidate("Transfer", 9, clock.AddDays(-20), "TR-9"),
                    Candidate(ApprovalReminderItemTypes.AssetRequest, 7, clock.AddDays(-5), "AR-7"),
                    Candidate(ApprovalReminderItemTypes.Requisition, 8, clock.AddDays(-5), "REQ-8", "user-no-mail", null)
                }
            };
            source.Pending[1].Recipients[0].Email = "approver@example.test";
            var email = new CapturingEmailService { FailNext = true };
            var service = new ApprovalReminderService(source, new MemorySentLog(), email, () => clock, null);

            var result = service.RunOnce(clock);
            Assert.AreEqual(0, result.Sent);
            Assert.AreEqual(1, result.Failed);
            StringAssert.Contains("asset request", email.LastAttemptSubject.ToLowerInvariant());
        }

        [Test]
        public void RunOnce_DoesNothingWhenSentLogIsUnavailable()
        {
            var source = new FakeSource
            {
                OrganizationIds = new List<int> { 13 },
                Pending = new List<ApprovalReminderCandidate>
                {
                    Candidate(ApprovalReminderItemTypes.Requisition, 1, DateTime.UtcNow.AddDays(-10), "REQ-1")
                }
            };
            var email = new CapturingEmailService();
            var service = new ApprovalReminderService(source, new MemorySentLog { Available = false }, email, null, null);
            var result = service.RunOnce(null);
            Assert.AreEqual(0, result.OrganizationsScanned);
            Assert.AreEqual(0, email.Sent.Count);
        }

        private static ApprovalReminderCandidate Candidate(string type, int id, DateTime clockStart, string title, string userId = "user-1", string email = "approver@example.test")
        {
            var candidate = new ApprovalReminderCandidate
            {
                OrganizationId = 13,
                OrganizationName = "Acme",
                OrganizationSlug = "acme",
                ItemType = type,
                ItemId = id,
                StageNumber = 1,
                ClockStartUtc = clockStart,
                Title = title
            };
            candidate.Recipients.Add(new ApprovalReminderRecipient
            {
                UserId = userId,
                Email = email,
                DisplayName = "Approver"
            });
            return candidate;
        }

        private sealed class FakeSource : IApprovalReminderSource
        {
            public IList<int> OrganizationIds = new List<int>();
            public int ReminderDays = 5;
            public IList<ApprovalReminderCandidate> Pending = new List<ApprovalReminderCandidate>();

            public IList<int> GetOrganizationIds()
            {
                return OrganizationIds;
            }

            public int GetReminderDays(int organizationId)
            {
                return ReminderDays;
            }

            public IList<ApprovalReminderCandidate> GetPending(int organizationId)
            {
                return Pending;
            }
        }

        private sealed class MemorySentLog : IApprovalReminderSentLogStore
        {
            public bool Available = true;
            public readonly List<string> Rows = new List<string>();

            public bool IsAvailable()
            {
                return Available;
            }

            public bool HasSent(int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex)
            {
                return Rows.Contains(Key(organizationId, itemType, itemId, stageNumber, recipientUserId, periodIndex));
            }

            public void Record(int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex, int reminderDays, DateTime sentAtUtc)
            {
                Rows.Add(Key(organizationId, itemType, itemId, stageNumber, recipientUserId, periodIndex));
            }

            private static string Key(int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex)
            {
                return organizationId + "|" + itemType + "|" + itemId + "|" + stageNumber + "|" + recipientUserId + "|" + periodIndex;
            }
        }

        private sealed class CapturingEmailService : IEmailService
        {
            public readonly List<Captured> Sent = new List<Captured>();
            public readonly List<int?> OrganizationIds = new List<int?>();
            public bool FailNext;
            public string LastAttemptSubject;
            private readonly int? _organizationId;

            public CapturingEmailService()
            {
            }

            private readonly CapturingEmailService _parent;

            private CapturingEmailService(int? organizationId, CapturingEmailService parent)
            {
                _organizationId = organizationId;
                _parent = parent;
                Sent = parent.Sent;
                OrganizationIds = parent.OrganizationIds;
                FailNext = parent.FailNext;
            }

            private void RememberSubject(string subject)
            {
                LastAttemptSubject = subject;
                if (_parent != null)
                {
                    _parent.LastAttemptSubject = subject;
                }
            }

            public bool IsConfigured { get { return true; } }
            public bool UsesOrganizationSmtp { get { return _organizationId.HasValue; } }
            public string RouteDescription { get { return "fake"; } }

            public EmailConfigurationStatus GetConfigurationStatus()
            {
                return new EmailConfigurationStatus();
            }

            public IEmailService ForOrganization(int? organizationId)
            {
                OrganizationIds.Add(organizationId);
                return new CapturingEmailService(organizationId, this);
            }

            public IEmailService ForSettings(SmtpSettings settings)
            {
                return this;
            }

            public void SendPasswordResetEmail(string to, string resetLink) { }
            public void SendUserInvitationEmail(string to, string inviteLink, string organizationName) { }
            public void SendMfaCodeEmail(string to, string code) { }

            public bool SendTestEmail(string to, out string errorMessage)
            {
                errorMessage = null;
                return true;
            }

            public bool TrySendSecurityAlert(string to, string subject, string body)
            {
                return false;
            }

            public bool TrySendMessage(string to, string subject, string htmlBody, out string errorMessage)
            {
                RememberSubject(subject);
                if (FailNext)
                {
                    errorMessage = "sink refused";
                    return false;
                }

                errorMessage = null;
                Sent.Add(new Captured { To = to, Subject = subject, Body = htmlBody });
                return true;
            }
        }

        private sealed class Captured
        {
            public string To;
            public string Subject;
            public string Body;
        }
    }
}