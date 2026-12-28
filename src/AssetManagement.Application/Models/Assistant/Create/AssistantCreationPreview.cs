using System.Collections.Generic;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Models.Assistant.Create
{
    public sealed record AssistantCreationPreview : AssistantWritePreview
    {
        public IReadOnlyList<string> SlotWarnings { get; init; }

        public int ItemCount { get; init; }
    }
}