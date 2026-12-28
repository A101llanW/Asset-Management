using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant.Create
{
    public sealed class RoomCreateBatchArgs
    {
        public IList<RoomCreateItemArgs> Items { get; set; }
    }

    public sealed class RoomCreateItemArgs
    {
        public string Name { get; set; }

        public string TagInitials { get; set; }

        public int? ParentDepartmentId { get; set; }

        public string Code { get; set; }

        public string Description { get; set; }

        public string RoomCustodianUserId { get; set; }

        public int? SectionId { get; set; }
    }
}