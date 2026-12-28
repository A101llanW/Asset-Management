using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantToolRegistry
    {
        IReadOnlyList<string> AllowedToolNames { get; }

        bool IsAllowed(string toolName);

        bool TryGet(string toolName, out AssistantToolDescriptor descriptor);

        AssistantToolResult ValidateArguments(string toolName, string argumentsJson);

        string ExportOllamaToolsJson();
    }
}