using System;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantSlotStateStore
    {
        AssistantSlotState Get(int organizationId, string userId, Guid conversationId);

        void Save(AssistantSlotState state);

        void Delete(int organizationId, string userId, Guid conversationId);
    }
}