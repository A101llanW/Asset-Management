namespace AssetManagement.Application.Contracts.Assistant.Security
{
    public interface IAssistantServerIdentity
    {
        string UserId { get; }

        int? OrganizationId { get; }

        string TenantSlug { get; }

        string ImpersonatedByUserId { get; }

        int? ImpersonationRequestId { get; }

        string ImpersonationStamp { get; }

        bool RouteOrganizationIsActive { get; }

        int? SessionImpersonatedOrganizationId { get; }
    }
}