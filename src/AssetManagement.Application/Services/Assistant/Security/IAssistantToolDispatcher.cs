using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public interface IAssistantToolDispatcher
    {
        AssistantToolSecurityResult Execute(AssistantExecutionContext context, string toolName, string argumentsJson);
    }
}