using System;

namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class AssetReturnArgs
    {
        public int AssetId { get; set; }

        public string ReturnedById { get; set; }

        public DateTime ReturnDate { get; set; }

        public string ReturnCondition { get; set; }

        public bool MissingAccessories { get; set; }

        public string DamageNotes { get; set; }

        public string Notes { get; set; }
    }
}