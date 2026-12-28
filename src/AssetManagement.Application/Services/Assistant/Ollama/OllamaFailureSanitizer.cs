using System;
using System.Text.RegularExpressions;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public static class OllamaFailureSanitizer
    {
        private static readonly Regex SecretPattern = new Regex(
            @"(api[_-]?key|password|token|authorization|bearer)\s*[:=]\s*\S+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ConnectionStringPattern = new Regex(
            @"(Server|Data Source|Password|Pwd|User ID)\s*=\s*[^;]+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static OllamaUnreachableException Unreachable(string publicMessage)
        {
            return new OllamaUnreachableException(Redact(publicMessage));
        }

        public static OllamaUnreachableException Unreachable(string publicMessage, Exception inner)
        {
            _ = inner;
            return new OllamaUnreachableException(Redact(publicMessage));
        }

        public static string Redact(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            var redacted = SecretPattern.Replace(text, "$1=[redacted]");
            return ConnectionStringPattern.Replace(redacted, "$1=[redacted]");
        }
    }
}