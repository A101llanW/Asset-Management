using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public interface IAssistantToolCatalog
    {
        bool TryGet(string name, out IAssistantTool tool);

        IReadOnlyList<IAssistantTool> ListForMode(AssistantMode mode, bool toolsEnabled);
    }
}