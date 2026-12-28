using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantSlotProposal
    {
        public int? ItemCount { get; set; }

        public string UnitKind { get; set; }

        public IList<string> Names { get; set; }

        public string ParentDepartmentName { get; set; }

        public string YearName { get; set; }

        public string SectionName { get; set; }

        public IList<string> TagInitials { get; set; }

        public string AssetName { get; set; }

        public string AssetTag { get; set; }

        public string CategoryName { get; set; }

        public string AssetTypeName { get; set; }

        public string DepartmentName { get; set; }
    }
}