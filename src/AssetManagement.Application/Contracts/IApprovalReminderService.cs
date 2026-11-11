using System;

namespace AssetManagement.Application.Contracts
{
    public interface IApprovalReminderService
    {
        /// <summary>Process every company once and return how many reminders were sent.</summary>
        ApprovalReminderRunResult RunOnce(DateTime? utcNow);
    }

    public sealed class ApprovalReminderRunResult
    {
        public int OrganizationsScanned { get; set; }

        public int CandidatesDue { get; set; }

        public int Sent { get; set; }

        public int SkippedDuplicate { get; set; }

        public int Failed { get; set; }
    }
}