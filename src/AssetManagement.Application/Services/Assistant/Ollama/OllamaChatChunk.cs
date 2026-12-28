using System.Collections.Generic;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public sealed class OllamaChatChunk
    {
        public string ContentDelta { get; set; }

        public IReadOnlyList<OllamaToolCall> ToolCalls { get; set; }

        public bool Done { get; set; }
    }
}