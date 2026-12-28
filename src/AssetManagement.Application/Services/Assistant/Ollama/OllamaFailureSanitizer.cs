using System;
using System.Text.RegularExpressions;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    internal static class OllamaFailureSanitizer
    {
        private static readonly Regex SecretPattern = new Regex(
            @"(api[_-]?key|password|token|authorization|bearer)\s*[:=]\s*\S+",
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

            return SecretPattern.Replace(text, "$1=[redacted]");
        }
    }
}