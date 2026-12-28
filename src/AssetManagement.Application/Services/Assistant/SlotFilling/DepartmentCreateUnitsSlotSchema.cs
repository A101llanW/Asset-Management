using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public static class DepartmentCreateUnitsSlotSchema
    {
        public static ToolSlotSchema Create()
        {
            return new ToolSlotSchema
            {
                ToolName = AssistantSlotToolNames.DepartmentCreateUnits,
                RequiredPermission = "Departments.Create",
                MaxItems = 10,
                Slots =
                {
                    new ToolSlotDefinition
                    {
                        Name = "ItemCount",
                        Prompt = "How many rooms or classes should I create (up to 10)?",
                        Kind = ToolSlotKind.Integer,
                        Required = true
                    },
                    new ToolSlotDefinition
                    {
                        Name = "UnitKind",
                        Prompt = "Should these be staff/office/shared rooms (DepartmentKind.Room), or student classrooms/streams (DepartmentKind.Class)?",
                        Kind = ToolSlotKind.Enum,
                        Required = true,
                        AllowedValues = new[] { "Room", "Class" }
                    },
                    new ToolSlotDefinition
                    {
                        Name = "IndependentRoom",
                        Prompt = "Are these standalone rooms (no parent department), or under an administrative unit?",
                        Kind = ToolSlotKind.Boolean,
                        Required = false
                    },
                    new ToolSlotDefinition
                    {
                        Name = "ParentDepartment",
                        Prompt = "Which administrative department or sub-unit should these rooms sit under?",
                        Kind = ToolSlotKind.Department,
                        Required = true,
                        LookupResolver = AssistantSlotResolverNames.RoomParents,
                        AppliesWhenParentedRoom = true
                    },
                    new ToolSlotDefinition
                    {
                        Name = "Year",
                        Prompt = "Which year should this class stream belong to?",
                        Kind = ToolSlotKind.Grade,
                        Required = true,
                        LookupResolver = AssistantSlotResolverNames.Grades
                    },
                    new ToolSlotDefinition
                    {
                        Name = "Section",
                        Prompt = "Which school section applies (optional)?",
                        Kind = ToolSlotKind.Section,
                        Required = false,
                        LookupResolver = AssistantSlotResolverNames.Sections
                    },
                    new ToolSlotDefinition
                    {
                        Name = "Name",
                        Prompt = "What is the name of this room or class?",
                        Kind = ToolSlotKind.Text,
                        Required = true,
                        PerItem = true,
                        MaxLength = 120
                    },
                    new ToolSlotDefinition
                    {
                        Name = "TagInitials",
                        Prompt = "What tag initials should new assets in this room or class use?",
                        Kind = ToolSlotKind.Text,
                        Required = true,
                        PerItem = true,
                        MaxLength = 40
                    },
                    new ToolSlotDefinition
                    {
                        Name = "Code",
                        Prompt = "What short code should this standalone room use?",
                        Kind = ToolSlotKind.Text,
                        Required = true,
                        PerItem = true,
                        MaxLength = 20,
                        AppliesWhenIndependentRoom = true
                    },
                    new ToolSlotDefinition
                    {
                        Name = "RoomCustodian",
                        Prompt = "Optional: assign a room custodian (name or email).",
                        Kind = ToolSlotKind.User,
                        Required = false,
                        PerItem = true,
                        LookupResolver = AssistantSlotResolverNames.Users
                    },
                    new ToolSlotDefinition
                    {
                        Name = "ClassTeacher",
                        Prompt = "Optional: assign a class teacher (name or email).",
                        Kind = ToolSlotKind.User,
                        Required = false,
                        PerItem = true,
                        LookupResolver = AssistantSlotResolverNames.Users
                    }
                }
            };
        }
    }
}