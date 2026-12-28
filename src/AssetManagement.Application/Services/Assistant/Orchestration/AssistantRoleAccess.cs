using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public static class AssistantRoleAccess
    {
        /// <summary>Empty or null allow-list is fail-closed: nobody may use the assistant.</summary>
        public static bool IsRoleAllowed(AssistantExecutionContext context, IReadOnlyList<int> allowedRoleIds)
        {
            if (allowedRoleIds == null || allowedRoleIds.Count == 0)
            {
                return false;
            }

            return context.RoleId.HasValue && allowedRoleIds.Contains(context.RoleId.Value);
        }
    }
}