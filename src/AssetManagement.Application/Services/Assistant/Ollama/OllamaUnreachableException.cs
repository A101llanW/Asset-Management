using System;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public sealed class OllamaUnreachableException : Exception
    {
        public OllamaUnreachableException(string message) : base(message)
        {
        }

        public OllamaUnreachableException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}