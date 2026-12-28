namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public sealed class OllamaOptions
    {
        public OllamaOptions()
        {
            BaseUrl = "http://127.0.0.1:11434";
            FastTag = "llama3.2";
            AgentTag = "llama3.2";
            ConnectTimeoutMs = 3000;
            IdleTimeoutMs = 15000;
            TurnTimeoutMs = 60000;
            MaxResponseBytes = 8 * 1024 * 1024;
        }

        public string BaseUrl { get; set; }

        public int MaxResponseBytes { get; set; }

        public string FastTag { get; set; }

        public string AgentTag { get; set; }

        public int ConnectTimeoutMs { get; set; }

        public int IdleTimeoutMs { get; set; }

        public int TurnTimeoutMs { get; set; }
    }
}