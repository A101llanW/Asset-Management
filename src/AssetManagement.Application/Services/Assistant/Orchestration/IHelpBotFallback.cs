namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public interface IHelpBotFallback
    {
        string Answer(string userMessage);
    }
}