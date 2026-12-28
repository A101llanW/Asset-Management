namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantWriteTool : IAssistantTool
    {
        AssistantToolResult Preview(AssistantExecutionContext context, string argumentsJson);

        AssistantToolResult ExecuteConfirmed(AssistantExecutionContext context, string argumentsJson);
    }
}