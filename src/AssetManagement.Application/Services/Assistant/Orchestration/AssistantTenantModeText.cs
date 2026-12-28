using System;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Security;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public static class AssistantTenantModeText
    {
        public static string FromAssistantMode(AssistantMode mode)
        {
            switch (mode)
            {
                case AssistantMode.ReadOnly:
                    return AssistantTenantModes.ReadOnly;
                case AssistantMode.Write:
                    return AssistantTenantModes.Write;
                default:
                    return AssistantTenantModes.Off;
            }
        }

        public static AssistantMode ToAssistantMode(string tenantMode)
        {
            if (string.Equals(tenantMode, AssistantTenantModes.Write, StringComparison.OrdinalIgnoreCase))
            {
                return AssistantMode.Write;
            }

            if (string.Equals(tenantMode, AssistantTenantModes.ReadOnly, StringComparison.OrdinalIgnoreCase))
            {
                return AssistantMode.ReadOnly;
            }

            return AssistantMode.Off;
        }
    }
}