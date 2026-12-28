using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public interface IOllamaChatClient
    {
        Task<bool> IsReachableAsync(CancellationToken cancellationToken);

        IAsyncEnumerable<OllamaChatChunk> ChatStreamAsync(
            OllamaChatRequest request,
            OllamaTimeouts timeouts,
            CancellationToken cancellationToken);
    }
}