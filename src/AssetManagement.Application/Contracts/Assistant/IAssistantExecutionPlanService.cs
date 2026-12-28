namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantExecutionPlanService
    {
        AssistantPlanPreviewResult BuildPreview(AssistantExecutionContext context, AssistantSlotState state);

        AssistantPlanExecuteResult ExecuteConfirmed(AssistantExecutionContext context, AssistantExecutionPlan plan);
    }
}