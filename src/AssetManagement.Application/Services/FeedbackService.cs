using System;
using System.Collections.Generic;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;

namespace AssetManagement.Application.Services
{
    public class FeedbackService
    {
        private readonly IFeedbackStore _store;
        private readonly IEmailService _email;
        private readonly IPlatformSettingsService _settings;

        public FeedbackService(IFeedbackStore store, IEmailService email, IPlatformSettingsService settings)
        {
            _store = store;
            _email = email;
            _settings = settings;
        }

        public int Create(FeedbackCreateRequest request)
        {
            if (request == null)
            {
                throw new BusinessException("The feedback message is missing.");
            }

            var type = FeedbackRules.NormalizeType(request.FeedbackType);
            if (type == null)
            {
                throw new BusinessException("Choose Error or Change request.");
            }

            var bodyError = FeedbackRules.ValidateBody(request.Body);
            if (bodyError != null)
            {
                throw new BusinessException(bodyError);
            }

            request.FeedbackType = type;
            request.Body = request.Body.Trim();
            var feedbackId = _store.CreateThread(request);
            var messages = _store.GetMessages(feedbackId);
            if (messages.Count > 0)
            {
                TryAlert(messages[0], request.CreatedByName, request.CreatedByEmail, type);
            }

            return feedbackId;
        }

        public int ReplyAsUser(int organizationId, string userId, string userName, int feedbackId, string body, string pageUrl, string userAgent,
            string screenshotOriginalName, string screenshotStoredName, string screenshotContentType, int? screenshotSizeBytes)
        {
            var thread = RequireOwnThread(organizationId, userId, feedbackId);
            var bodyError = FeedbackRules.ValidateBody(body);
            if (bodyError != null)
            {
                throw new BusinessException(bodyError);
            }

            var messageId = _store.AddMessage(new FeedbackReplyRequest
            {
                FeedbackId = thread.Id,
                OrganizationId = organizationId,
                AuthorId = userId,
                AuthorName = userName,
                IsFromAdmin = false,
                Body = body.Trim(),
                PageUrl = pageUrl,
                UserAgent = userAgent,
                ScreenshotOriginalName = screenshotOriginalName,
                ScreenshotStoredName = screenshotStoredName,
                ScreenshotContentType = screenshotContentType,
                ScreenshotSizeBytes = screenshotSizeBytes
            });
            var message = _store.GetMessage(messageId);
            TryAlert(message, userName, thread.CreatedByEmail, thread.FeedbackType);
            return messageId;
        }

        public int ReplyAsAdmin(string adminId, string adminName, int feedbackId, string body)
        {
            var thread = _store.GetThread(feedbackId);
            if (thread == null)
            {
                throw new BusinessException("Feedback not found.");
            }

            var bodyError = FeedbackRules.ValidateBody(body);
            if (bodyError != null)
            {
                throw new BusinessException(bodyError);
            }

            return _store.AddMessage(new FeedbackReplyRequest
            {
                FeedbackId = thread.Id,
                OrganizationId = thread.OrganizationId,
                AuthorId = adminId,
                AuthorName = adminName,
                IsFromAdmin = true,
                Body = body.Trim()
            });
        }

        public FeedbackThreadInfo RequireOwnThread(int organizationId, string userId, int feedbackId)
        {
            var thread = _store.GetThread(feedbackId);
            if (thread == null
                || thread.OrganizationId != organizationId
                || !string.Equals(thread.CreatedById, userId, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return thread;
        }

        public IList<FeedbackThreadInfo> ListForUser(int organizationId, string userId)
        {
            return _store.ListForUser(organizationId, userId);
        }

        public IList<FeedbackMessageInfo> GetMessages(int feedbackId)
        {
            return _store.GetMessages(feedbackId);
        }

        public int CountUnread(int organizationId, string userId)
        {
            return _store.CountUnreadForUser(organizationId, userId);
        }

        public void MarkUserRead(int feedbackId, int organizationId, string userId)
        {
            _store.MarkUserRead(feedbackId, organizationId, userId);
        }

        public IList<FeedbackThreadInfo> ListForAdmin(string status, string feedbackType, int? organizationId)
        {
            return _store.ListForAdmin(FeedbackRules.NormalizeStatus(status), FeedbackRules.NormalizeType(feedbackType), organizationId);
        }

        public FeedbackThreadInfo OpenForAdmin(int feedbackId, string adminUserId)
        {
            var thread = _store.GetThread(feedbackId);
            if (thread == null)
            {
                return null;
            }

            _store.MarkAdminSeen(feedbackId, adminUserId);
            return _store.GetThread(feedbackId);
        }

        public void SetStatus(int feedbackId, string status, string adminUserId)
        {
            var normalized = FeedbackRules.NormalizeStatus(status);
            if (normalized == null)
            {
                throw new BusinessException("Choose New, Seen or Fixed.");
            }

            if (_store.GetThread(feedbackId) == null)
            {
                throw new BusinessException("Feedback not found.");
            }

            _store.SetStatus(feedbackId, normalized, adminUserId);
        }

        public FeedbackMessageInfo GetMessage(int messageId)
        {
            return _store.GetMessage(messageId);
        }

        public FeedbackThreadInfo GetThread(int feedbackId)
        {
            return _store.GetThread(feedbackId);
        }

        private void TryAlert(FeedbackMessageInfo message, string authorName, string authorEmail, string feedbackType)
        {
            if (message == null)
            {
                return;
            }

            try
            {
                var address = _settings == null ? null : _settings.GetSetting(FeedbackRules.AlertEmailSettingKey, null);
                if (string.IsNullOrWhiteSpace(address))
                {
                    _store.SetMessageEmailAlert(message.Id, FeedbackRules.EmailSkipped, FeedbackRules.NoAlertAddressMessage);
                    return;
                }

                if (_email == null)
                {
                    _store.SetMessageEmailAlert(message.Id, FeedbackRules.EmailSkipped, "Email is not available.");
                    return;
                }

                var subject = "Feedback: " + (feedbackType ?? "message") + " from " + (authorName ?? "user");
                var body = "<p>" + System.Web.HttpUtility.HtmlEncode(message.Body ?? string.Empty) + "</p>"
                    + "<p>From: " + System.Web.HttpUtility.HtmlEncode(authorName ?? string.Empty)
                    + " (" + System.Web.HttpUtility.HtmlEncode(authorEmail ?? string.Empty) + ")</p>";
                string error;
                if (_email.TrySendMessage(address.Trim(), subject, body, out error))
                {
                    _store.SetMessageEmailAlert(message.Id, FeedbackRules.EmailSent, null);
                }
                else
                {
                    _store.SetMessageEmailAlert(message.Id, FeedbackRules.EmailFailed, error ?? "Email send failed.");
                }
            }
            catch (Exception ex)
            {
                _store.SetMessageEmailAlert(message.Id, FeedbackRules.EmailFailed, ex.Message);
            }
        }
    }
}
