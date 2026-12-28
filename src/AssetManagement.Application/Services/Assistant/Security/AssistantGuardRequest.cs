namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantGuardRequest
    {
        public string UserId { get; set; }

        public string RouteTenantSlug { get; set; }

        public int? RouteOrganizationId { get; set; }

        public bool RouteOrganizationIsActive { get; set; }

        public int? SessionImpersonationRequestId { get; set; }

        public int? SessionImpersonatedOrganizationId { get; set; }
    }
}