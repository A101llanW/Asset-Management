using System.Threading;
using System.Threading.Tasks;

namespace AssetManagement.Application.Contracts.Assistant.Security
{
    public interface IAssistantAuditSink
    {
        Task WriteAsync(AssistantAuditEntry entry, CancellationToken cancellationToken);
    }
}