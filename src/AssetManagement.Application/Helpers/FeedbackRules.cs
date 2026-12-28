using System;
using System.IO;

namespace AssetManagement.Application.Helpers
{
    /// <summary>Help and Feedback chat: types, statuses, screenshot checks, and the alert-email setting key.</summary>
    public static class FeedbackRules
    {
        public const string TypeError = "Error";
        public const string TypeChangeRequest = "ChangeRequest";
        public const string StatusNew = "New";
        public const string StatusSeen = "Seen";
        public const string StatusFixed = "Fixed";
        public const string AlertEmailSettingKey = "FeedbackAlertEmail";
        public const string EmailSkipped = "Skipped";
        public const string EmailSent = "Sent";
        public const string EmailFailed = "Failed";
        public const string NoAlertAddressMessage = "No alert address set (FeedbackAlertEmail).";
        public const int MaxScreenshotBytes = 5 * 1024 * 1024;
        public const int MaxBodyLength = 4000;
        public const int MaxSubjectLength = 200;
        public const int MaxPageUrlLength = 500;
        public const int MaxUserAgentLength = 400;

        public static string NormalizeType(string feedbackType)
        {
            if (string.Equals((feedbackType ?? string.Empty).Trim(), TypeChangeRequest, StringComparison.OrdinalIgnoreCase)
                || string.Equals((feedbackType ?? string.Empty).Trim(), "Change request", StringComparison.OrdinalIgnoreCase))
            {
                return TypeChangeRequest;
            }

            if (string.Equals((feedbackType ?? string.Empty).Trim(), TypeError, StringComparison.OrdinalIgnoreCase))
            {
                return TypeError;
            }

            return null;
        }

        public static string NormalizeStatus(string status)
        {
            if (string.Equals((status ?? string.Empty).Trim(), StatusNew, StringComparison.OrdinalIgnoreCase))
            {
                return StatusNew;
            }

            if (string.Equals((status ?? string.Empty).Trim(), StatusSeen, StringComparison.OrdinalIgnoreCase))
            {
                return StatusSeen;
            }

            if (string.Equals((status ?? string.Empty).Trim(), StatusFixed, StringComparison.OrdinalIgnoreCase))
            {
                return StatusFixed;
            }

            return null;
        }

        public static string ValidateBody(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return "Type a message.";
            }

            if (body.Trim().Length > MaxBodyLength)
            {
                return "The message can be at most " + MaxBodyLength + " characters.";
            }

            return null;
        }

        public static string ContentTypeForFileName(string fileName)
        {
            var extension = SafeExtension(fileName);
            if (extension == ".png")
            {
                return "image/png";
            }

            if (extension == ".jpg" || extension == ".jpeg")
            {
                return "image/jpeg";
            }

            if (extension == ".gif")
            {
                return "image/gif";
            }

            return null;
        }

        public static string ValidateScreenshot(string fileName, string contentType, long lengthBytes, byte[] header)
        {
            if (lengthBytes <= 0)
            {
                return "The screenshot file is empty.";
            }

            if (lengthBytes > MaxScreenshotBytes)
            {
                return "The screenshot is larger than 5 MB. Use a smaller image.";
            }

            var expected = ContentTypeForFileName(fileName);
            if (expected == null)
            {
                return "The screenshot must be a PNG, JPG or GIF image.";
            }

            if (!string.IsNullOrWhiteSpace(contentType)
                && !contentType.Trim().StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return "The screenshot must be a PNG, JPG or GIF image.";
            }

            var detected = DetectImageContentType(header);
            if (detected == null || !string.Equals(detected, expected, StringComparison.OrdinalIgnoreCase))
            {
                return "The screenshot file content is not a PNG, JPG or GIF image.";
            }

            return null;
        }

        public static string DetectImageContentType(byte[] header)
        {
            if (header == null || header.Length < 3)
            {
                return null;
            }

            if (header.Length >= 8
                && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            {
                return "image/png";
            }

            if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            {
                return "image/jpeg";
            }

            if (header.Length >= 6
                && header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38
                && (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61)
            {
                return "image/gif";
            }

            return null;
        }

        public static string StoredFileName(string contentType)
        {
            var extension = ".bin";
            if (string.Equals(contentType, "image/png", StringComparison.OrdinalIgnoreCase))
            {
                extension = ".png";
            }
            else if (string.Equals(contentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
            {
                extension = ".jpg";
            }
            else if (string.Equals(contentType, "image/gif", StringComparison.OrdinalIgnoreCase))
            {
                extension = ".gif";
            }

            return Guid.NewGuid().ToString("N") + extension;
        }

        public static string Truncate(string value, int max)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= max)
            {
                return value;
            }

            return value.Substring(0, max);
        }

        public static string SubjectFromBody(string body)
        {
            var text = (body ?? string.Empty).Trim().Replace("\r", " ").Replace("\n", " ");
            if (text.Length <= MaxSubjectLength)
            {
                return text;
            }

            return text.Substring(0, MaxSubjectLength);
        }

        private static string SafeExtension(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            try
            {
                return Path.GetExtension(fileName.Trim()).ToLowerInvariant();
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
