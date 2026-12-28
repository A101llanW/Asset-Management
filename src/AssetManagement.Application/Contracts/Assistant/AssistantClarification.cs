using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed record AssistantClarification(
        IReadOnlyList<string> MissingSlots,
        IReadOnlyList<string> Questions);
}