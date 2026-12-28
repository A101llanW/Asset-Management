namespace AssetManagement.Application.Contracts.Assistant.Security
{
    public sealed class AssistantAuditEntry
    {
        public int OrganizationId { get; set; }

        public string UserId { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public string ConversationId { get; set; }

        public string Action { get; set; }

        public string ToolName { get; set; }

        public string PayloadSha256 { get; set; }

        public string Outcome { get; set; }
    }
}