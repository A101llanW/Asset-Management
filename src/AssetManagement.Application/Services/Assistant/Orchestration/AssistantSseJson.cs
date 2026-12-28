using Newtonsoft.Json;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    internal static class AssistantSseJson
    {
        public static string Serialize(object value)
        {
            return JsonConvert.SerializeObject(value);
        }
    }
}