namespace AssetManagement.Application.Contracts.Assistant.Security
{
    public interface IAssistantServerIdentity
    {
        string UserId { get; }

        int? OrganizationId { get; }

        string ImpersonatedByUserId { get; }

        string ImpersonationStamp { get; }
    }
}