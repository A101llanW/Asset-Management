namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public static class AssistantImpersonationStamp
    {
        public const string None = "none";

        public static string Normalize(string stamp)
        {
            return string.IsNullOrWhiteSpace(stamp) ? None : stamp;
        }
    }
}