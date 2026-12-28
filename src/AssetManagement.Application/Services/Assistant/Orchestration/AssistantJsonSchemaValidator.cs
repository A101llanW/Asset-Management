using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantJsonSchemaValidator : IAssistantToolSchemaValidator
    {
        public bool TryValidate(string jsonSchema, string argumentsJson, out string error)
        {
            var result = AssistantToolSchemaValidator.Validate(jsonSchema, argumentsJson);
            if (result.Code == AssistantToolResultCode.Ok)
            {
                error = null;
                return true;
            }

            error = result.Message;
            return false;
        }
    }
}