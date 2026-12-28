using System;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public sealed class ModelRouter : IModelRouter
    {
        private readonly OllamaOptions _options;

        public ModelRouter(OllamaOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public ModelRoute Resolve(ModelTier tier)
        {
            if (tier == ModelTier.FastAndAgent)
            {
                return BuildRoute(_options.AgentTag, toolsEnabled: true);
            }

            return BuildRoute(_options.FastTag, toolsEnabled: false);
        }

        private ModelRoute BuildRoute(string configuredTag, bool toolsEnabled)
        {
            if (string.IsNullOrWhiteSpace(configuredTag))
            {
                throw new InvalidOperationException("Ollama model tag is not configured on the server.");
            }

            return new ModelRoute
            {
                OllamaTag = configuredTag.Trim(),
                ToolsEnabled = toolsEnabled
            };
        }
    }
}