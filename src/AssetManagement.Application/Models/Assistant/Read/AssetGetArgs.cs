namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class AssetGetArgs
    {
        public int? AssetId { get; set; }

        public string AssetTag { get; set; }
    }
}