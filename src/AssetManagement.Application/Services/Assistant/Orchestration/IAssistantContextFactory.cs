using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public interface IAssistantContextFactory
    {
        AssistantExecutionContext Create();
    }
}