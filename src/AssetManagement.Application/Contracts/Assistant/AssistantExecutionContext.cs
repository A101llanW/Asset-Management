using System;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed record AssistantExecutionContext
    {
        public string UserId { get; init; }

        public int OrganizationId { get; init; }

        public int? ScopedDepartmentId { get; init; }

        public bool BypassDepartmentScope { get; init; }

        public bool DenyDepartmentScope { get; init; }

        public bool IncludesClassDepartmentAssets { get; init; }

        public string CorrelationId { get; init; }

        public bool IsConfirmed { get; init; }

        public string IdempotencyKey { get; init; }

        public DateTime UtcNow { get; init; }

        public static AssistantExecutionContext FromServer(
            string userId,
            int organizationId,
            int? scopedDepartmentId,
            bool bypassDepartmentScope,
            bool denyDepartmentScope,
            bool includesClassDepartmentAssets,
            string correlationId,
            bool isConfirmed,
            string idempotencyKey,
            DateTime utcNow)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("UserId is required.", nameof(userId));
            }

            if (organizationId <= 0)
            {
                throw new ArgumentException("OrganizationId must be positive.", nameof(organizationId));
            }

            return new AssistantExecutionContext
            {
                UserId = userId.Trim(),
                OrganizationId = organizationId,
                ScopedDepartmentId = scopedDepartmentId,
                BypassDepartmentScope = bypassDepartmentScope,
                DenyDepartmentScope = denyDepartmentScope,
                IncludesClassDepartmentAssets = includesClassDepartmentAssets,
                CorrelationId = correlationId,
                IsConfirmed = isConfirmed,
                IdempotencyKey = idempotencyKey,
                UtcNow = utcNow
            };
        }
    }
}