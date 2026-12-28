using System.Threading;
using System.Threading.Tasks;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantTool
    {
        string Name { get; }

        bool IsWrite { get; }

        string PermissionCode { get; }

        string JsonSchema { get; }

        Task<AssistantToolPreview> PreviewAsync(
            AssistantExecutionContext context,
            string argumentsJson,
            CancellationToken cancellationToken);

        Task<AssistantToolResult> ExecuteAsync(
            AssistantExecutionContext context,
            string argumentsJson,
            CancellationToken cancellationToken);
    }
}