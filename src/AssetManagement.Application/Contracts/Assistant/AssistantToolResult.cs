namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantToolResult
    {
        public bool Ok { get; set; }

        public string Code { get; set; }

        public string Summary { get; set; }

        public object Data { get; set; }

        public bool Truncated { get; set; }

        public static AssistantToolResult Fail(string code, string summary)
        {
            return new AssistantToolResult { Ok = false, Code = code, Summary = summary };
        }

        public static AssistantToolResult Success(string summary, object data = null)
        {
            return new AssistantToolResult { Ok = true, Code = "ok", Summary = summary, Data = data };
        }
    }
}