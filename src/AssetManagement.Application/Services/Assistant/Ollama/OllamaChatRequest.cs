using System.Collections.Generic;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public sealed class OllamaChatRequest
    {
        public string UserId { get; set; }

        public string Model { get; set; }

        public bool Stream { get; set; }

        public IReadOnlyList<OllamaChatMessage> Messages { get; set; }

        public IReadOnlyList<object> Tools { get; set; }
    }

    public sealed class OllamaChatMessage
    {
        public string Role { get; set; }

        public string Content { get; set; }

        public IReadOnlyList<OllamaToolCall> ToolCalls { get; set; }
    }

    public sealed class OllamaToolCall
    {
        public OllamaFunction Function { get; set; }
    }

    public sealed class OllamaFunction
    {
        public string Name { get; set; }

        public string Arguments { get; set; }
    }
}