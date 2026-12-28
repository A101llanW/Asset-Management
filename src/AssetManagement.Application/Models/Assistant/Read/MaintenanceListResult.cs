using System;
using System.Collections.Generic;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Models.Assistant.Read
{
    public sealed class MaintenanceListResult
    {
        public IList<MaintenanceListItemResult> Items { get; set; }

        public int TotalCount { get; set; }

        public int Page { get; set; }

        public int PageSize { get; set; }

        public bool HasMore { get; set; }
    }

    public sealed class MaintenanceListItemResult
    {
        public int Id { get; set; }

        public int AssetId { get; set; }

        public string AssetTag { get; set; }

        public string AssetName { get; set; }

        public string MaintenanceTicketNumber { get; set; }

        public string MaintenanceType { get; set; }

        public MaintenanceStatus Status { get; set; }

        public DateTime ServiceDate { get; set; }
    }
}