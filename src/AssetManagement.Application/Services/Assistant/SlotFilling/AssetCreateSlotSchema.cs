using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public static class AssetCreateSlotSchema
    {
        public static ToolSlotSchema Create()
        {
            return new ToolSlotSchema
            {
                ToolName = AssistantSlotToolNames.AssetCreate,
                RequiredPermission = "Assets.Create",
                MaxItems = 1,
                Slots =
                {
                    new ToolSlotDefinition
                    {
                        Name = "ItemCount",
                        Prompt = "Confirm you want to create one asset.",
                        Kind = ToolSlotKind.Integer,
                        Required = true
                    },
                    new ToolSlotDefinition
                    {
                        Name = "AssetName",
                        Prompt = "What is the asset name?",
                        Kind = ToolSlotKind.Text,
                        Required = true,
                        MaxLength = 120
                    },
                    new ToolSlotDefinition
                    {
                        Name = "AssetTag",
                        Prompt = "What asset tag should be used? (Required — the assistant never auto-allocates tag numbers.)",
                        Kind = ToolSlotKind.Text,
                        Required = true,
                        MaxLength = 60
                    },
                    new ToolSlotDefinition
                    {
                        Name = "Category",
                        Prompt = "Which asset category?",
                        Kind = ToolSlotKind.Category,
                        Required = true,
                        LookupResolver = AssistantSlotResolverNames.Categories
                    },
                    new ToolSlotDefinition
                    {
                        Name = "AssetType",
                        Prompt = "Which asset type?",
                        Kind = ToolSlotKind.AssetType,
                        Required = true,
                        LookupResolver = AssistantSlotResolverNames.AssetTypes
                    },
                    new ToolSlotDefinition
                    {
                        Name = "AssetSubType",
                        Prompt = "Which asset sub-type? (Required — brand/model come from the sub-type.)",
                        Kind = ToolSlotKind.Text,
                        Required = true,
                        LookupResolver = AssistantSlotResolverNames.AssetSubTypes
                    },
                    new ToolSlotDefinition
                    {
                        Name = "Department",
                        Prompt = "Which room or class department should hold this asset?",
                        Kind = ToolSlotKind.Department,
                        Required = true,
                        LookupResolver = AssistantSlotResolverNames.Departments
                    },
                    new ToolSlotDefinition
                    {
                        Name = "PurchaseDate",
                        Prompt = "Purchase date (yyyy-MM-dd)?",
                        Kind = ToolSlotKind.Text,
                        Required = true
                    }
                }
            };
        }
    }
}