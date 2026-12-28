using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantAuditLogWriter : IAssistantAuditLogWriter
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly AssistantRedactor _redactor;

        public AssistantAuditLogWriter(IUnitOfWork unitOfWork, AssistantRedactor redactor = null)
        {
            _unitOfWork = unitOfWork;
            _redactor = redactor ?? new AssistantRedactor();
        }

        public void Append(AssistantAuditLogEntry entry)
        {
            if (entry == null || entry.OrganizationId <= 0 || string.IsNullOrWhiteSpace(entry.ActorUserId))
            {
                return;
            }

            var row = new AssistantAuditLog
            {
                OrganizationId = entry.OrganizationId,
                ActorUserId = entry.ActorUserId,
                ImpersonatedByUserId = entry.ImpersonatedByUserId,
                ImpersonationRequestId = entry.ImpersonationRequestId,
                ConversationId = entry.ConversationId,
                PendingActionId = entry.PendingActionId,
                CorrelationId = string.IsNullOrWhiteSpace(entry.CorrelationId) ? Guid.NewGuid().ToString("N") : entry.CorrelationId,
                ToolName = entry.ToolName,
                Decision = entry.Decision,
                LatencyMs = entry.LatencyMs,
                ModelName = entry.ModelName,
                ArgumentSummary = TruncateSummary(_redactor.Redact(entry.ArgumentSummary)),
                CreatedAtUtc = DateTime.UtcNow
            };

            _unitOfWork.Repository<AssistantAuditLog>().Add(row);
            _unitOfWork.SaveChanges();
        }

        private static string TruncateSummary(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            return value.Length <= 500 ? value : value.Substring(0, 500);
        }
    }
}