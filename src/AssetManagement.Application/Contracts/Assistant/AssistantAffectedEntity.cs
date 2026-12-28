namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed record AssistantAffectedEntity(string EntityType, int? EntityId, string Label);
}