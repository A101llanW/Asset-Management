namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantSlotTurnResult
    {
        public bool Ok { get; set; }

        public string Code { get; set; }

        public string Summary { get; set; }

        public string Question { get; set; }

        public AssistantExecutionPlan Plan { get; set; }

        public static AssistantSlotTurnResult Ask(string question)
        {
            return new AssistantSlotTurnResult
            {
                Ok = true,
                Code = "slots_required",
                Question = question
            };
        }

        public static AssistantSlotTurnResult Invalid(string summary)
        {
            return new AssistantSlotTurnResult { Ok = false, Code = "invalid", Summary = summary };
        }

        public static AssistantSlotTurnResult Cancelled()
        {
            return new AssistantSlotTurnResult { Ok = true, Code = "cancelled", Summary = "Cancelled." };
        }

        public static AssistantSlotTurnResult Preview(AssistantExecutionPlan plan, string summary)
        {
            return new AssistantSlotTurnResult
            {
                Ok = true,
                Code = "confirm_required",
                Plan = plan,
                Summary = summary
            };
        }
    }
}