namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed record AssistantSlotDefinition(
        string Name,
        string JsonType,
        bool Required,
        string Description,
        int? MaxItems);
}