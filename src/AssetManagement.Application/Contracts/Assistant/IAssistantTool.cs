namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantTool
    {
        string Name { get; }

        string Description { get; }

        AssistantToolKind Kind { get; }

        string ParametersJsonSchema { get; }

        AssistantToolResult Execute(AssistantExecutionContext context, string argumentsJson);
    }
}