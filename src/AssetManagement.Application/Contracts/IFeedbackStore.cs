using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Contracts
{
    public class FeedbackThreadInfo
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public string CreatedById { get; set; }
        public string CreatedByName { get; set; }
        public string CreatedByEmail { get; set; }
        public string FeedbackType { get; set; }
        public string Status { get; set; }
        public string Subject { get; set; }
        public string PageUrl { get; set; }
        public string UserAgent { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastMessageAt { get; set; }
        public DateTime? UserLastReadAt { get; set; }
        public DateTime? AdminLastReadAt { get; set; }
        public DateTime? StatusChangedAt { get; set; }
        public string StatusChangedById { get; set; }
        public bool UnreadForUser { get; set; }
        public string OrganizationName { get; set; }
    }

    public class FeedbackMessageInfo
    {
        public int Id { get; set; }
        public int FeedbackId { get; set; }
        public int OrganizationId { get; set; }
        public string AuthorId { get; set; }
        public string AuthorName { get; set; }
        public bool IsFromAdmin { get; set; }
        public string Body { get; set; }
        public string PageUrl { get; set; }
        public string UserAgent { get; set; }
        public string ScreenshotOriginalName { get; set; }
        public string ScreenshotStoredName { get; set; }
        public string ScreenshotContentType { get; set; }
        public int? ScreenshotSizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
        public string EmailAlertStatus { get; set; }
        public string EmailAlertError { get; set; }
        public DateTime? EmailAlertAt { get; set; }
    }

    public class FeedbackCreateRequest
    {
        public int OrganizationId { get; set; }
        public string CreatedById { get; set; }
        public string CreatedByName { get; set; }
        public string CreatedByEmail { get; set; }
        public string FeedbackType { get; set; }
        public string Body { get; set; }
        public string PageUrl { get; set; }
        public string UserAgent { get; set; }
        public string ScreenshotOriginalName { get; set; }
        public string ScreenshotStoredName { get; set; }
        public string ScreenshotContentType { get; set; }
        public int? ScreenshotSizeBytes { get; set; }
    }

    public class FeedbackReplyRequest
    {
        public int FeedbackId { get; set; }
        public int OrganizationId { get; set; }
        public string AuthorId { get; set; }
        public string AuthorName { get; set; }
        public bool IsFromAdmin { get; set; }
        public string Body { get; set; }
        public string PageUrl { get; set; }
        public string UserAgent { get; set; }
        public string ScreenshotOriginalName { get; set; }
        public string ScreenshotStoredName { get; set; }
        public string ScreenshotContentType { get; set; }
        public int? ScreenshotSizeBytes { get; set; }
    }

    /// <summary>SQL side of Help and Feedback (migration 119).</summary>
    public interface IFeedbackStore
    {
        int CreateThread(FeedbackCreateRequest request);

        int AddMessage(FeedbackReplyRequest request);

        FeedbackThreadInfo GetThread(int feedbackId);

        IList<FeedbackMessageInfo> GetMessages(int feedbackId);

        IList<FeedbackThreadInfo> ListForUser(int organizationId, string userId);

        IList<FeedbackThreadInfo> ListForAdmin(string status, string feedbackType, int? organizationId);

        int CountUnreadForUser(int organizationId, string userId);

        void MarkUserRead(int feedbackId, int organizationId, string userId);

        void MarkAdminSeen(int feedbackId, string adminUserId);

        void SetStatus(int feedbackId, string status, string adminUserId);

        void SetMessageEmailAlert(int messageId, string status, string error);

        FeedbackMessageInfo GetMessage(int messageId);
    }
}
