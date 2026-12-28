using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public static class AssistantForbiddenArgumentNames
    {
        private static readonly HashSet<string> Forbidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "organizationId",
            "organizationWide",
            "userId",
            "impersonatedByUserId",
            "impersonationStamp",
            "permissions",
            "roleId"
        };

        public static bool IsForbidden(string propertyName)
        {
            return !string.IsNullOrEmpty(propertyName) && Forbidden.Contains(propertyName);
        }

        public static IReadOnlyCollection<string> All => Forbidden;
    }
}