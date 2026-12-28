namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public sealed class OllamaTimeouts
    {
        public OllamaTimeouts(int connectTimeoutMs, int idleTimeoutMs, int turnTimeoutMs)
        {
            ConnectTimeoutMs = connectTimeoutMs;
            IdleTimeoutMs = idleTimeoutMs;
            TurnTimeoutMs = turnTimeoutMs;
        }

        public int ConnectTimeoutMs { get; }

        public int IdleTimeoutMs { get; }

        public int TurnTimeoutMs { get; }
    }
}