using System;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantExecutionContext
    {
        public string UserId { get; set; }

        public int OrganizationId { get; set; }

        public int? RoleId { get; set; }

        public string ImpersonatedByUserId { get; set; }

        public string ImpersonationStamp { get; set; }

        public Func<string, bool> HasPermission { get; set; }
    }
}