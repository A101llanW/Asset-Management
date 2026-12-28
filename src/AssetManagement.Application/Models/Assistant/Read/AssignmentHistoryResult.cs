using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class AssignmentHistoryResult
    {
        public int AssetId { get; set; }

        public IList<AssignmentHistoryItemResult> Items { get; set; }

        public int TotalCount { get; set; }

        public int Page { get; set; }

        public int PageSize { get; set; }

        public bool HasMore { get; set; }
    }

    public sealed class AssignmentHistoryItemResult
    {
        public int? AssetId { get; set; }

        public string ToUserId { get; set; }

        public string ToUserName { get; set; }

        public int? ToDepartmentId { get; set; }

        public string ToDepartmentName { get; set; }

        public string AssignmentType { get; set; }

        public DateTime AssignedDate { get; set; }

        public DateTime? ExpectedReturnDate { get; set; }
    }
}