using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Contracts
{
    public sealed class ApprovalReminderCandidate
    {
        public int OrganizationId { get; set; }

        public string OrganizationName { get; set; }

        public string OrganizationSlug { get; set; }

        public string ItemType { get; set; }

        public int ItemId { get; set; }

        public int StageNumber { get; set; }

        public DateTime ClockStartUtc { get; set; }

        public string Title { get; set; }

        public IList<ApprovalReminderRecipient> Recipients { get; set; }

        public ApprovalReminderCandidate()
        {
            Recipients = new List<ApprovalReminderRecipient>();
            StageNumber = 1;
        }
    }

    public sealed class ApprovalReminderRecipient
    {
        public string UserId { get; set; }

        public string Email { get; set; }

        public string DisplayName { get; set; }
    }

    public interface IApprovalReminderSource
    {
        IList<int> GetOrganizationIds();

        int GetReminderDays(int organizationId);

        IList<ApprovalReminderCandidate> GetPending(int organizationId);
    }
}