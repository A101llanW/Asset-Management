using System;
using AssetManagement.Application.DTOs;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    internal static class AssistantConversationIds
    {
        public static Guid ParseRequired(string conversationId)
        {
            Guid parsed;
            if (!TryParse(conversationId, out parsed))
            {
                throw new BusinessException("Conversation id must be a valid GUID.");
            }

            return parsed;
        }

        public static bool TryParse(string conversationId, out Guid conversationGuid)
        {
            conversationGuid = Guid.Empty;
            return !string.IsNullOrWhiteSpace(conversationId)
                && Guid.TryParse(conversationId, out conversationGuid)
                && conversationGuid != Guid.Empty;
        }
    }
}