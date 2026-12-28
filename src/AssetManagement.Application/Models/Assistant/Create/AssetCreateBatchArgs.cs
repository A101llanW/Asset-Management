using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant.Create
{
    public sealed class AssetCreateBatchArgs
    {
        public IList<AssetCreateItemArgs> Items { get; set; }
    }

    public sealed class AssetCreateItemArgs
    {
        public string AssetName { get; set; }

        public string AssetTag { get; set; }

        public int CategoryId { get; set; }

        public int AssetTypeId { get; set; }

        public int? AssetSubTypeId { get; set; }

        public int? DepartmentId { get; set; }

        public string Brand { get; set; }

        public string Model { get; set; }

        public string SerialNumber { get; set; }

        public DateTime? PurchaseDate { get; set; }

        public decimal? AcquisitionCost { get; set; }
    }
}