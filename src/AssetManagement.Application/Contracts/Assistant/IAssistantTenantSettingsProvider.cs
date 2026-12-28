using System.Threading;
using System.Threading.Tasks;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantTenantSettingsProvider
    {
        Task<AssistantTenantSettings> GetAsync(int organizationId, CancellationToken cancellationToken);
    }
}