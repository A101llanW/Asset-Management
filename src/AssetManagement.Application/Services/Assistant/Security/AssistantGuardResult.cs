using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantGuardResult
    {
        private AssistantGuardResult(bool allowed, int statusCode, string code, AssistantExecutionContext context)
        {
            Allowed = allowed;
            StatusCode = statusCode;
            Code = code;
            Context = context;
        }

        public bool Allowed { get; private set; }

        public int StatusCode { get; private set; }

        public string Code { get; private set; }

        public AssistantExecutionContext Context { get; private set; }

        public static AssistantGuardResult Blocked(int statusCode, string code)
        {
            return new AssistantGuardResult(false, statusCode, code, null);
        }

        public static AssistantGuardResult Success(AssistantExecutionContext context)
        {
            return new AssistantGuardResult(true, 200, null, context);
        }
    }
}