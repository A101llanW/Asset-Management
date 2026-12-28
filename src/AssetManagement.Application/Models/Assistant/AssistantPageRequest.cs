namespace AssetManagement.Application.Models.Assistant
{
    public class AssistantPageRequest
    {
        public int Page { get; set; } = AssistantToolLimits.DefaultPage;

        public int PageSize { get; set; } = AssistantToolLimits.DefaultPageSize;
    }
}