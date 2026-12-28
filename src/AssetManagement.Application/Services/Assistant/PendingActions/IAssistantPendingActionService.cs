using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    public interface IAssistantPendingActionService
    {
        Task<AssistantPendingPreview> CreatePreviewAsync(
            AssistantExecutionContext context,
            string conversationId,
            AssistantToolCall call,
            AssistantToolPreview preview,
            CancellationToken cancellationToken);

        Task<AssistantConfirmResult> ConfirmAndExecuteAsync(
            AssistantExecutionContext context,
            AssistantConfirmRequest request,
            CancellationToken cancellationToken);
    }
}