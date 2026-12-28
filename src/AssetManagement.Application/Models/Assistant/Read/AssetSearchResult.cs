using System.Collections.Generic;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class AssetSearchResult
    {
        public IList<AssetSearchItemResult> Items { get; set; }

        public int TotalCount { get; set; }

        public int Page { get; set; }

        public int PageSize { get; set; }

        public bool HasMore { get; set; }
    }

    public sealed class AssetSearchItemResult
    {
        public int Id { get; set; }

        public string AssetTag { get; set; }

        public string AssetName { get; set; }

        public string DepartmentName { get; set; }

        public int? DepartmentId { get; set; }

        public string CategoryName { get; set; }

        public string AssetTypeName { get; set; }

        public string AssetSubTypeName { get; set; }

        public string CurrentCustodianName { get; set; }

        public AssetStatus CurrentStatus { get; set; }
    }
}