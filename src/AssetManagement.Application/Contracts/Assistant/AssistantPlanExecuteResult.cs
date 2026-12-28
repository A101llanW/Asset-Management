using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Assistant
{
    public sealed class AssistantPlanExecuteResult
    {
        public bool Ok { get; set; }

        public string Code { get; set; }

        public string Summary { get; set; }

        public IList<int> CreatedDepartmentIds { get; set; } = new List<int>();

        public IList<int> CreatedAssetIds { get; set; } = new List<int>();
    }
}