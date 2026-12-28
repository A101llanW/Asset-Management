namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantConfirmRequest
    {
        public string ConversationId { get; set; }

        public string Token { get; set; }
    }
}