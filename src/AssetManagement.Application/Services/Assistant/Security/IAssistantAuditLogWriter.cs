namespace AssetManagement.Application.Services.Assistant.Security
{
    public interface IAssistantAuditLogWriter
    {
        void Append(AssistantAuditLogEntry entry);
    }
}