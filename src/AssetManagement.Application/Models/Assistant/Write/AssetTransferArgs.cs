namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class AssetTransferArgs
    {
        public int AssetId { get; set; }

        public string ToUserId { get; set; }

        public int? ToDepartmentId { get; set; }

        public string DepartmentDisposition { get; set; }

        public string Reason { get; set; }

        public string ConditionBefore { get; set; }

        public string ConditionAfter { get; set; }

        public bool MissingAccessories { get; set; }

        public string DamageNotes { get; set; }
    }
}