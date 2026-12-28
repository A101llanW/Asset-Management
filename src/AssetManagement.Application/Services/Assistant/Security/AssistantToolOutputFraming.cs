using System;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public static class AssistantToolOutputFraming
    {
        public const string BeginPrefix = "BEGIN_TOOL_DATA tool=";

        public const string EndMarker = "END_TOOL_DATA";

        public static string Wrap(string toolName, string json)
        {
            var safeName = string.IsNullOrWhiteSpace(toolName) ? "unknown" : toolName.Trim();
            return BeginPrefix + safeName + "\n" + (json ?? string.Empty) + "\n" + EndMarker;
        }

        public static string TruncateField(string value, int maxChars = 300)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxChars)
            {
                return value;
            }

            return value.Substring(0, maxChars);
        }
    }
}