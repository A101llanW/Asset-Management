using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public interface ITenantAssistantSettingsReader
    {
        TenantAssistantSettings GetOrOff(int organizationId);
    }
}