using System;
using System.Threading;
using System.Threading.Tasks;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    public interface IAssistantPendingActionStore
    {
        Task InsertAsync(AssistantPendingAction action, CancellationToken cancellationToken);

        Task<AssistantPendingAction> FindByTokenHashAsync(string tokenHash, int organizationId, CancellationToken cancellationToken);

        Task<int> TryClaimAsync(AssistantPendingClaim claim, CancellationToken cancellationToken);

        Task MarkExecutedAsync(Guid id, int organizationId, CancellationToken cancellationToken);

        Task MarkFailedAsync(Guid id, int organizationId, string reason, CancellationToken cancellationToken);

        Task MarkRejectedAsync(Guid id, int organizationId, string reason, CancellationToken cancellationToken);
    }
}