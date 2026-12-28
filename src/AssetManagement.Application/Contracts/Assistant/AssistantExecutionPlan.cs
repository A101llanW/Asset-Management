using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantExecutionPlan
    {
        public Guid PlanId { get; set; }

        public string Title { get; set; }

        public string ToolName { get; set; }

        public IList<AssistantExecutionPlanItem> Items { get; set; } = new List<AssistantExecutionPlanItem>();

        public IList<string> PreviewLines { get; set; } = new List<string>();

        public string FailurePolicy { get; set; }
    }

    public sealed class AssistantExecutionPlanItem
    {
        public int Index { get; set; }

        public string ToolName { get; set; }

        public string IdempotencyKey { get; set; }

        public IDictionary<string, string> ResolvedPayload { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string PreviewLine { get; set; }
    }
}