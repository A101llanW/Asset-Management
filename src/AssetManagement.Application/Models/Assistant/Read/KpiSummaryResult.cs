namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class KpiSummaryResult
    {
        public int TotalAssets { get; set; }

        public int AssignedAssets { get; set; }

        public int UnassignedAssets { get; set; }

        public int MaintenanceAndDamagedAssets { get; set; }

        public int LostAssets { get; set; }

        public decimal TotalAcquisitionValue { get; set; }

        public decimal TotalCurrentBookValue { get; set; }

        public int? ExpiringWarrantyCount { get; set; }

        public int? ExpiringInsuranceCount { get; set; }
    }
}