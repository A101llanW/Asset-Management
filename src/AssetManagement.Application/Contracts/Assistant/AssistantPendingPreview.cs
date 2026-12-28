using System;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantPendingPreview
    {
        public string Token { get; set; }

        public string ToolName { get; set; }

        public string PreviewJson { get; set; }

        public DateTime ExpiresAtUtc { get; set; }
    }
}