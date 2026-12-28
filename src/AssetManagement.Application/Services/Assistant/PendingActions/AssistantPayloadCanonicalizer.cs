using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    public static class AssistantPayloadCanonicalizer
    {
        public static string Canonicalize(string argumentsJson)
        {
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                return "{}";
            }

            var token = JToken.Parse(argumentsJson);
            var normalized = NormalizeToken(token);
            return normalized.ToString(Formatting.None);
        }

        private static JToken NormalizeToken(JToken token)
        {
            if (token is JObject obj)
            {
                var sorted = new JObject();
                foreach (var property in obj.Properties().OrderBy(p => p.Name, System.StringComparer.Ordinal))
                {
                    sorted.Add(property.Name, NormalizeToken(property.Value));
                }

                return sorted;
            }

            if (token is JArray array)
            {
                var list = new JArray();
                foreach (var item in array)
                {
                    list.Add(NormalizeToken(item));
                }

                return list;
            }

            return token.DeepClone();
        }
    }
}