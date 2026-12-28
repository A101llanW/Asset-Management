using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public interface IAssistantOrchestrator
    {
        Task RunTurnAsync(
            AssistantTurnRequest request,
            IAssistantSseWriter sse,
            CancellationToken cancellationToken);

        Task ConfirmAsync(
            AssistantConfirmRequest request,
            IAssistantSseWriter sse,
            CancellationToken cancellationToken);
    }
}