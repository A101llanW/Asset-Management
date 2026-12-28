namespace AssetManagement.Application.Contracts.Assistant.Security
{
    public interface IAssistantToolPolicy
    {
        bool IsHardDenied(string toolName);

        bool IsAllowListed(string toolName);
    }
}