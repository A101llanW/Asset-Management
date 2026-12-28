using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public enum AssistantSlotFillStatus
    {
        Collecting = 0,
        ReadyToPreview = 1,
        AwaitingConfirm = 2,
        Cancelled = 3,
        Expired = 4
    }

    public enum ToolSlotKind
    {
        Text = 0,
        Integer = 1,
        Enum = 2,
        Department = 3,
        Grade = 4,
        Section = 5,
        User = 6,
        Category = 7,
        AssetType = 8,
        Boolean = 9
    }

    public static class AssistantSlotToolNames
    {
        public const string DepartmentCreateUnits = "department_create_units";
        public const string AssetCreate = "asset_create";
    }

    public static class AssistantSlotResolverNames
    {
        public const string RoomParents = "RoomParents";
        public const string Grades = "Grades";
        public const string Sections = "Sections";
        public const string Users = "Users";
        public const string Categories = "Categories";
        public const string AssetTypes = "AssetTypes";
        public const string AssetSubTypes = "AssetSubTypes";
        public const string Departments = "Departments";
    }

    public sealed class ToolSlotDefinition
    {
        public string Name { get; set; }

        public string Prompt { get; set; }

        public ToolSlotKind Kind { get; set; }

        public bool Required { get; set; }

        public bool PerItem { get; set; }

        public int MaxLength { get; set; }

        public string[] AllowedValues { get; set; }

        public string LookupResolver { get; set; }

        public bool AppliesWhenIndependentRoom { get; set; }

        public bool AppliesWhenParentedRoom { get; set; }
    }

    public sealed class ToolSlotSchema
    {
        public string ToolName { get; set; }

        public string RequiredPermission { get; set; }

        public int MaxItems { get; set; }

        public IList<ToolSlotDefinition> Slots { get; set; } = new List<ToolSlotDefinition>();
    }
}