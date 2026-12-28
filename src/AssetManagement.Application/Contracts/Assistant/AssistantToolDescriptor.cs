using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed record AssistantToolDescriptor
    {
        public string Name { get; init; }

        public string Description { get; init; }

        public AssistantToolKind Kind { get; init; }

        public string RequiredPermission { get; init; }

        public string ParametersJsonSchema { get; init; }

        public IReadOnlyList<AssistantSlotDefinition> Slots { get; init; }

        public int? MaxItemsPerRequest { get; init; }
    }
}