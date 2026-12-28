using System;
using System.Text.RegularExpressions;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantRedactor
    {
        private static readonly Regex ConnectionStringPattern = new Regex(
            @"(Password|Pwd|User ID|Uid)\s*=\s*[^;""']+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex BearerPattern = new Regex(
            @"Authorization\s*:\s*Bearer\s+\S+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        public string Redact(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            try
            {
                var value = input;
                value = RedactKnownTokens(value, "__RequestVerificationToken");
                value = RedactKnownTokens(value, "RequestVerificationToken");
                value = BearerPattern.Replace(value, "Authorization: [redacted]");
                value = ConnectionStringPattern.Replace(value, "$1=[redacted]");
                value = RedactKnownTokens(value, "Set-Cookie:");
                value = RedactKnownTokens(value, "confirmationToken");
                value = RedactKnownTokens(value, "NANOASSET_OLLAMA");
                value = RedactKnownTokens(value, "SystemEncryptionKey");
                return value;
            }
            catch
            {
                return "[redacted]";
            }
        }

        private static string RedactKnownTokens(string value, string token)
        {
            var index = 0;
            while (true)
            {
                var found = value.IndexOf(token, index, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                {
                    return value;
                }

                var lineEnd = value.IndexOf('\n', found);
                if (lineEnd < 0)
                {
                    lineEnd = value.Length;
                }

                value = value.Substring(0, found) + token + " [redacted]" + value.Substring(lineEnd);
                index = found + token.Length + 12;
            }
        }
    }
}