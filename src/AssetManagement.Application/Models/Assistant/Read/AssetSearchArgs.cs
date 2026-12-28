using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class AssetSearchArgs : AssistantPageRequest
    {
        public string Search { get; set; }

        public int? DepartmentId { get; set; }

        public int? CategoryId { get; set; }

        public int? AssetTypeId { get; set; }

        public int? AssetSubTypeId { get; set; }

        public AssetStatus? Status { get; set; }

        public bool UnassignedOnly { get; set; }
    }
}