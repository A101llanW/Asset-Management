using System;
using System.Collections.Generic;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.ViewModels
{
    public class ReportsHubVm
    {
        public DashboardVm Dashboard { get; set; }

        public int AssetRegisterCount { get; set; }

        public int CustodyMovementCount { get; set; }

        public int DepartmentCount { get; set; }

        public int PendingApprovalCount { get; set; }

        public IList<ReportDefinitionVm> ReportDefinitions { get; set; } = new List<ReportDefinitionVm>();

        public IList<ReportLookupVm> Departments { get; set; } = new List<ReportLookupVm>();

        public IList<ReportLookupVm> Categories { get; set; } = new List<ReportLookupVm>();

        /// <summary>Migration 116: the company's active sections (sub-groups as "Section / Sub-group"); empty = no Section filter.</summary>
        public IList<ReportLookupVm> Sections { get; set; } = new List<ReportLookupVm>();
    }

    public class ReportDefinitionVm
    {
        public string Key { get; set; }

        public string Title { get; set; }

        public string Description { get; set; }

        public string Section { get; set; }

        public string ThemeColor { get; set; }

        public bool SupportsDepartmentFilter { get; set; }

        public bool SupportsDateRange { get; set; }

        public bool SupportsCategoryFilter { get; set; }

        public bool SupportsStatusFilter { get; set; }

        public string DefaultPeriodPreset { get; set; }

        public bool UsesForwardPeriods { get; set; }

        public string RequiredPermission { get; set; }

        /// <summary>Linked items (migration 114): the report offers "Combine linked items" (default on).</summary>
        public bool SupportsLinkedItems { get; set; }
    }

    public class ReportLookupVm
    {
        public int Id { get; set; }

        public string Name { get; set; }
    }

    public class ReportExportRequestVm
    {
        public string ReportType { get; set; }

        public string PeriodPreset { get; set; }

        public DateTime? FromDate { get; set; }

        public DateTime? ToDate { get; set; }

        public int? DepartmentId { get; set; }

        /// <summary>Migration 116: company section id filter (a section includes its sub-groups). Null = all. Combines (AND) with the department filter.</summary>
        public int? Section { get; set; }

        public int? CategoryId { get; set; }

        /// <summary>Multi-select department filter (Customize Reports). Empty = all departments in scope.</summary>
        public List<int> DepartmentIds { get; set; }

        /// <summary>Multi-select category filter (Customize Reports). Empty = all categories.</summary>
        public List<int> CategoryIds { get; set; }

        public AssetStatus? Status { get; set; }

        public string SortBy { get; set; }

        public string SortDirection { get; set; }

        /// <summary>Linked items (migration 114): null/true = count linked sub-types together (default); false = separately.</summary>
        public bool? CombineLinked { get; set; }

        /// <summary>Optional host base URL (e.g. https://app.example.com) for absolute logo URLs in HTML/PDF exports.</summary>
        public string ApplicationBaseUrl { get; set; }
    }

    public class ReportBrandingVm
    {
        public string OrganizationName { get; set; }

        public string OrganizationLogoUrl { get; set; }
    }

    public class ReportDocumentResultVm
    {
        public string Html { get; set; }

        public byte[] CsvBytes { get; set; }

        public int RowCount { get; set; }

        public string FileName { get; set; }

        public string Title { get; set; }
    }

    public class NotificationInboxVm
    {
        public int Id { get; set; }

        public string UserId { get; set; }

        public bool IsPersonal { get; set; }

        public string Type { get; set; }

        public string Subject { get; set; }

        public string Message { get; set; }

        public string Status { get; set; }

        public DateTime CreatedAt { get; set; }

        public string LinkUrl { get; set; }
    }
}
