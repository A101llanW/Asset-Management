using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts.Assistant;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Registry
{
    public sealed class AssistantToolRegistry : IAssistantToolRegistry
    {
        private readonly IReadOnlyList<string> _allowedNames;

        public AssistantToolRegistry()
        {
            _allowedNames = AssistantV1ToolCatalog.All.Select(t => t.Name).ToList().AsReadOnly();
        }

        public IReadOnlyList<string> AllowedToolNames => _allowedNames;

        public bool IsAllowed(string toolName)
        {
            return AssistantV1ToolCatalog.TryGet(toolName, out _);
        }

        public bool TryGet(string toolName, out AssistantToolDescriptor descriptor)
        {
            return AssistantV1ToolCatalog.TryGet(toolName, out descriptor);
        }

        public AssistantToolResult ValidateArguments(string toolName, string argumentsJson)
        {
            if (!AssistantV1ToolCatalog.TryGet(toolName, out var descriptor))
            {
                return AssistantToolResult.Fail(AssistantToolResultCode.Invalid, "Unknown tool '" + toolName + "'.");
            }

            return AssistantToolSchemaValidator.Validate(descriptor.ParametersJsonSchema, argumentsJson);
        }

        public string ExportOllamaToolsJson()
        {
            var tools = new JArray();
            foreach (var descriptor in AssistantV1ToolCatalog.All)
            {
                var parameters = JObject.Parse(descriptor.ParametersJsonSchema);
                tools.Add(new JObject
                {
                    ["type"] = "function",
                    ["function"] = new JObject
                    {
                        ["name"] = descriptor.Name,
                        ["description"] = descriptor.Description,
                        ["parameters"] = parameters
                    }
                });
            }

            return tools.ToString();
        }
    }
}