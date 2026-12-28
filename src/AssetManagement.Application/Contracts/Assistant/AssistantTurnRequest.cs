using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantTurnRequest
    {
        public string ConversationId { get; set; }

        public string UserMessage { get; set; }

        public IReadOnlyList<AssistantChatMessage> History { get; set; }
    }
}