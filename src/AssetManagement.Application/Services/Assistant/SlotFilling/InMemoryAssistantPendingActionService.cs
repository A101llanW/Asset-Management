using System;
using System.Collections.Generic;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class InMemoryAssistantPendingActionService : IAssistantPendingActionService
    {
        private readonly HashSet<string> _consumedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AssistantExecutionPlan> _registeredPlans = new Dictionary<string, AssistantExecutionPlan>(StringComparer.OrdinalIgnoreCase);

        public AssistantPendingActionPreview CreatePreview(
            AssistantExecutionContext context,
            Guid conversationId,
            AssistantExecutionPlan plan)
        {
            string[] previewLines = null;
            if (plan != null && plan.PreviewLines != null && plan.PreviewLines.Count > 0)
            {
                previewLines = new string[plan.PreviewLines.Count];
                for (var i = 0; i < plan.PreviewLines.Count; i++)
                {
                    previewLines[i] = plan.PreviewLines[i];
                }
            }

            return new AssistantPendingActionPreview
            {
                PendingActionId = plan == null ? Guid.Empty : plan.PlanId,
                Title = plan == null ? null : plan.Title,
                PreviewLines = previewLines,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15)
            };
        }

        public void RegisterExecutionPlan(AssistantExecutionContext context, AssistantExecutionPlan plan)
        {
            if (context == null || plan == null || plan.PlanId == Guid.Empty)
            {
                return;
            }

            _registeredPlans[BuildKey(context, plan)] = ClonePlan(plan);
        }

        public AssistantExecutionPlan GetRegisteredExecutionPlan(AssistantExecutionContext context, Guid planId)
        {
            if (context == null || planId == Guid.Empty)
            {
                return null;
            }

            AssistantExecutionPlan plan;
            var key = context.OrganizationId + ":" + context.UserId + ":" + planId.ToString("D");
            return _registeredPlans.TryGetValue(key, out plan) ? ClonePlan(plan) : null;
        }

        public bool IsExecutionConsumed(AssistantExecutionContext context, AssistantExecutionPlan plan)
        {
            if (context == null || plan == null || plan.PlanId == Guid.Empty)
            {
                return false;
            }

            var key = BuildKey(context, plan);
            return _consumedKeys.Contains(key);
        }

        public bool TryConsumeExecution(AssistantExecutionContext context, AssistantExecutionPlan plan, out string error)
        {
            error = null;
            if (context == null || plan == null || plan.PlanId == Guid.Empty)
            {
                error = "Plan is required.";
                return false;
            }

            var key = BuildKey(context, plan);
            if (!_consumedKeys.Add(key))
            {
                error = "This confirmation was already applied.";
                return false;
            }

            return true;
        }

        private static string BuildKey(AssistantExecutionContext context, AssistantExecutionPlan plan)
        {
            return context.OrganizationId + ":" + context.UserId + ":" + plan.PlanId.ToString("D");
        }

        private static AssistantExecutionPlan ClonePlan(AssistantExecutionPlan source)
        {
            if (source == null)
            {
                return null;
            }

            var copy = new AssistantExecutionPlan
            {
                PlanId = source.PlanId,
                Title = source.Title,
                ToolName = source.ToolName,
                FailurePolicy = source.FailurePolicy
            };

            foreach (var line in source.PreviewLines ?? new List<string>())
            {
                copy.PreviewLines.Add(line);
            }

            foreach (var item in source.Items ?? new List<AssistantExecutionPlanItem>())
            {
                var itemCopy = new AssistantExecutionPlanItem
                {
                    Index = item.Index,
                    ToolName = item.ToolName,
                    IdempotencyKey = item.IdempotencyKey,
                    PreviewLine = item.PreviewLine
                };
                foreach (var pair in item.ResolvedPayload ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
                {
                    itemCopy.ResolvedPayload[pair.Key] = pair.Value;
                }

                copy.Items.Add(itemCopy);
            }

            return copy;
        }
    }
}