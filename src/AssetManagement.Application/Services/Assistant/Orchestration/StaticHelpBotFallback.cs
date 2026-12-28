namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class StaticHelpBotFallback : IHelpBotFallback
    {
        public string Answer(string userMessage)
        {
            return "Process Assistant is in guided mode. Open Assets, Purchases, Assignments, or Reports from the menu for step-by-step workflows, or ask your administrator to enable the full assistant.";
        }
    }
}