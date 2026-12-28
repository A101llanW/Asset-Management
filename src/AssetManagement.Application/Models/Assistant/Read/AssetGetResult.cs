using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class AssetGetResult
    {
        public int Id { get; set; }

        public string AssetTag { get; set; }

        public string AssetName { get; set; }

        public string SerialNumber { get; set; }

        public string Brand { get; set; }

        public string Model { get; set; }

        public int? DepartmentId { get; set; }

        public string DepartmentName { get; set; }

        public string CategoryName { get; set; }

        public string AssetTypeName { get; set; }

        public string AssetSubTypeName { get; set; }

        public AssetStatus CurrentStatus { get; set; }

        public string CurrentCustodianId { get; set; }

        public string CurrentCustodianName { get; set; }
    }
}