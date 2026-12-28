using System.Collections.Generic;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class ToolSlotSchemaRegistry
    {
        private readonly Dictionary<string, ToolSlotSchema> _schemas;

        public ToolSlotSchemaRegistry()
        {
            _schemas = new Dictionary<string, ToolSlotSchema>(System.StringComparer.OrdinalIgnoreCase)
            {
                { AssistantSlotToolNames.DepartmentCreateUnits, DepartmentCreateUnitsSlotSchema.Create() },
                { AssistantSlotToolNames.AssetCreate, AssetCreateSlotSchema.Create() }
            };
        }

        public ToolSlotSchema Get(string toolName)
        {
            ToolSlotSchema schema;
            return string.IsNullOrWhiteSpace(toolName) || !_schemas.TryGetValue(toolName, out schema) ? null : schema;
        }

        public string DetectToolFromText(string userText)
        {
            if (AssistantSlotValueParser.LooksLikeAssetCreate(userText))
            {
                return AssistantSlotToolNames.AssetCreate;
            }

            if (AssistantSlotValueParser.LooksLikeDepartmentCreate(userText))
            {
                return AssistantSlotToolNames.DepartmentCreateUnits;
            }

            return null;
        }
    }
}