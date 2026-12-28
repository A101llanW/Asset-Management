using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public record AssistantWritePreview
    {
        public string ToolName { get; init; }

        public IReadOnlyList<string> SummaryLines { get; init; }

        public IReadOnlyList<AssistantAffectedEntity> AffectedEntities { get; init; }

        public IReadOnlyList<string> Warnings { get; init; }

        public string IdempotencyKey { get; init; }
    }
}