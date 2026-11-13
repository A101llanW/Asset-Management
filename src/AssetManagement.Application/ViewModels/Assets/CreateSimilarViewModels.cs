using System;
using System.Collections.Generic;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.ViewModels
{
    /// <summary>
    /// 2026-11-13 (Allan, approved 12:56 EAT): "Create similar" - up to 100 copies of one asset in one go, like Receive Assets.
    /// Copied from the source (all editable): category, type, sub-type, name, description, depreciation method/rate/life,
    /// salvage value and the warranty LENGTH. Per row: room, purchase date, cost, serial (and warranty when overridden).
    /// </summary>
    public class CreateSimilarVm
    {
        public int SourceAssetId { get; set; }

        /// <summary>One id per form; a second save with the same id is refused (double click / refresh).</summary>
        public string BatchId { get; set; }

        public int CategoryId { get; set; }

        public int AssetTypeId { get; set; }

        public int? AssetSubTypeId { get; set; }

        public string AssetSubTypeName { get; set; }

        public string AssetName { get; set; }

        public string Description { get; set; }

        public int Quantity { get; set; }

        /// <summary>Batch default for rows with no date of their own (today).</summary>
        public DateTime? DefaultPurchaseDate { get; set; }

        /// <summary>Batch default for rows with no cost of their own (0).</summary>
        public decimal? DefaultAcquisitionCost { get; set; }

        public AssetCondition Condition { get; set; }

        public int? SupplierId { get; set; }

        public string Currency { get; set; }

        public DepreciationMethod DepreciationMethod { get; set; }

        public bool UseCustomDepreciationLife { get; set; }

        public int? DepreciationLifeMonths { get; set; }

        public bool UseCustomDepreciationRate { get; set; }

        public decimal? DepreciationRatePercent { get; set; }

        public decimal SalvageValue { get; set; }

        /// <summary>
        /// Q20: the sub-type the depreciation values on the form belong to. The page resets depreciation to the new sub-type's
        /// defaults when the type/sub-type changes and sets this to the new sub-type; a mismatch on save means stale values,
        /// so the server uses the defaults.
        /// </summary>
        public int? DepreciationSubTypeId { get; set; }

        /// <summary>Batch warranty length (blank or 0 = no warranty).</summary>
        public int? WarrantyLength { get; set; }

        /// <summary>"months" or "days".</summary>
        public string WarrantyUnit { get; set; }

        /// <summary>When true each row's own warranty length/unit is used (blank = no warranty on that row).</summary>
        public bool WarrantyPerRow { get; set; }

        public IList<CreateSimilarRowVm> Rows { get; set; } = new List<CreateSimilarRowVm>();

        /// <summary>Set by the controller (Depreciation.Manage or Financials.Edit), never posted.</summary>
        public bool CanManageDepreciationSettings { get; set; }

        /// <summary>Set by the controller: the company's default approval paths, as on the Create form.</summary>
        public IList<ApprovalProcessSettingsVm> ApprovalProcesses { get; set; } = new List<ApprovalProcessSettingsVm>();

        // ---- display only (filled by GetCreateSimilarForm) ----
        public string SourceAssetTag { get; set; }

        public string SourceAssetName { get; set; }

        public bool SourceIsRetired { get; set; }

        public int? SourceDepartmentId { get; set; }

        public string SourceDepartmentName { get; set; }

        public int? SourceAssetSubTypeId { get; set; }

        public string SourceWarrantyNote { get; set; }
    }

    public class CreateSimilarRowVm
    {
        public int? DepartmentId { get; set; }

        public DateTime? PurchaseDate { get; set; }

        public decimal? AcquisitionCost { get; set; }

        public string SerialNumber { get; set; }

        public int? WarrantyLength { get; set; }

        public string WarrantyUnit { get; set; }
    }

    /// <summary>A validation problem; Row is 1-based (null = the whole form).</summary>
    public class CreateSimilarErrorVm
    {
        public int? Row { get; set; }

        public string Field { get; set; }

        public string Message { get; set; }
    }

    public class CreateSimilarResultVm
    {
        public string BatchId { get; set; }

        public int SourceAssetId { get; set; }

        public string SourceAssetTag { get; set; }

        public string SourceAssetName { get; set; }

        public IList<CreatedAssetRowVm> Created { get; set; } = new List<CreatedAssetRowVm>();
    }

    public class CreatedAssetRowVm
    {
        public int Row { get; set; }

        public int AssetId { get; set; }

        public string AssetTag { get; set; }

        public string AssetName { get; set; }

        public string DepartmentName { get; set; }

        public DateTime PurchaseDate { get; set; }

        public decimal? AcquisitionCost { get; set; }

        public string SerialNumber { get; set; }

        public DateTime? WarrantyEndDate { get; set; }
    }

    /// <summary>Tag preview for one room: no number is reserved.</summary>
    public class CreateSimilarTagPreviewVm
    {
        public int DepartmentId { get; set; }

        public bool Structured { get; set; }

        public string Prefix { get; set; }

        public int Next { get; set; }
    }
}
