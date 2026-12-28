using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class PurchaseRequestListResult
    {
        public IList<PurchaseRequestListItemResult> Items { get; set; }

        public int TotalCount { get; set; }

        public int Page { get; set; }

        public int PageSize { get; set; }

        public bool HasMore { get; set; }
    }

    public sealed class PurchaseRequestListItemResult
    {
        public int Id { get; set; }

        public string RequestNumber { get; set; }

        public string DepartmentName { get; set; }

        public string ApprovalStatus { get; set; }

        public DateTime CreatedAt { get; set; }

        public int Quantity { get; set; }

        public string ItemDescription { get; set; }
    }
}