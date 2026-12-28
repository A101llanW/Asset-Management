using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public interface IModelRouter
    {
        ModelRoute Resolve(ModelTier tier);
    }

    public sealed class ModelRoute
    {
        public string OllamaTag { get; set; }

        public bool ToolsEnabled { get; set; }
    }
}