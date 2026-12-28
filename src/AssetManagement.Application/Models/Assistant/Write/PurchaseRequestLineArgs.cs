namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class PurchaseRequestLineArgs
    {
        public string ItemName { get; set; }

        public string Description { get; set; }

        public int Quantity { get; set; } = 1;

        public int? TargetAssetId { get; set; }

        public int? AssetCategoryId { get; set; }

        public int? AssetTypeId { get; set; }

        public int? AssetSubTypeId { get; set; }
    }
}