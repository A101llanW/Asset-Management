using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.ViewModels
{
    public class AssetFilterVm
    {
        public string Search { get; set; }

        /// <summary>
        /// Linked items (migration 114), "By sub-type" grouped list: null/true = combine linked sub-types into one row
        /// (default); false = show each sub-type separately.
        /// </summary>
        public bool? CombineLinked { get; set; }

        public int? DepartmentId { get; set; }

        /// <summary>
        /// Asset Register department popup (2026-11-09): sub-department (or class) under <see cref="DepartmentId"/>.
        /// Checked by <see cref="Helpers.AssetUnitFilter.Apply"/>; a sub-department outside the chosen department is dropped.
        /// </summary>
        public int? SubDepartmentId { get; set; }

        /// <summary>Asset Register department popup: room under the sub-department (or directly under the department).</summary>
        public int? FilterRoomId { get; set; }

        /// <summary>
        /// Asset Register department popup: true (default once the popup is used) = the chosen department / sub-department
        /// and every unit below it; false = assets registered on that unit itself. Null with only DepartmentId = legacy filter.
        /// </summary>
        public bool? IncludeSubUnits { get; set; }

        /// <summary>
        /// Resolved by <see cref="Helpers.AssetUnitFilter.Apply"/> from the popup selection (never bound from the request):
        /// the asset's own department must be one of these. When set, it replaces the exact DepartmentId match.
        /// </summary>
        public IList<int> UnitDepartmentIds { get; internal set; }

        /// <summary>Set by <see cref="Helpers.AssetUnitFilter.Apply"/> when part of the popup selection was not allowed and was dropped.</summary>
        public bool UnitFilterRejected { get; internal set; }

        /// <summary>Migration 116: company section id filter (a section includes its sub-groups). Null = all sections.</summary>
        public int? Section { get; set; }

        public int? CategoryId { get; set; }

        /// <summary>Optional multi-select department filter (reports). Applied as IN (...) when non-empty.</summary>
        public IList<int> DepartmentIds { get; set; }

        /// <summary>Optional multi-select category filter (reports). Applied as IN (...) when non-empty.</summary>
        public IList<int> CategoryIds { get; set; }

        public int? AssetTypeId { get; set; }

        public int? AssetSubTypeId { get; set; }

        public int? SupplierId { get; set; }

        /// <summary>rel1014a: purchase / PO filter. Keeps assets received on this purchase record (AssetReceiving), assigned or not.</summary>
        public int? PurchaseRecordId { get; set; }

        public AssetStatus? Status { get; set; }

        public string CustodianUserId { get; set; }

        /// <summary>When true, limits results to assets with no current custodian.</summary>
        public bool UnassignedOnly { get; set; }

        /// <summary>When true, limits results to assets with no sub-type (AssetSubTypeId IS NULL) so they can be classified.</summary>
        public bool MissingSubTypeOnly { get; set; }

        /// <summary>When true, returns all organization assets regardless of the user's department scope.</summary>
        public bool OrganizationWide { get; set; }

        /// <summary>flat (default) or grouped.</summary>
        public string ListViewMode { get; set; }

        /// <summary>Entry date (Asset.CreatedAt) lower bound, UTC inclusive.</summary>
        public DateTime? CreatedFromUtc { get; set; }

        /// <summary>Entry date (Asset.CreatedAt) upper bound, UTC exclusive.</summary>
        public DateTime? CreatedToUtcExclusive { get; set; }

        /// <summary>Keeps assets with at least one AssetAssignment.AssignedDate at or after this UTC instant.</summary>
        public DateTime? AssignedFromUtc { get; set; }

        /// <summary>Keeps assets with at least one AssetAssignment.AssignedDate before this UTC instant.</summary>
        public DateTime? AssignedToUtcExclusive { get; set; }

        /// <summary>When true, list rows also carry CreatedAt, LastAssignedAt and LastActivityAt (print candidates).</summary>
        public bool IncludeActivityDates { get; set; }

        /// <summary>product, department, category, type, subtype, or status — used when ListViewMode is grouped.</summary>
        public string GroupBy { get; set; }
    }

    public class AssetListVm
    {
        public int Id { get; set; }

        public string AssetTag { get; set; }

        public string AssetName { get; set; }

        public int CategoryId { get; set; }

        public string CategoryName { get; set; }

        public string SerialNumber { get; set; }

        public string DepartmentName { get; set; }

        public int? DepartmentId { get; set; }

        public int AssetTypeId { get; set; }

        public string AssetTypeName { get; set; }

        public int? AssetSubTypeId { get; set; }

        public string Brand { get; set; }

        public string Model { get; set; }

        public string AssetSubTypeName { get; set; }

        public string CurrentCustodianId { get; set; }

        public string CurrentCustodianName { get; set; }

        public AssetStatus CurrentStatus { get; set; }

        /// <summary>The asset's own price; null = "Not set".</summary>
        public decimal? AcquisitionCost { get; set; }

        /// <summary>Asset.CreatedAt (UTC); only filled when AssetFilterVm.IncludeActivityDates.</summary>
        public DateTime? CreatedAt { get; set; }

        /// <summary>Latest AssetAssignment.AssignedDate (UTC); only filled when AssetFilterVm.IncludeActivityDates.</summary>
        public DateTime? LastAssignedAt { get; set; }

        /// <summary>Latest of CreatedAt, UpdatedAt and AssetCustodyEvent.ActionDate (UTC); only filled when AssetFilterVm.IncludeActivityDates.</summary>
        public DateTime? LastActivityAt { get; set; }
    }

    public class AssetCreateVm
    {
        [Display(Name = AssetNameRules.DisplayName)]
        [Required(ErrorMessage = AssetNameRules.RequiredMessage)]
        [StringLength(AssetNameRules.MaxLength, ErrorMessage = "Asset name cannot be longer than {1} characters.")]
        public string AssetName { get; set; }

        [Required]
        [StringLength(60)]
        public string AssetTag { get; set; }

        [Required]
        public int CategoryId { get; set; }

        [Required]
        public int AssetTypeId { get; set; }

        public int? AssetSubTypeId { get; set; }

        public string AssetSubTypeName { get; set; }

        [StringLength(120)]
        public string Brand { get; set; }

        [StringLength(120)]
        public string Model { get; set; }

        [StringLength(120)]
        public string SerialNumber { get; set; }

        public string Description { get; set; }

        [Required]
        public DateTime PurchaseDate { get; set; }

        /// <summary>
        /// The asset's own price. Optional: blank = "Not set" (never copied from the sub-type price);
        /// an explicit 0.00 is allowed and saved as 0.
        /// </summary>
        [Range(0, 999999999)]
        public decimal? AcquisitionCost { get; set; }

        public decimal TaxAmount { get; set; }

        public string TaxInputMode { get; set; }

        [Range(0, 999999999)]
        public decimal? TaxInputValue { get; set; }

        [StringLength(10)]
        public string Currency { get; set; }

        public int? SupplierId { get; set; }

        /// <summary>rel1014a: purchase / PO filter. Keeps assets received on this purchase record (AssetReceiving), assigned or not.</summary>
        public int? PurchaseRecordId { get; set; }

        public int? DepartmentId { get; set; }

        public string ConditionOnReceipt { get; set; }

        public int? UsefulLifeMonths { get; set; }

        public decimal SalvageValue { get; set; }

        public bool UseCustomDepreciationLife { get; set; }

        public int? DepreciationLifeMonths { get; set; }

        public bool UseCustomDepreciationRate { get; set; }

        [Range(0.01, 100)]
        public decimal? DepreciationRatePercent { get; set; }

        public DepreciationMethod DepreciationMethod { get; set; }

        public DateTime DepreciationStartDate { get; set; }

        public bool IsInsured { get; set; }

        public decimal? InsuredValue { get; set; }

        public DateTime? WarrantyStartDate { get; set; }

        public DateTime? WarrantyEndDate { get; set; }

        public AssetStatus CurrentStatus { get; set; }

        /// <summary>Create similar (2026-11-13): the batch condition. Null = New (the Create form does not post it).</summary>
        public AssetCondition? Condition { get; set; }

        public bool CanManageDepreciationSettings { get; set; }

        public IList<ApprovalProcessSettingsVm> ApprovalProcesses { get; set; } = new List<ApprovalProcessSettingsVm>();

        /// <summary>Acquisition cost before edit; used to detect price changes.</summary>
        public decimal? PreviousAcquisitionCost { get; set; }

        /// <summary>individual, subtype, or filtered — see AcquisitionCostApplyScopes.</summary>
        public string AcquisitionCostApplyScope { get; set; }

        public int? PriceApplyCategoryId { get; set; }

        public int? PriceApplyAssetTypeId { get; set; }

        public int? PriceApplyAssetSubTypeId { get; set; }

        public int? PriceApplyDepartmentId { get; set; }

        public AssetStatus? PriceApplyStatus { get; set; }
    }

    public class AssetEditVm : AssetCreateVm
    {
        [Required]
        public int Id { get; set; }

        /// <summary>
        /// Filled by AssetService.Update (not posted): stored approval-stage ids from another organisation that
        /// were dropped on this save. Controllers may show them as guidance after the redirect.
        /// </summary>
        public IList<string> ReferenceGuardNotices
        {
            get { return _referenceGuardNotices ?? (_referenceGuardNotices = new List<string>()); }
        }

        private IList<string> _referenceGuardNotices;
    }

    public class AssetDetailsVm
    {
        /// <summary>True when the user sees this asset only because they are its current custodian (not for Edit).</summary>
        public bool ViewedAsCustodianOnly { get; set; }

        /// <summary>
        /// True when the user sees this asset only because it is tagged on a requisition they can approve or have
        /// approved (2026-10-29). Read-only: no edit, assign, transfer, return, incident, claim, disposal or documents.
        /// </summary>
        public bool ViewedForRequisitionApprovalOnly { get; set; }

        public int Id { get; set; }

        public string AssetTag { get; set; }

        public string AssetName { get; set; }

        public string SerialNumber { get; set; }

        public string Brand { get; set; }

        public string Model { get; set; }

        public string DepartmentName { get; set; }

        public string CategoryName { get; set; }

        public string AssetTypeName { get; set; }

        public string AssetSubTypeName { get; set; }

        public string SupplierName { get; set; }

        public string CurrentCustodianId { get; set; }

        public string CurrentCustodianName { get; set; }

        public string StatusGuidance { get; set; }

        public AssetStatus CurrentStatus { get; set; }

        /// <summary>The asset's own price; null = "Not set".</summary>
        public decimal? AcquisitionCost { get; set; }

        public decimal TaxAmount { get; set; }

        public decimal SalvageValue { get; set; }

        public DepreciationMethod DepreciationMethod { get; set; }

        public int? UsefulLifeMonths { get; set; }

        public DateTime DepreciationStartDate { get; set; }

        public decimal CurrentBookValue { get; set; }

        public decimal AccumulatedDepreciation { get; set; }

        public AssetDepreciationSettingsVm DepreciationSettings { get; set; }

        public int DepreciationElapsedMonths { get; set; }

        public DateTime PurchaseDate { get; set; }

        public string PolicyReference { get; set; }

        public DateTime? WarrantyEndDate { get; set; }

        public IEnumerable<AssetCustodyTimelineVm> CustodyHistory { get; set; } = new List<AssetCustodyTimelineVm>();

        public IEnumerable<PendingTransferApprovalVm> PendingTransfers { get; set; } = new List<PendingTransferApprovalVm>();

        public PendingDisposalApprovalVm PendingDisposal { get; set; }

        public IEnumerable<MaintenanceRecordListVm> MaintenanceRecords { get; set; } = new List<MaintenanceRecordListVm>();

        public IEnumerable<IncidentListVm> Incidents { get; set; } = new List<IncidentListVm>();

        public IEnumerable<ClaimListVm> InsuranceClaims { get; set; } = new List<ClaimListVm>();

        public IEnumerable<InsurancePolicyListVm> InsurancePolicies { get; set; } = new List<InsurancePolicyListVm>();

        public AssetTcoVm TotalCostOfOwnership { get; set; }

        public IEnumerable<AssetDocumentVm> Documents { get; set; } = new List<AssetDocumentVm>();

        public IEnumerable<AssetDocumentStatusRowVm> DocumentRows { get; set; } = new List<AssetDocumentStatusRowVm>();

        /// <summary>When this asset's current tag was previously used on a retired asset, that retired asset id.</summary>
        public int? ReusedFromRetiredAssetId { get; set; }
    }

    public class AssetCustodyTimelineVm
    {
        public DateTime ActionDate { get; set; }

        public string ActionType { get; set; }

        public string FromEntity { get; set; }

        public string ToEntity { get; set; }

        public string ConditionBefore { get; set; }

        public string ConditionAfter { get; set; }

        public string Reason { get; set; }

        public string ApprovedById { get; set; }

        public string ApprovedBy { get; set; }

        public string Notes { get; set; }
    }

    public class AssetDisposalRequestVm
    {
        [Required]
        public int AssetId { get; set; }

        [Required]
        [StringLength(500)]
        public string DisposalReason { get; set; }

        [Required]
        public DisposalMethod DisposalMethod { get; set; }

        [StringLength(500)]
        public string Notes { get; set; }
    }

    public class AssetDisposalApprovalVm
    {
        [Required]
        public int AssetId { get; set; }

        [Range(0, 999999999)]
        public decimal? DisposalAmount { get; set; }

        public DateTime? DisposalDate { get; set; }

        [StringLength(500)]
        public string Notes { get; set; }
    }
}
