namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantToolSchemaValidator
    {
        bool TryValidate(string jsonSchema, string argumentsJson, out string error);
    }
}