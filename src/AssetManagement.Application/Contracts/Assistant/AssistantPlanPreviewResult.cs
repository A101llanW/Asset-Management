namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantPlanPreviewResult
    {
        public bool Ok { get; set; }

        public string Code { get; set; }

        public string Error { get; set; }

        public AssistantExecutionPlan Plan { get; set; }

        public static AssistantPlanPreviewResult Fail(string code, string error)
        {
            return new AssistantPlanPreviewResult { Ok = false, Code = code, Error = error };
        }

        public static AssistantPlanPreviewResult Success(AssistantExecutionPlan plan)
        {
            return new AssistantPlanPreviewResult { Ok = true, Code = "ok", Plan = plan };
        }
    }
}