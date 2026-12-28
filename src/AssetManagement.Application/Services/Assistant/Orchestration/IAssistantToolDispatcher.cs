using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public interface IAssistantToolDispatcher
    {
        Task<AssistantDispatchResult> DispatchAsync(
            AssistantExecutionContext context,
            string conversationId,
            AssistantToolCall call,
            CancellationToken cancellationToken);
    }
}