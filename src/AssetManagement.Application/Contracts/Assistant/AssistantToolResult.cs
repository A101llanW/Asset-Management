namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantToolResult
    {
        public AssistantToolResultCode Code { get; init; }

        public string Message { get; init; }

        public object Data { get; init; }

        public AssistantWritePreview Preview { get; init; }

        public AssistantClarification Clarification { get; init; }

        public bool Truncated { get; init; }

        public bool IsSuccess
        {
            get { return Code == AssistantToolResultCode.Ok; }
        }

        public string Summary
        {
            get { return Message; }
        }

        public static AssistantToolResult Ok(object data, string message = null)
        {
            return new AssistantToolResult
            {
                Code = AssistantToolResultCode.Ok,
                Message = message,
                Data = data
            };
        }

        public static AssistantToolResult Fail(AssistantToolResultCode code, string message)
        {
            return new AssistantToolResult
            {
                Code = code,
                Message = message
            };
        }

        public static AssistantToolResult Fail(string code, string summary)
        {
            return Fail(AssistantToolResultCode.Invalid, summary);
        }

        public static AssistantToolResult Success(string summary, object data = null)
        {
            return Ok(data, summary);
        }

        public static AssistantToolResult Confirm(AssistantWritePreview preview)
        {
            return new AssistantToolResult
            {
                Code = AssistantToolResultCode.ConfirmRequired,
                Preview = preview,
                Message = preview != null && preview.SummaryLines != null && preview.SummaryLines.Count > 0
                    ? preview.SummaryLines[0]
                    : "Confirmation required."
            };
        }

        public static AssistantToolResult Clarify(AssistantClarification clarification, string message)
        {
            return new AssistantToolResult
            {
                Code = AssistantToolResultCode.NeedsClarification,
                Clarification = clarification,
                Message = message
            };
        }
    }
}