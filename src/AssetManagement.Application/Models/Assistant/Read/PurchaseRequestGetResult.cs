using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class PurchaseRequestGetResult
    {
        public int Id { get; set; }

        public string RequestNumber { get; set; }

        public string ApprovalStatus { get; set; }

        public int DepartmentId { get; set; }

        public string DepartmentName { get; set; }

        public string Justification { get; set; }

        public string ItemDescription { get; set; }

        public DateTime CreatedAt { get; set; }

        public IList<PurchaseRequestGetLineResult> Lines { get; set; }
    }

    public sealed class PurchaseRequestGetLineResult
    {
        public int LineNumber { get; set; }

        public string ItemName { get; set; }

        public string Description { get; set; }

        public int Quantity { get; set; }
    }
}