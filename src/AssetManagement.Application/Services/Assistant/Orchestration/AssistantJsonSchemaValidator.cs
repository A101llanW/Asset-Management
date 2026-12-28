using AssetManagement.Application.Contracts.Assistant;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    /// <summary>Minimal validator until Slice 2 supplies a full JSON Schema implementation.</summary>
    public sealed class AssistantJsonSchemaValidator : IAssistantToolSchemaValidator
    {
        public bool TryValidate(string jsonSchema, string argumentsJson, out string error)
        {
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                error = "Arguments are required.";
                return false;
            }

            try
            {
                var token = JToken.Parse(argumentsJson);
                if (token.Type != JTokenType.Object)
                {
                    error = "Arguments must be a JSON object.";
                    return false;
                }
            }
            catch (Newtonsoft.Json.JsonReaderException)
            {
                error = "Arguments must be valid JSON.";
                return false;
            }

            error = null;
            return true;
        }
    }
}