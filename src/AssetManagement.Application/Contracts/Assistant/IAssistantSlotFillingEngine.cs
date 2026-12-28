using System;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantSlotFillingEngine
    {
        AssistantSlotTurnResult Advance(
            AssistantExecutionContext context,
            Guid conversationId,
            string userText,
            AssistantSlotProposal modelProposal);

        void Cancel(AssistantExecutionContext context, Guid conversationId);

        AssistantSlotState GetState(AssistantExecutionContext context, Guid conversationId);
    }
}