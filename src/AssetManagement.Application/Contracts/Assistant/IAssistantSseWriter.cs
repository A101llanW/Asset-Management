using System.Threading;
using System.Threading.Tasks;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantSseWriter
    {
        Task WriteAsync(AssistantSseEvent evt, CancellationToken cancellationToken);
    }
}