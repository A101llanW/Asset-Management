using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantMultiStepTool : IAssistantWriteTool
    {
        IReadOnlyList<AssistantSlotDefinition> Slots { get; }

        int MaxItemsPerRequest { get; }

        AssistantToolResult InspectSlots(AssistantExecutionContext context, string argumentsJson);
    }
}