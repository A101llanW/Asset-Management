using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using Newtonsoft.Json;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public static class AssistantToolInvoker
    {
        public static bool IsWriteKind(AssistantToolKind kind)
        {
            return kind == AssistantToolKind.Write || kind == AssistantToolKind.MultiStep;
        }

        public static AssistantToolPreview ToToolPreview(AssistantToolResult result)
        {
            if (result?.Preview == null)
            {
                return new AssistantToolPreview
                {
                    Summary = result?.Message,
                    DetailsJson = "{}"
                };
            }

            return new AssistantToolPreview
            {
                Summary = result.Message,
                DetailsJson = JsonConvert.SerializeObject(result.Preview)
            };
        }

        public static string ToResultPayload(AssistantToolResult result)
        {
            if (result == null)
            {
                return null;
            }

            if (result.Data != null)
            {
                return result.Data is string text ? text : JsonConvert.SerializeObject(result.Data);
            }

            return result.Message;
        }

        public static Task<AssistantToolResult> ExecuteAsync(
            IAssistantTool tool,
            AssistantExecutionContext context,
            string argumentsJson,
            bool confirmed,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var writeTool = tool as IAssistantWriteTool;
            if (writeTool != null && !confirmed)
            {
                return Task.FromResult(writeTool.Preview(context, argumentsJson));
            }

            if (writeTool != null && confirmed)
            {
                return Task.FromResult(writeTool.ExecuteConfirmed(context, argumentsJson));
            }

            return Task.FromResult(tool.Execute(context, argumentsJson));
        }

        public static Task<AssistantToolPreview> PreviewAsync(
            IAssistantTool tool,
            AssistantExecutionContext context,
            string argumentsJson,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var writeTool = tool as IAssistantWriteTool;
            if (writeTool == null)
            {
                return Task.FromResult(new AssistantToolPreview { Summary = "No preview.", DetailsJson = argumentsJson });
            }

            var previewResult = writeTool.Preview(context, argumentsJson);
            return Task.FromResult(ToToolPreview(previewResult));
        }
    }
}