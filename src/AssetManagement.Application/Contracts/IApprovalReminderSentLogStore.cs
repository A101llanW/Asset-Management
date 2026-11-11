using System;

namespace AssetManagement.Application.Contracts
{
    public interface IApprovalReminderSentLogStore
    {
        bool IsAvailable();

        bool HasSent(int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex);

        void Record(int organizationId, string itemType, int itemId, int stageNumber, string recipientUserId, int periodIndex, int reminderDays, DateTime sentAtUtc);
    }
}