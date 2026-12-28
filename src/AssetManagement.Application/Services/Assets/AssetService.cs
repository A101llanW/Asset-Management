using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public partial class AssetService : IAssetService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuditWriter _auditWriter;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IAssetScanLookupRepository _assetScanLookupRepository;
        private readonly IUserService _userService;
        private readonly ICurrentUserContext _currentUser;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAssetQueryService _assetQueryService;
        private readonly IAssetWorkflowGuard _workflowGuard;
        private readonly IApprovalWorkflowEngine _approvalEngine;
        private readonly IOutboxWriter _outboxWriter;
        private readonly IWebhookService _webhookService;
        private readonly IReferenceDataCache _referenceDataCache;
        private readonly IAssetSubTypeService _assetSubTypeService;
        private readonly IOperationsQueryRepository _operationsQueryRepository;
        private readonly IAuthorizationService _authorizationService;

        private readonly IAssetTagSequenceStore _tagSequenceStore;
        private readonly IAssetTagRenameStore _tagRenameStore;

        public AssetService(
            IUnitOfWork unitOfWork,
            IAuditWriter auditWriter,
            IDepartmentScopeService departmentScope,
            IAssetScanLookupRepository assetScanLookupRepository,
            IUserService userService,
            ICurrentUserContext currentUser,
            IOrganizationScopeService organizationScope,
            IAssetQueryService assetQueryService,
            IAssetWorkflowGuard workflowGuard,
            IApprovalWorkflowEngine approvalEngine,
            IOutboxWriter outboxWriter,
            IWebhookService webhookService,
            IReferenceDataCache referenceDataCache,
            IAssetSubTypeService assetSubTypeService,
            IOperationsQueryRepository operationsQueryRepository,
            IAuthorizationService authorizationService,
            IAssetTagSequenceStore tagSequenceStore = null,
            IAssetTagRenameStore tagRenameStore = null)
        {
            _tagSequenceStore = tagSequenceStore;
            _tagRenameStore = tagRenameStore;
            _unitOfWork = unitOfWork;
            _auditWriter = auditWriter;
            _departmentScope = departmentScope;
            _assetScanLookupRepository = assetScanLookupRepository;
            _userService = userService;
            _currentUser = currentUser;
            _organizationScope = organizationScope;
            _assetQueryService = assetQueryService;
            _workflowGuard = workflowGuard;
            _approvalEngine = approvalEngine;
            _outboxWriter = outboxWriter;
            _webhookService = webhookService;
            _referenceDataCache = referenceDataCache;
            _assetSubTypeService = assetSubTypeService;
            _operationsQueryRepository = operationsQueryRepository;
            _authorizationService = authorizationService;
        }

        public IEnumerable<AssetListVm> GetAssets(AssetFilterVm filter)
        {
            var items = new List<AssetListVm>();
            _assetQueryService.StreamExport(filter, "tag", "asc", row =>
            {
                items.Add(new AssetListVm
                {
                    AssetTag = row.AssetTag,
                    AssetName = row.AssetName,
                    CategoryName = row.CategoryName,
                    DepartmentName = row.DepartmentName,
                    CurrentCustodianId = row.CurrentCustodianId,
                    CurrentStatus = row.CurrentStatus,
                    AcquisitionCost = row.AcquisitionCost
                });
            });
            return items;
        }

        public AssetListPageVm GetAssetListPage(AssetFilterVm filter, string sort, string direction, int page, int pageSize)
        {
            return _assetQueryService.GetListPage(filter, sort, direction, page, pageSize);
        }

        public AssetPriceSummaryVm GetAssetPriceSummary(AssetFilterVm filter)
        {
            return _assetQueryService.GetPriceSummary(filter);
        }

        public AssetGroupListPageVm GetAssetGroupListPage(AssetFilterVm filter, string sort, string direction, int page, int pageSize)
        {
            return _assetQueryService.GetGroupedListPage(filter, sort, direction, page, pageSize);
        }

        public AssetGroupMembersPageVm GetAssetGroupMembers(
            AssetFilterVm filter,
            string assetName,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus? groupStatus,
            int? groupCategoryId,
            int? groupAssetTypeId,
            int skip,
            int take)
        {
            return _assetQueryService.GetGroupMembers(
                filter,
                assetName,
                assetSubTypeId,
                groupDepartmentId,
                groupStatus,
                groupCategoryId,
                groupAssetTypeId,
                skip,
                take);
        }

        public int CountAssets(AssetFilterVm filter)
        {
            return _assetQueryService.Count(filter);
        }

        public AssetScanLookupVm LookupByScanCode(string code, bool applyDepartmentScope = true, bool includeDetails = true, bool matchSerialNumber = true)
        {
            var lookupKey = ScanCodeHelper.ToLookupKey(code);
            if (string.IsNullOrWhiteSpace(lookupKey))
            {
                return new AssetScanLookupVm { Found = false, Message = "Scan code is required." };
            }

            var organizationId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                return new AssetScanLookupVm { Found = false, Message = "Organization context is required for scan lookup." };
            }

            if (!includeDetails)
            {
                var exists = _assetScanLookupRepository.ExistsByScanCode(lookupKey, organizationId.Value, matchSerialNumber);
                return new AssetScanLookupVm
                {
                    Found = exists,
                    Message = exists ? "Asset found." : "No active asset matched that code."
                };
            }

            var departmentId = applyDepartmentScope ? _departmentScope.ScopedDepartmentId : null;
            var match = _assetScanLookupRepository.FindByScanCode(lookupKey, organizationId.Value, departmentId, matchSerialNumber);
            if (match == null)
            {
                return new AssetScanLookupVm { Found = false, Message = "No active asset matched that code." };
            }

            var asset = _unitOfWork.Repository<Asset>().GetById(match.Id);
            if (asset != null && applyDepartmentScope)
            {
                _departmentScope.EnsureCanAccessAsset(asset);
            }

            return new AssetScanLookupVm
            {
                Found = true,
                AssetId = match.Id,
                AssetTag = match.AssetTag,
                AssetName = match.AssetName,
                DepartmentName = match.DepartmentName,
                CurrentStatus = match.CurrentStatus,
                BarcodeOrQRCode = match.BarcodeOrQRCode,
                SerialNumber = match.SerialNumber,
                Brand = match.Brand,
                Model = match.Model,
                CategoryName = match.CategoryName,
                CustodianName = match.CustodianName,
                CustodianUserId = match.CustodianUserId,
                CustodianPersonName = match.CustodianPersonName,
                CustodianEmail = match.CustodianEmail,
                AssetTypeName = match.AssetTypeName,
                AssetSubTypeName = match.AssetSubTypeName,
                Condition = match.Condition,
                PurchaseDate = match.PurchaseDate,
                ReceivedDate = match.ReceivedDate,
                DepartmentId = match.DepartmentId,
                SectionLabel = match.SectionLabel,
                OrganizationUsesSections = match.OrganizationUsesSections,
                PhotoFilePath = match.PhotoFilePath,
                PhotoContentType = match.PhotoContentType,
                PhotoDocumentType = match.PhotoDocumentType,
                AcquisitionCost = match.AcquisitionCost,
                Currency = match.Currency,
                SupplierName = match.SupplierName,
                LocationPath = match.LocationPath ?? new System.Collections.Generic.List<AssetScanLocationLevel>()
            };
        }

        public AssetTcoVm GetTotalCostOfOwnership(int assetId)
        {
            return GetTotalCostOfOwnership(assetId, true);
        }

        private AssetTcoVm GetTotalCostOfOwnership(int assetId, bool enforceDepartmentScope)
        {
            var asset = _unitOfWork.Repository<Asset>().GetById(assetId);
            if (asset == null)
            {
                throw new BusinessException("Asset not found.");
            }

            if (enforceDepartmentScope)
            {
                _departmentScope.EnsureCanAccessAsset(asset);
            }

            var maintenanceTotal = _unitOfWork.Repository<AssetMaintenanceRecord>().Find(x => x.AssetId == assetId && x.IsActive)
                .Sum(x => x.Cost);
            var insuranceExposure = _unitOfWork.Repository<InsurancePolicy>().Find(x => x.AssetId == assetId && x.IsActive)
                .Sum(x => x.InsuredValue);
            // Unpriced ("Not set") assets contribute no acquisition cost; no sub-type fallback.
            var total = (asset.AcquisitionCost ?? 0m) + asset.TaxAmount + maintenanceTotal;

            return new AssetTcoVm
            {
                AssetId = assetId,
                AcquisitionCost = asset.AcquisitionCost,
                TaxAmount = asset.TaxAmount,
                MaintenanceTotal = maintenanceTotal,
                InsuranceExposure = insuranceExposure,
                TotalCostOfOwnership = total
            };
        }

        public AssetDetailsVm GetById(int id)
        {
            var asset = _unitOfWork.Repository<Asset>().GetById(id);
            if (asset == null)
            {
                return null;
            }

            var enforceDepartmentScope = true;
            var viewedAsCustodianOnly = false;
            var viewedForRequisitionApprovalOnly = false;
            try
            {
                _departmentScope.EnsureCanAccessAsset(asset);
            }
            catch (BusinessException)
            {
                if (IsCurrentUserCustodian(asset))
                {
                    // The current custodian always sees the asset they hold, whatever its department
                    // (e.g. assigned with "Keep in <class>"; QA2 R-myassets-finance). Read-only: Edit stays scoped.
                    viewedAsCustodianOnly = true;
                }
                else if (CanViewAssetForPendingTransferApproval(asset))
                {
                    // Pending transfer / disposal approver (unchanged).
                }
                else if (CanViewAssetForRequisitionApproval(asset))
                {
                    // 2026-10-29 (#7): an approver who can act on, or has acted on, a requisition sees the assets tagged
                    // on it (e.g. Finance, which most flows pass through). Read-only: Edit and the asset actions stay
                    // scoped (EnsureCanAccessAsset is unchanged).
                    viewedForRequisitionApprovalOnly = true;
                }
                else
                {
                    return null;
                }

                enforceDepartmentScope = false;
            }

            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                return null;
            }

            var departmentLookup = _referenceDataCache.GetDepartments(organizationId.Value, false)
                .ToDictionary(x => x.Id, x => x.Name);
            var categoryLookup = _referenceDataCache.GetCategories(organizationId.Value, false)
                .ToDictionary(x => x.Id, x => x.Name);
            var supplierLookup = _referenceDataCache.GetSuppliers(organizationId.Value, false)
                .ToDictionary(x => x.Id, x => x.SupplierName);
            var roleLookup = _referenceDataCache.GetRoles(organizationId.Value)
                .ToDictionary(x => x.Id, x => x.Name);

            // Newest first by the effective action time (same-day date-only events use their recording time),
            // then CreatedAt and Id so events with the same timestamp keep a stable, newest-first order.
            var custodyEvents = _unitOfWork.Repository<AssetCustodyEvent>().Find(x => x.AssetId == id).ToList()
                .OrderByDescending(x => CustodyTimelineOrdering.EffectiveActionDate(x.ActionDate, x.CreatedAt))
                .ThenByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .ToList();
            var timelineUserIds = custodyEvents
                .SelectMany(x => new[] { x.FromUserId, x.ToUserId, x.ApprovedById })
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var userLookup = BuildUserDisplayLookup(organizationId.Value, timelineUserIds);
            var timeline = custodyEvents
                .Select(x => new AssetCustodyTimelineVm
                {
                    ActionDate = CustodyTimelineOrdering.EffectiveActionDate(x.ActionDate, x.CreatedAt),
                    ActionType = x.ActionType.ToString(),
                    FromEntity = BuildTransferEntityLabel(x.FromUserId, x.FromDepartmentId, departmentLookup, userLookup),
                    ToEntity = BuildTransferEntityLabel(x.ToUserId, x.ToDepartmentId, departmentLookup, userLookup),
                    ConditionBefore = x.ConditionBefore,
                    ConditionAfter = x.ConditionAfter,
                    Reason = x.Reason,
                    ApprovedById = x.ApprovedById,
                    ApprovedBy = ResolveUserDisplayName(x.ApprovedById, userLookup),
                    Notes = x.Notes
                }).ToList();

            var pendingTransfers = _unitOfWork.Repository<AssetTransfer>()
                .Find(x => x.AssetId == id && x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.TransferDate).ToList();
            var transferIds = pendingTransfers.Select(x => x.Id).ToList();
            var transferActions = transferIds.Count == 0
                ? new Dictionary<int, List<TransferApprovalAction>>()
                : _unitOfWork.Repository<TransferApprovalAction>().GetAll()
                    .Where(x => transferIds.Contains(x.AssetTransferId))
                    .ToList()
                    .GroupBy(x => x.AssetTransferId)
                    .ToDictionary(x => x.Key, x => x.OrderBy(y => y.StageNumber).ThenBy(y => y.DecisionDate).ToList());

            var pendingDisposal = _unitOfWork.Repository<DisposalRecord>()
                .Find(x => x.AssetId == id && x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.DisposalRequestDate).FirstOrDefault();
            var disposalActions = pendingDisposal == null
                ? new List<DisposalApprovalAction>()
                : _unitOfWork.Repository<DisposalApprovalAction>().Find(x => x.DisposalRecordId == pendingDisposal.Id)
                    .OrderBy(x => x.StageNumber).ThenBy(x => x.DecisionDate).ToList();

            var assetType = _unitOfWork.Repository<AssetType>().GetById(asset.AssetTypeId);
            var category = _unitOfWork.Repository<AssetCategory>().GetById(asset.CategoryId);
            string assetSubTypeName = null;
            if (asset.AssetSubTypeId.HasValue)
            {
                var assetSubType = _unitOfWork.Repository<AssetSubType>().GetById(asset.AssetSubTypeId.Value);
                if (assetSubType != null)
                {
                    assetSubTypeName = AssetSubTypeNormalizer.NormalizeName(assetSubType.Name);
                }
            }

            var depreciationSettings = DepreciationSettingsResolver.Resolve(asset, assetType, category);
            var depreciationPosition = DepreciationCalculator.Compute(asset, depreciationSettings, DateTime.UtcNow);

            return new AssetDetailsVm
            {
                Id = asset.Id,
                ViewedAsCustodianOnly = viewedAsCustodianOnly,
                ViewedForRequisitionApprovalOnly = viewedForRequisitionApprovalOnly,
                AssetTag = asset.AssetTag,
                AssetName = asset.AssetName,
                StatusGuidance = BuildStatusGuidance(asset.CurrentStatus),
                SerialNumber = asset.SerialNumber,
                Brand = asset.Brand,
                Model = asset.Model,
                DepartmentName = asset.DepartmentId.HasValue && departmentLookup.ContainsKey(asset.DepartmentId.Value)
                    ? departmentLookup[asset.DepartmentId.Value]
                    : null,
                CategoryName = categoryLookup.ContainsKey(asset.CategoryId) ? categoryLookup[asset.CategoryId] : null,
                AssetTypeName = assetType != null ? assetType.Name : null,
                AssetSubTypeName = assetSubTypeName,
                SupplierName = asset.SupplierId.HasValue && supplierLookup.ContainsKey(asset.SupplierId.Value)
                    ? supplierLookup[asset.SupplierId.Value]
                    : null,
                CurrentCustodianId = asset.CurrentCustodianId,
                CurrentStatus = asset.CurrentStatus,
                AcquisitionCost = asset.AcquisitionCost,
                TaxAmount = asset.TaxAmount,
                SalvageValue = asset.SalvageValue,
                DepreciationMethod = asset.DepreciationMethod,
                UsefulLifeMonths = asset.UsefulLifeMonths,
                DepreciationStartDate = asset.DepreciationStartDate,
                CurrentBookValue = depreciationPosition.CurrentBookValue,
                AccumulatedDepreciation = depreciationPosition.AccumulatedDepreciation,
                DepreciationSettings = DepreciationSettingsHelper.ToViewModel(depreciationSettings),
                DepreciationElapsedMonths = depreciationPosition.ElapsedMonths,
                PurchaseDate = asset.PurchaseDate,
                PolicyReference = asset.PolicyReference,
                WarrantyEndDate = asset.WarrantyEndDate,
                CustodyHistory = timeline,
                PendingTransfers = pendingTransfers.Select(x => BuildPendingTransferVm(
                    x, roleLookup, departmentLookup, transferActions.ContainsKey(x.Id) ? transferActions[x.Id] : new List<TransferApprovalAction>())).ToList(),
                PendingDisposal = pendingDisposal == null ? null : BuildPendingDisposalVm(pendingDisposal, roleLookup, disposalActions),
                MaintenanceRecords = BuildMaintenanceList(id),
                Incidents = BuildIncidentList(id),
                InsuranceClaims = BuildClaimList(id),
                InsurancePolicies = _unitOfWork.Repository<InsurancePolicy>().Find(x => x.AssetId == id)
                    .OrderByDescending(x => x.PolicyEndDate)
                    .Select(x => new InsurancePolicyListVm
                    {
                        Id = x.Id,
                        AssetId = x.AssetId,
                        InsurerName = x.InsurerName,
                        PolicyNumber = x.PolicyNumber,
                        PolicyStartDate = x.PolicyStartDate,
                        PolicyEndDate = x.PolicyEndDate,
                        InsuredValue = x.InsuredValue,
                        ClaimEligibility = x.ClaimEligibility
                    })
                    .ToList(),
                TotalCostOfOwnership = GetTotalCostOfOwnership(id, enforceDepartmentScope)
            };
        }

        private List<MaintenanceRecordListVm> BuildMaintenanceList(int assetId)
        {
            return _unitOfWork.Repository<AssetMaintenanceRecord>()
                .Find(x => x.AssetId == assetId)
                .OrderByDescending(x => x.ServiceDate)
                .Select(x => new MaintenanceRecordListVm
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    MaintenanceTicketNumber = x.MaintenanceTicketNumber,
                    MaintenanceType = x.MaintenanceType.ToString(),
                    ReportedIssue = x.ReportedIssue,
                    Status = x.Status,
                    ServiceDate = x.ServiceDate,
                    CompletionDate = x.CompletionDate,
                    Outcome = x.Outcome
                })
                .ToList();
        }

        private List<IncidentListVm> BuildIncidentList(int assetId)
        {
            return _unitOfWork.Repository<AssetIncident>()
                .Find(x => x.AssetId == assetId)
                .OrderByDescending(x => x.IncidentDate)
                .Select(x => new IncidentListVm
                {
                    Id = x.Id,
                    IncidentNumber = x.IncidentNumber,
                    AssetId = x.AssetId,
                    IncidentType = x.IncidentType.ToString(),
                    Severity = x.Severity,
                    IncidentDate = x.IncidentDate,
                    ResolutionStatus = x.ResolutionStatus
                })
                .ToList();
        }

        private List<ClaimListVm> BuildClaimList(int assetId)
        {
            return _unitOfWork.Repository<InsuranceClaim>()
                .Find(x => x.AssetId == assetId)
                .OrderByDescending(x => x.ClaimDate)
                .Select(x => new ClaimListVm
                {
                    Id = x.Id,
                    ClaimNumber = x.ClaimNumber,
                    AssetId = x.AssetId,
                    ClaimType = x.ClaimType,
                    Insurer = x.Insurer,
                    ClaimStatus = x.ClaimStatus,
                    ClaimDate = x.ClaimDate
                })
                .ToList();
        }

        public int Create(AssetCreateVm model)
        {
            return CreateCore(model, false);
        }

        public int CreateReceived(AssetCreateVm model)
        {
            return CreateCore(model, true);
        }

        private int CreateCore(AssetCreateVm model, bool allowBlankSubTypeWhenTypeHasNone)
        {
            if (model == null)
            {
                throw new BusinessException("Asset details are required.");
            }

            EnsureAssetCreateAuthorized();

            // Server-side name guard (never trust the form): trimmed, not blank, within AssetNameRules.MaxLength.
            model.AssetName = AssetNameRules.EnsureValid(model.AssetName);
            model.AcquisitionCost = EnsureValidOwnPrice(model.AcquisitionCost);
            model.AssetTag = NormalizeAssetTag(ResolveAssetTagForCreate(model));
            ValidateUniqueness(model.AssetTag, model.SerialNumber, null);
            var createOrganizationId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            var referenceGuard = NewReferenceGuard();
            if (createOrganizationId.HasValue)
            {
                // Same-org guard: every referenced id must belong to the organisation the asset is created in.
                referenceGuard.EnsureAssetReferencesInOrganization(
                    createOrganizationId.Value,
                    NormalizeOptionalId(model.DepartmentId),
                    model.CategoryId,
                    model.AssetTypeId,
                    NormalizeOptionalId(model.AssetSubTypeId),
                    NormalizeOptionalId(model.SupplierId),
                    "Assets.Create",
                    null);
                referenceGuard.EnsureProcessesInOrganization(
                    createOrganizationId.Value,
                    model.ApprovalProcesses,
                    "Assets.Create",
                    nameof(Asset),
                    null);
            }
            var entity = new Asset
            {
                AssetName = model.AssetName,
                AssetTag = model.AssetTag,
                CategoryId = model.CategoryId,
                AssetTypeId = model.AssetTypeId,
                SerialNumber = model.SerialNumber,
                Description = model.Description,
                PurchaseDate = model.PurchaseDate,
                AcquisitionCost = model.AcquisitionCost,
                TaxAmount = model.TaxAmount,
                Currency = string.IsNullOrWhiteSpace(model.Currency)
                    ? ApprovalWorkflowSettingsHelper.GetDefaultCurrencyCode(_unitOfWork.Repository<SystemSetting>().GetAll())
                    : model.Currency.Trim().ToUpperInvariant(),
                SupplierId = NormalizeOptionalId(model.SupplierId),
                DepartmentId = NormalizeOptionalId(model.DepartmentId),
                CurrentCustodianId = null,
                ConditionOnReceipt = model.ConditionOnReceipt,
                UsefulLifeMonths = UsefulLifeResolver.Resolve(_unitOfWork, model.AssetTypeId, model.CategoryId),
                SalvageValue = 0,
                DepreciationMethod = DepreciationMethod.StraightLine,
                DepreciationStartDate = model.PurchaseDate,
                CurrentBookValue = AssetPriceRules.OpeningBookValue(model.AcquisitionCost),
                AccumulatedDepreciation = 0,
                IsInsured = model.IsInsured,
                InsuredValue = model.InsuredValue,
                WarrantyStartDate = model.WarrantyStartDate,
                WarrantyEndDate = model.WarrantyEndDate,
                CurrentStatus = model.CurrentStatus == 0 ? AssetStatus.InStore : model.CurrentStatus,
                Condition = model.Condition ?? AssetCondition.New,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            DepreciationSettingsHelper.ApplyAssetOverrides(entity, model, model.CanManageDepreciationSettings);
            ApplyCalculatedDepreciation(entity);

            ApplyGuardedApprovalStages(entity, model.ApprovalProcesses, createOrganizationId, referenceGuard, "Assets.Create");
            ApplySubType(entity, model, allowBlankSubTypeWhenTypeHasNone);

            _unitOfWork.Repository<Asset>().Add(entity);
            SaveChangesTranslatingTagClash(entity, null);
            _auditWriter.Write("Assets.Create", nameof(Asset), entity.Id.ToString(), null, entity.AssetTag);
            return entity.Id;
        }

        public void RelocateToClassDepartment(int assetId, int targetDepartmentId, string actorUserId)
        {
            RelocateToDepartmentOfKind(assetId, targetDepartmentId, actorUserId, DepartmentKind.Class);
        }

        /// <summary>
        /// Move to room: same eligibility, scope and permissions as Move to class, but the target must be an
        /// active Room (DepartmentKind.Room). The source can be any kind of department (or company custody).
        /// </summary>
        public void RelocateToRoomDepartment(int assetId, int targetDepartmentId, string actorUserId)
        {
            RelocateToDepartmentOfKind(assetId, targetDepartmentId, actorUserId, DepartmentKind.Room);
        }

        private void RelocateToDepartmentOfKind(int assetId, int targetDepartmentId, string actorUserId, DepartmentKind targetKind, string batchId = null)
        {
            var label = targetKind == DepartmentKind.Room ? "room" : "class";
            var plural = targetKind == DepartmentKind.Room ? "rooms" : "classes";
            if (string.IsNullOrWhiteSpace(actorUserId))
            {
                throw new BusinessException("Current user is required to relocate an asset.");
            }

            if (targetDepartmentId <= 0)
            {
                throw new BusinessException("Target " + label + " is required.");
            }

            if (!_authorizationService.HasPermission(actorUserId, "Assets.Edit")
                && !_authorizationService.HasPermission(actorUserId, "Assets.Transfer"))
            {
                throw new BusinessException("You do not have permission to move assets between " + plural + ".");
            }

            var asset = _unitOfWork.Repository<Asset>().GetById(assetId);
            if (asset == null || !asset.IsActive)
            {
                throw new BusinessException("Asset not found.");
            }

            var targetDepartment = _unitOfWork.Repository<Department>().GetById(targetDepartmentId);
            if (targetDepartment == null || !targetDepartment.IsActive)
            {
                throw new BusinessException("Target " + label + " was not found or is inactive.");
            }

            if (asset.OrganizationId.HasValue && targetDepartment.OrganizationId.HasValue
                && targetDepartment.OrganizationId != asset.OrganizationId)
            {
                NewReferenceGuard().Report(asset.OrganizationId.Value, "Assets.Relocate", nameof(Asset), asset.Id.ToString(), "DepartmentId", targetDepartmentId.ToString(), true);
                throw new BusinessException("Target " + label + " was not found or is inactive.");
            }

            if (targetDepartment.DepartmentKind != targetKind)
            {
                throw new BusinessException("Target department must be a " + label + ".");
            }

            EnsureRelocateScope(asset, targetDepartment, actorUserId);
            EnsureRelocatableAssetState(asset, plural);
            _workflowGuard.EnsureNoBlockingWorkflow(assetId);

            var fromDepartmentId = NormalizeOptionalId(asset.DepartmentId);
            if (fromDepartmentId.HasValue && fromDepartmentId.Value == targetDepartmentId)
            {
                throw new BusinessException("Asset is already registered to the selected " + label + ".");
            }

            if (fromDepartmentId.HasValue)
            {
                var fromDepartment = _unitOfWork.Repository<Department>().GetById(fromDepartmentId.Value);
                AssetMoveRules.Ensure(fromDepartment == null ? (DepartmentKind?)null : fromDepartment.DepartmentKind, AssetMoveRules.IsAdministrationRoot(fromDepartment), targetDepartment.DepartmentKind);
            }

            var now = DateTime.UtcNow;
            var relocateEvent = new AssetCustodyEvent
            {
                AssetId = asset.Id,
                ActionType = CustodyActionType.Transferred,
                ActionDate = now,
                FromDepartmentId = fromDepartmentId,
                ToDepartmentId = targetDepartmentId,
                Reason = "Relocated between " + plural,
                CreatedAt = now,
                IsActive = true
            };
            _unitOfWork.Repository<AssetCustodyEvent>().Add(relocateEvent);
            AssetMovementRecorder.FromCustodyEvent(
                _unitOfWork,
                asset,
                relocateEvent,
                targetKind == DepartmentKind.Room ? AssetMovementType.RelocateRoom : AssetMovementType.RelocateClass,
                actorUserId,
                batchId);

            asset.DepartmentId = targetDepartmentId;
            asset.UpdatedAt = now;
            _unitOfWork.Repository<Asset>().Update(asset);
            _unitOfWork.SaveChanges();
            _auditWriter.Write(
                targetKind == DepartmentKind.Room ? "Assets.RelocateRoom" : "Assets.RelocateClass",
                nameof(Asset),
                asset.Id.ToString(),
                fromDepartmentId.HasValue ? fromDepartmentId.Value.ToString() : null,
                targetDepartmentId.ToString());
        }

        public AssetBulkActionResultVm RelocateGroupToClassDepartment(
            string assetName,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus status,
            int targetDepartmentId,
            string actorUserId)
        {
            return RelocateGroupToDepartmentOfKind(assetName, assetSubTypeId, groupDepartmentId, status, targetDepartmentId, actorUserId, DepartmentKind.Class);
        }

        public AssetBulkActionResultVm RelocateGroupToRoomDepartment(
            string assetName,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus status,
            int targetDepartmentId,
            string actorUserId)
        {
            return RelocateGroupToDepartmentOfKind(assetName, assetSubTypeId, groupDepartmentId, status, targetDepartmentId, actorUserId, DepartmentKind.Room);
        }

        /// <summary>
        /// Flat asset list bulk "Move to classroom" (Allan, 2026-10-27): each selected asset goes through the same
        /// single-asset checks as "Move to classroom" (active classroom target, from a room or another class
        /// (Allan, 2026-10-29, t770u), scope, no custodian, relocatable status, no blocking workflow). Refused assets are skipped
        /// with a message; the rest share one movement batch.
        /// </summary>
        public AssetBulkActionResultVm RelocateSelectedToClassDepartment(
            IList<int> assetIds,
            int targetDepartmentId,
            string actorUserId)
        {
            var ids = (assetIds ?? new List<int>()).Where(x => x > 0).Distinct().ToList();
            if (ids.Count == 0)
            {
                throw new BusinessException("Select at least one asset.");
            }

            if (targetDepartmentId <= 0)
            {
                throw new BusinessException("Target class is required.");
            }

            var messages = new List<string>();
            var processed = 0;
            var skipped = 0;
            var batchId = AssetMovementRecorder.NewBatchId();
            foreach (var assetId in ids)
            {
                try
                {
                    RelocateToDepartmentOfKind(assetId, targetDepartmentId, actorUserId, DepartmentKind.Class, batchId);
                    processed++;
                }
                catch (BusinessException ex)
                {
                    skipped++;
                    var asset = _unitOfWork.Repository<Asset>().GetById(assetId);
                    messages.Add((asset != null ? asset.AssetTag : "Asset #" + assetId) + ": " + ex.Message);
                }
            }

            return new AssetBulkActionResultVm
            {
                ProcessedCount = processed,
                SkippedCount = skipped,
                Messages = messages
            };
        }

        private AssetBulkActionResultVm RelocateGroupToDepartmentOfKind(
            string assetName,
            int? assetSubTypeId,
            int? groupDepartmentId,
            AssetStatus status,
            int targetDepartmentId,
            string actorUserId,
            DepartmentKind targetKind)
        {
            if (string.IsNullOrWhiteSpace(assetName))
            {
                throw new BusinessException("Asset group name is required.");
            }

            var assets = _unitOfWork.Repository<Asset>().GetAll()
                .Where(x => x.IsActive
                    && x.AssetName == assetName.Trim()
                    && x.CurrentStatus == status
                    && MatchesOptionalId(x.AssetSubTypeId, assetSubTypeId)
                    && MatchesOptionalId(x.DepartmentId, groupDepartmentId))
                .OrderBy(x => x.AssetTag)
                .ToList();

            if (assets.Count == 0)
            {
                throw new BusinessException("No assets found for this group.");
            }

            var messages = new List<string>();
            var processed = 0;
            var skipped = 0;

            var groupBatchId = AssetMovementRecorder.NewBatchId();
            foreach (var asset in assets)
            {
                try
                {
                    RelocateToDepartmentOfKind(asset.Id, targetDepartmentId, actorUserId, targetKind, groupBatchId);
                    processed++;
                }
                catch (BusinessException ex)
                {
                    skipped++;
                    messages.Add(asset.AssetTag + ": " + ex.Message);
                }
            }

            return new AssetBulkActionResultVm
            {
                ProcessedCount = processed,
                SkippedCount = skipped,
                Messages = messages
            };
        }

        public void UpdateStatus(int id, AssetStatus status)
        {
            var entity = _unitOfWork.Repository<Asset>().GetById(id);
            SoftDeletePolicy.EnsureActive(entity, "Asset not found.");

            _departmentScope.EnsureCanAccessAsset(entity);

            if (entity.CurrentStatus == AssetStatus.Disposed)
            {
                throw new BusinessException("Disposed assets cannot be modified.");
            }

            _workflowGuard.EnsureNoBlockingWorkflow(id);

            var oldStatus = entity.CurrentStatus;
            entity.CurrentStatus = status;
            entity.UpdatedAt = DateTime.UtcNow;
            _unitOfWork.Repository<Asset>().Update(entity);
            _unitOfWork.SaveChanges();
            _auditWriter.Write("Assets.UpdateStatus", nameof(Asset), entity.Id.ToString(), oldStatus.ToString(), status.ToString());
            _webhookService.QueueDelivery(
                "asset.status_changed",
                "{\"assetId\":" + entity.Id + ",\"status\":\"" + status + "\"}");
        }

        public void Update(AssetEditVm model)
        {
            model.AssetTag = NormalizeAssetTag(model.AssetTag);
            ValidateUniqueness(model.AssetTag, model.SerialNumber, model.Id);
            var entity = _unitOfWork.Repository<Asset>().GetById(model.Id);
            SoftDeletePolicy.EnsureActive(entity, "Asset not found.");

            _departmentScope.EnsureCanAccessAsset(entity);

            if (entity.CurrentStatus == AssetStatus.Disposed)
            {
                throw new BusinessException("Disposed assets cannot be modified.");
            }

            var oldDepartmentId = NormalizeOptionalId(entity.DepartmentId);
            var newDepartmentId = NormalizeOptionalId(model.DepartmentId);
            var departmentChanged = oldDepartmentId != newDepartmentId;
            if (departmentChanged)
            {
                EnsureEditDepartmentChangeAllowed(entity, newDepartmentId);
            }

            var editOrganizationId = entity.OrganizationId
                ?? (_organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId());
            var referenceGuard = NewReferenceGuard();
            if (editOrganizationId.HasValue)
            {
                // Same-org guard on changed references only (unchanged values were already stored; keeps Edit fast).
                referenceGuard.EnsureAssetReferencesInOrganization(
                    editOrganizationId.Value,
                    departmentChanged ? newDepartmentId : null,
                    model.CategoryId != entity.CategoryId ? (int?)model.CategoryId : null,
                    model.AssetTypeId != entity.AssetTypeId ? (int?)model.AssetTypeId : null,
                    NormalizeOptionalId(model.AssetSubTypeId) != NormalizeOptionalId(entity.AssetSubTypeId) ? NormalizeOptionalId(model.AssetSubTypeId) : null,
                    NormalizeOptionalId(model.SupplierId) != NormalizeOptionalId(entity.SupplierId) ? NormalizeOptionalId(model.SupplierId) : null,
                    "Assets.Edit",
                    entity.Id.ToString());
                // Posted stages only count for processes that require approval (others keep the stored stages).
                referenceGuard.EnsureProcessesInOrganization(
                    editOrganizationId.Value,
                    (model.ApprovalProcesses ?? new List<ApprovalProcessSettingsVm>()).Where(x => x != null && x.RequiresApproval).ToList(),
                    "Assets.Edit",
                    nameof(Asset),
                    entity.Id.ToString());
            }

            // Server-side name guard: trimmed and not blank. The length limit applies when the name is changed; an
            // unchanged older name (created before the limit) is kept as stored, not re-validated.
            var postedName = AssetNameRules.Normalize(model.AssetName);
            model.AssetName = postedName != null && string.Equals(postedName, AssetNameRules.Normalize(entity.AssetName), StringComparison.Ordinal)
                ? postedName
                : AssetNameRules.EnsureValid(postedName);

            var oldSnapshot = entity.AssetName + "|" + entity.AssetTag + "|" + entity.CurrentStatus;
            var oldPrice = entity.AcquisitionCost;
            model.AcquisitionCost = EnsureValidOwnPrice(model.AcquisitionCost);
            entity.AssetName = model.AssetName;
            entity.AssetTag = model.AssetTag;
            entity.CategoryId = model.CategoryId;
            entity.AssetTypeId = model.AssetTypeId;
            entity.SerialNumber = model.SerialNumber;
            entity.Description = model.Description;
            entity.PurchaseDate = model.PurchaseDate;
            entity.AcquisitionCost = model.AcquisitionCost;
            entity.TaxAmount = model.TaxAmount;
            entity.Currency = string.IsNullOrWhiteSpace(model.Currency)
                ? ApprovalWorkflowSettingsHelper.GetDefaultCurrencyCode(_unitOfWork.Repository<SystemSetting>().GetAll())
                : model.Currency.Trim().ToUpperInvariant();
            entity.SupplierId = NormalizeOptionalId(model.SupplierId);
            entity.DepartmentId = newDepartmentId;
            // The Edit form has no Condition-on-receipt field, so a missing value must not clear it.
            if (model.ConditionOnReceipt != null)
            {
                entity.ConditionOnReceipt = model.ConditionOnReceipt;
            }
            entity.UsefulLifeMonths = UsefulLifeResolver.Resolve(_unitOfWork, model.AssetTypeId, model.CategoryId);
            entity.IsInsured = model.IsInsured;
            entity.InsuredValue = model.InsuredValue;
            entity.WarrantyStartDate = model.WarrantyStartDate;
            entity.WarrantyEndDate = model.WarrantyEndDate;
            if (entity.CurrentStatus != model.CurrentStatus && model.CurrentStatus != 0)
            {
                _workflowGuard.EnsureNoBlockingWorkflow(entity.Id);
            }

            if (model.CurrentStatus != 0)
            {
                entity.CurrentStatus = model.CurrentStatus;
            }
            entity.UpdatedAt = DateTime.UtcNow;

            DepreciationSettingsHelper.ApplyAssetOverrides(entity, model, model.CanManageDepreciationSettings);
            ApplyCalculatedDepreciation(entity);

            var storedTransferRoleIds = entity.TransferApprovalStageRoleIds;
            var storedTransferUserIds = entity.TransferApprovalStageUserIds;
            var storedDisposalRoleIds = entity.DisposalApprovalStageRoleIds;
            var storedDisposalUserIds = entity.DisposalApprovalStageUserIds;
            ApplyGuardedApprovalStages(entity, model.ApprovalProcesses, editOrganizationId, referenceGuard, "Assets.Edit");
            // When a process does not require approval its stage pickers are not in play (and may show no
            // match for a stored role, posting ""): keep the stored stage roles/users instead of wiping them,
            // but never keep ids that belong to another organisation: those are dropped, logged and flagged.
            if (!entity.RequireTransferApproval)
            {
                RestoreStoredStages(
                    entity,
                    editOrganizationId,
                    referenceGuard,
                    storedTransferRoleIds,
                    storedTransferUserIds,
                    "TransferApprovalStageRoleIds",
                    "Transfer",
                    model,
                    (roles, users) =>
                    {
                        entity.TransferApprovalStageRoleIds = roles;
                        entity.TransferApprovalStageUserIds = users;
                    });
            }

            if (!entity.RequireDisposalApproval)
            {
                RestoreStoredStages(
                    entity,
                    editOrganizationId,
                    referenceGuard,
                    storedDisposalRoleIds,
                    storedDisposalUserIds,
                    "DisposalApprovalStageRoleIds",
                    "Disposal",
                    model,
                    (roles, users) =>
                    {
                        entity.DisposalApprovalStageRoleIds = roles;
                        entity.DisposalApprovalStageUserIds = users;
                    });
            }

            ApplySubType(entity, model);

            if (departmentChanged)
            {
                var editEvent = new AssetCustodyEvent
                {
                    AssetId = entity.Id,
                    ActionType = CustodyActionType.Transferred,
                    ActionDate = entity.UpdatedAt.Value,
                    FromDepartmentId = oldDepartmentId,
                    ToDepartmentId = newDepartmentId,
                    Reason = "Department changed",
                    Notes = "Asset Edit",
                    CreatedAt = entity.UpdatedAt.Value,
                    IsActive = true
                };
                _unitOfWork.Repository<AssetCustodyEvent>().Add(editEvent);
                AssetMovementRecorder.FromCustodyEvent(_unitOfWork, entity, editEvent, AssetMovementType.Edit, _currentUser == null ? null : _currentUser.UserId);
            }

            _unitOfWork.Repository<Asset>().Update(entity);
            SaveChangesTranslatingTagClash(entity, entity.Id);
            _auditWriter.Write("Assets.Edit", nameof(Asset), entity.Id.ToString(), oldSnapshot, entity.AssetName + "|" + entity.AssetTag + "|" + entity.CurrentStatus);
            if (departmentChanged)
            {
                _auditWriter.Write(
                    "Assets.Edit.Department",
                    nameof(Asset),
                    entity.Id.ToString(),
                    DescribeDepartmentForAudit(oldDepartmentId),
                    DescribeDepartmentForAudit(newDepartmentId));
            }
            if (oldPrice != entity.AcquisitionCost)
            {
                _auditWriter.Write(
                    "Assets.SetPrice",
                    nameof(Asset),
                    entity.Id.ToString(),
                    "price=" + AssetPriceRules.Format(oldPrice),
                    "price=" + AssetPriceRules.Format(entity.AcquisitionCost) + ";source=AssetEdit");
            }
        }

        /// <summary>
        /// Sets (or clears to "Not set") one asset's own price, e.g. from the sub-type details list.
        /// Same rules as Asset Edit: Assets.Edit permission, department scope, not disposed, audited.
        /// Never reads or copies the sub-type price.
        /// </summary>
        public void SetAcquisitionCost(int assetId, decimal? acquisitionCost, string actorUserId)
        {
            if (string.IsNullOrWhiteSpace(actorUserId))
            {
                throw new BusinessException("Current user is required to update the asset price.");
            }

            if (!_authorizationService.HasPermission(actorUserId, "Assets.Edit"))
            {
                throw new BusinessException("You do not have permission to update asset prices.");
            }

            var entity = _unitOfWork.Repository<Asset>().GetById(assetId);
            SoftDeletePolicy.EnsureActive(entity, "Asset not found.");
            _departmentScope.EnsureCanAccessAsset(entity);
            if (entity.CurrentStatus == AssetStatus.Disposed)
            {
                throw new BusinessException("Disposed assets cannot be modified.");
            }

            var price = EnsureValidOwnPrice(acquisitionCost);
            var oldPrice = entity.AcquisitionCost;
            if (oldPrice == price)
            {
                return;
            }

            entity.AcquisitionCost = price;
            entity.UpdatedAt = DateTime.UtcNow;
            ApplyCalculatedDepreciation(entity);
            _unitOfWork.Repository<Asset>().Update(entity);
            _unitOfWork.SaveChanges();
            _auditWriter.Write(
                "Assets.SetPrice",
                nameof(Asset),
                entity.Id.ToString(),
                "price=" + AssetPriceRules.Format(oldPrice),
                "price=" + AssetPriceRules.Format(price) + ";source=SubTypeDetails");
        }

        private static decimal? EnsureValidOwnPrice(decimal? price)
        {
            var normalized = AssetPriceRules.Normalize(price);
            var error = AssetPriceRules.Validate(normalized);
            if (error != null)
            {
                throw new BusinessException(error);
            }

            return normalized;
        }

        public int CountAcquisitionCostApplyCandidates(int sourceAssetId, string scope, AssetFilterVm filter)
        {
            return ResolveAcquisitionCostTargets(sourceAssetId, scope, filter, includeSource: false).Count;
        }

        public AssetBulkActionResultVm ApplyAcquisitionCost(
            int sourceAssetId,
            decimal acquisitionCost,
            string scope,
            AssetFilterVm filter,
            string actorUserId)
        {
            if (acquisitionCost < 0)
            {
                throw new BusinessException("Acquisition cost cannot be negative.");
            }

            if (string.IsNullOrWhiteSpace(actorUserId))
            {
                throw new BusinessException("Current user is required to apply acquisition cost.");
            }

            if (!_authorizationService.HasPermission(actorUserId, "Assets.Edit"))
            {
                throw new BusinessException("You do not have permission to update asset prices.");
            }

            if (string.Equals(scope, AcquisitionCostApplyScopes.Individual, StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(scope))
            {
                return new AssetBulkActionResultVm
                {
                    ProcessedCount = 0,
                    SkippedCount = 0,
                    Messages = new List<string>()
                };
            }

            var targets = ResolveAcquisitionCostTargets(sourceAssetId, scope, filter, includeSource: false);
            if (targets.Count == 0)
            {
                throw new BusinessException("No matching assets were found for this price update.");
            }

            var messages = new List<string>();
            var processed = 0;
            var skipped = 0;

            foreach (var asset in targets)
            {
                try
                {
                    _departmentScope.EnsureCanAccessAsset(asset);
                    _workflowGuard.EnsureNoBlockingWorkflow(asset.Id);
                    ApplyAcquisitionCostToAsset(asset, acquisitionCost);
                    processed++;
                }
                catch (BusinessException ex)
                {
                    skipped++;
                    messages.Add(asset.AssetTag + ": " + ex.Message);
                }
            }

            if (processed > 0)
            {
                _unitOfWork.SaveChanges();
                _auditWriter.Write(
                    "Assets.ApplyAcquisitionCost." + scope,
                    nameof(Asset),
                    sourceAssetId.ToString(),
                    null,
                    "cost=" + acquisitionCost + ";processed=" + processed + ";skipped=" + skipped);
            }

            return new AssetBulkActionResultVm
            {
                ProcessedCount = processed,
                SkippedCount = skipped,
                Messages = messages
            };
        }

        public void Delete(int id)
        {
            var entity = _unitOfWork.Repository<Asset>().GetById(id);
            if (entity == null)
            {
                return;
            }

            if (!entity.IsActive)
            {
                return;
            }

            SoftDeletePolicy.MarkInactive(entity);
            _unitOfWork.Repository<Asset>().Update(entity);
            _unitOfWork.SaveChanges();
            _auditWriter.Write("Assets.Delete", nameof(Asset), entity.Id.ToString(), entity.AssetTag, SoftDeletePolicy.AuditMarker);
        }

        public void RequestDisposal(AssetDisposalRequestVm model, string requestedByUserId)
        {
            RequestDisposal(model, requestedByUserId, true);
        }

        public void RequestDisposal(AssetDisposalRequestVm model, string requestedByUserId, bool allowImmediateWriteOff)
        {
            EnsureDisposalRequestInput(model, requestedByUserId);
            var asset = _unitOfWork.Repository<Asset>().GetById(model.AssetId);
            if (asset == null || !asset.IsActive)
            {
                throw new BusinessException("Asset not found.");
            }

            if (_authorizationService == null
                || !_authorizationService.HasPermission(requestedByUserId, "Assets.Dispose"))
            {
                throw new BusinessException("You do not have permission to request asset disposal.");
            }

            if (_departmentScope == null)
            {
                throw new BusinessException("Asset is outside your department scope.");
            }

            _departmentScope.EnsureCanAccessAsset(asset);

            _workflowGuard.EnsureNoBlockingWorkflow(model.AssetId);
            EnsureCanRequestDisposal(asset, model.AssetId);
            var approvalConfig = ApprovalWorkflowHelper.GetAssetProcessConfiguration(_unitOfWork, asset, ApprovalProcessCodes.Disposal);

            if (!approvalConfig.UsesApproval)
            {
                if (!allowImmediateWriteOff)
                {
                    throw new BusinessException("This company completes disposal immediately. Use the asset disposal screen.");
                }

                CompleteDisposalWithoutApproval(asset, model, requestedByUserId);
                return;
            }

            // Snapshot guard: never copy another organisation's role/person ids onto the disposal request.
            NewReferenceGuard().EnsureConfigurationInOrganization(
                asset.OrganizationId ?? (_organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId()),
                approvalConfig,
                "Assets.RequestDisposal",
                nameof(Asset),
                asset.Id.ToString());

            var disposal = new DisposalRecord
            {
                AssetId = model.AssetId,
                DisposalRequestDate = DateTime.UtcNow,
                DisposalReason = NormalizeText(model.DisposalReason),
                DisposalMethod = model.DisposalMethod,
                ApprovalStatus = ApprovalStatus.Pending,
                Notes = NormalizeText(model.Notes),
                RequestedById = requestedByUserId,
                CurrentApprovalStage = 1,
                ApprovalStageRoleIds = ApprovalWorkflowSettingsHelper.SerializeStageRoleIds(approvalConfig.StageRoleIds.Select(x => (int?)x)),
                ApprovalStageUserIds = ApprovalWorkflowSettingsHelper.SerializeStageUserIds(approvalConfig.StageUserIds),
                OriginalAssetStatus = asset.CurrentStatus,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            var oldStatus = asset.CurrentStatus;
            asset.CurrentStatus = AssetStatus.AwaitingApproval;
            asset.UpdatedAt = DateTime.UtcNow;

            _unitOfWork.Repository<DisposalRecord>().Add(disposal);
            _unitOfWork.Repository<Asset>().Update(asset);
            _unitOfWork.SaveChanges();
            NotificationHelper.AddNotification(
                _outboxWriter,
                _organizationScope,
                requestedByUserId,
                NotificationType.PendingApproval,
                "Disposal submitted",
                "Disposal request #" + disposal.Id + " for asset " + (asset.AssetTag ?? ("#" + asset.Id)) + " is pending approval.",
                "/Assets/Details/" + asset.Id);
            NotificationHelper.AddStageApproverNotification(
                _unitOfWork,
                _outboxWriter,
                _organizationScope,
                _userService,
                approvalConfig.StageRoleIds.FirstOrDefault(),
                ApprovalWorkflowHelper.GetStageUserId(approvalConfig.StageUserIds, 1),
                asset.DepartmentId,
                "Disposal approval required",
                "Disposal request #" + disposal.Id + " for asset " + (asset.AssetTag ?? ("#" + asset.Id)) + " is awaiting Stage 1 approval.",
                "/Assets/Details/" + asset.Id);
            _unitOfWork.SaveChanges();
            _auditWriter.Write("Assets.RequestDisposal", nameof(Asset), asset.Id.ToString(), oldStatus.ToString(), AssetStatus.AwaitingApproval + "|" + model.DisposalMethod);
        }

        public void ApproveDisposal(AssetDisposalApprovalVm model, string approvedByUserId, int? approverRoleId, bool isSuperAdmin)
        {
            EnsureDisposalApprovalInput(model, approvedByUserId);
            var asset = _unitOfWork.Repository<Asset>().GetById(model.AssetId);
            if (asset == null)
            {
                throw new BusinessException("Asset not found.");
            }

            if (asset.CurrentStatus != AssetStatus.AwaitingApproval)
            {
                throw new BusinessException("Asset is not in awaiting approval state for disposal.");
            }

            var pendingRequest = GetPendingDisposalRequest(model.AssetId);
            var stageRoleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(pendingRequest.ApprovalStageRoleIds);
            var stageUserIds = ApprovalWorkflowSettingsHelper.ParseStageUserIds(pendingRequest.ApprovalStageUserIds);
            var stageNumber = pendingRequest.CurrentApprovalStage <= 0 ? 1 : pendingRequest.CurrentApprovalStage;
            var expectedRoleId = ApprovalWorkflowHelper.GetStageRoleId(stageRoleIds, stageNumber, ApprovalProcessCodes.Disposal);
            var expectedUserId = ApprovalWorkflowHelper.GetStageUserId(stageUserIds, stageNumber);
            var requestDepartmentId = asset.DepartmentId;
            var isFinalStage = stageNumber >= stageRoleIds.Count;

            _approvalEngine.ExecuteStageDecision(new ApprovalStageDecisionRequest
            {
                ProcessCode = ApprovalProcessCodes.Disposal,
                ActingUserId = approvedByUserId,
                ApproverRoleId = approverRoleId,
                IsSuperAdmin = isSuperAdmin,
                RequesterUserId = pendingRequest.RequestedById,
                Notes = NormalizeText(model.Notes),
                Decision = ApprovalStatus.Approved,
                RequestEntity = pendingRequest,
                RequestEntityType = typeof(DisposalRecord),
                StageNumber = stageNumber,
                StageRoleIds = stageRoleIds,
                ExpectedRoleId = expectedRoleId,
                ExpectedUserId = expectedUserId,
                ApproverScope = StageApproverScopeResolver.ResolveFor(_unitOfWork, _userService, expectedRoleId, expectedUserId, requestDepartmentId),
                ApprovalActionEntity = new DisposalApprovalAction
                {
                    DisposalRecordId = pendingRequest.Id,
                    StageNumber = stageNumber,
                    RoleId = expectedRoleId,
                    ApproverUserId = approvedByUserId,
                    Decision = ApprovalStatus.Approved,
                    Notes = NormalizeText(model.Notes),
                    DecisionDate = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                OnApprovedFinal = outcome => FinalizeApprovedDisposalInTransaction(asset, pendingRequest, approvedByUserId, model),
                WriteNotifications = uow =>
                {
                    if (isFinalStage)
                    {
                        NotificationHelper.AddNotification(
                            _outboxWriter,
                            _organizationScope,
                            pendingRequest.RequestedById,
                            NotificationType.General,
                            "Disposal approved",
                            "Disposal request #" + pendingRequest.Id + " for asset " + (asset.AssetTag ?? ("#" + asset.Id)) + " has been fully approved.",
                            "/Assets/Details/" + asset.Id);
                    }
                    else
                    {
                        NotificationHelper.AddNotification(
                            _outboxWriter,
                            _organizationScope,
                            pendingRequest.RequestedById,
                            NotificationType.PendingApproval,
                            "Disposal stage approved",
                            "Disposal request #" + pendingRequest.Id + " moved to Stage " + pendingRequest.CurrentApprovalStage + " approval.",
                            "/Assets/Details/" + asset.Id);
                        NotificationHelper.AddStageApproverNotification(
                            uow,
                            _outboxWriter,
                            _organizationScope,
                            _userService,
                            ApprovalWorkflowHelper.GetStageRoleId(stageRoleIds, pendingRequest.CurrentApprovalStage, ApprovalProcessCodes.Disposal),
                            ApprovalWorkflowHelper.GetStageUserId(stageUserIds, pendingRequest.CurrentApprovalStage),
                            requestDepartmentId,
                            "Disposal approval stage advanced",
                            "Disposal request #" + pendingRequest.Id + " is now awaiting Stage " + pendingRequest.CurrentApprovalStage + " approval.",
                            "/Assets/Details/" + asset.Id);
                    }
                }
            });

            _auditWriter.Write(
                "Assets.ApproveDisposal",
                isFinalStage ? nameof(Asset) : nameof(DisposalRecord),
                isFinalStage ? asset.Id.ToString() : pendingRequest.Id.ToString(),
                isFinalStage ? asset.CurrentStatus.ToString() : "Stage" + stageNumber,
                isFinalStage ? "Disposed" : "Stage" + pendingRequest.CurrentApprovalStage);

            if (isFinalStage)
            {
                _webhookService.QueueDelivery(
                    "disposal.finalized",
                    "{\"assetId\":" + asset.Id + ",\"disposalRecordId\":" + pendingRequest.Id + "}");
            }
        }

        public void RejectDisposal(AssetDisposalApprovalVm model, string rejectedByUserId, int? approverRoleId, bool isSuperAdmin)
        {
            EnsureDisposalApprovalInput(model, rejectedByUserId);
            var asset = _unitOfWork.Repository<Asset>().GetById(model.AssetId);
            if (asset == null)
            {
                throw new BusinessException("Asset not found.");
            }

            var pendingRequest = GetPendingDisposalRequest(model.AssetId);
            var stageRoleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(pendingRequest.ApprovalStageRoleIds);
            var stageUserIds = ApprovalWorkflowSettingsHelper.ParseStageUserIds(pendingRequest.ApprovalStageUserIds);
            var stageNumber = pendingRequest.CurrentApprovalStage <= 0 ? 1 : pendingRequest.CurrentApprovalStage;
            var expectedRoleId = ApprovalWorkflowHelper.GetStageRoleId(stageRoleIds, stageNumber, ApprovalProcessCodes.Disposal);
            var expectedUserId = ApprovalWorkflowHelper.GetStageUserId(stageUserIds, stageNumber);
            var requestDepartmentId = asset.DepartmentId;

            _approvalEngine.ExecuteStageDecision(new ApprovalStageDecisionRequest
            {
                ProcessCode = ApprovalProcessCodes.Disposal,
                ActingUserId = rejectedByUserId,
                ApproverRoleId = approverRoleId,
                IsSuperAdmin = isSuperAdmin,
                RequesterUserId = pendingRequest.RequestedById,
                Notes = NormalizeText(model.Notes),
                Decision = ApprovalStatus.Rejected,
                RequestEntity = pendingRequest,
                RequestEntityType = typeof(DisposalRecord),
                StageNumber = stageNumber,
                StageRoleIds = stageRoleIds,
                ExpectedRoleId = expectedRoleId,
                ExpectedUserId = expectedUserId,
                ApproverScope = StageApproverScopeResolver.ResolveFor(_unitOfWork, _userService, expectedRoleId, expectedUserId, requestDepartmentId),
                ApprovalActionEntity = new DisposalApprovalAction
                {
                    DisposalRecordId = pendingRequest.Id,
                    StageNumber = stageNumber,
                    RoleId = expectedRoleId,
                    ApproverUserId = rejectedByUserId,
                    Decision = ApprovalStatus.Rejected,
                    Notes = NormalizeText(model.Notes),
                    DecisionDate = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                OnRejected = outcome =>
                {
                    ApplyApprovalNotes(pendingRequest, model.Notes);
                    asset.CurrentStatus = pendingRequest.OriginalAssetStatus;
                    asset.UpdatedAt = DateTime.UtcNow;
                    _unitOfWork.Repository<DisposalRecord>().Update(pendingRequest);
                    _unitOfWork.Repository<Asset>().Update(asset);
                },
                WriteNotifications = uow =>
                {
                    NotificationHelper.AddNotification(
                        _outboxWriter,
                        _organizationScope,
                        pendingRequest.RequestedById,
                        NotificationType.General,
                        "Disposal rejected",
                        "Disposal request #" + pendingRequest.Id + " was rejected at Stage " + stageNumber + ".",
                        "/Assets/Details/" + asset.Id);
                }
            });

            _auditWriter.Write("Assets.ApproveDisposal", nameof(DisposalRecord), pendingRequest.Id.ToString(), "PendingApproval", "Rejected");
        }

        private void CompleteDisposalWithoutApproval(Asset asset, AssetDisposalRequestVm model, string requestedByUserId)
        {
            var disposal = new DisposalRecord
            {
                AssetId = model.AssetId,
                DisposalRequestDate = DateTime.UtcNow,
                DisposalReason = NormalizeText(model.DisposalReason),
                DisposalMethod = model.DisposalMethod,
                ApprovalStatus = ApprovalStatus.Approved,
                Notes = NormalizeText(model.Notes),
                RequestedById = requestedByUserId,
                DisposalApprovedById = requestedByUserId,
                DisposalDate = DateTime.UtcNow,
                OriginalAssetStatus = asset.CurrentStatus,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            var oldStatus = asset.CurrentStatus;
            var fromDepartmentId = asset.DepartmentId;
            asset.CurrentStatus = AssetStatus.Disposed;
            asset.CurrentCustodianId = null;
            asset.UpdatedAt = DateTime.UtcNow;

            _unitOfWork.Repository<DisposalRecord>().Add(disposal);
            _unitOfWork.Repository<Asset>().Update(asset);
            AddDisposalCustodyEvent(asset, disposal, requestedByUserId, null, fromDepartmentId);
            _unitOfWork.SaveChanges();
            NotificationHelper.AddNotification(
                _outboxWriter,
                _organizationScope,
                requestedByUserId,
                NotificationType.General,
                "Disposal completed",
                "Disposal request #" + disposal.Id + " for asset " + (asset.AssetTag ?? ("#" + asset.Id)) + " was completed immediately.",
                "/Assets/Details/" + asset.Id);
            _unitOfWork.SaveChanges();
            _auditWriter.Write("Assets.RequestDisposal", nameof(Asset), asset.Id.ToString(), oldStatus.ToString(), "Disposed");
            _webhookService.QueueDelivery(
                "disposal.finalized",
                "{\"assetId\":" + asset.Id + ",\"disposalRecordId\":" + disposal.Id + "}");
        }

        private void FinalizeApprovedDisposalInTransaction(Asset asset, DisposalRecord pendingRequest, string approvedByUserId, AssetDisposalApprovalVm model)
        {
            pendingRequest.DisposalApprovedById = approvedByUserId;
            pendingRequest.DisposalDate = model.DisposalDate ?? DateTime.UtcNow;
            pendingRequest.DisposalAmount = model.DisposalAmount;
            ApplyApprovalNotes(pendingRequest, model.Notes);
            pendingRequest.UpdatedAt = DateTime.UtcNow;

            var fromUserId = asset.CurrentCustodianId;
            var fromDepartmentId = asset.DepartmentId;
            asset.CurrentStatus = AssetStatus.Disposed;
            asset.CurrentCustodianId = null;
            asset.UpdatedAt = DateTime.UtcNow;

            _unitOfWork.Repository<DisposalRecord>().Update(pendingRequest);
            _unitOfWork.Repository<Asset>().Update(asset);
            AddDisposalCustodyEvent(asset, pendingRequest, approvedByUserId, fromUserId, fromDepartmentId);
        }

        private PendingTransferApprovalVm BuildPendingTransferVm(AssetTransfer transfer, IDictionary<int, string> roleLookup, IDictionary<int, string> departmentLookup, IEnumerable<TransferApprovalAction> actions)
        {
            var stageRoleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(transfer.ApprovalStageRoleIds);
            var stageUserIds = ApprovalWorkflowSettingsHelper.ParseStageUserIds(transfer.ApprovalStageUserIds);
            var stageRoleId = transfer.CurrentApprovalStage > 0 && transfer.CurrentApprovalStage <= stageRoleIds.Count ? (int?)stageRoleIds[transfer.CurrentApprovalStage - 1] : null;
            var stageUserId = ApprovalWorkflowSettingsHelper.TryGetCurrentStageUserId(transfer.ApprovalStageUserIds, transfer.CurrentApprovalStage);

            var organizationId = _organizationScope.GetCurrentOrganizationId();
            var transferUserLookup = organizationId.HasValue
                ? BuildUserDisplayLookup(organizationId.Value, new[] { transfer.FromUserId, transfer.ToUserId, transfer.RequestedById })
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            return new PendingTransferApprovalVm
            {
                Id = transfer.Id,
                RequestedByName = ResolveUserDisplayName(transfer.RequestedById, transferUserLookup),
                RequestedDateText = KenyaTimeHelper.FormatUtc(transfer.TransferDate, KenyaTimeHelper.ShortTimestampFormat),
                FromEntity = BuildTransferEntityLabel(transfer.FromUserId, transfer.FromDepartmentId, departmentLookup, transferUserLookup),
                ToEntity = BuildTransferEntityLabel(transfer.ToUserId, transfer.ToDepartmentId, departmentLookup, transferUserLookup),
                Reason = transfer.Reason,
                CurrentApprovalStage = transfer.CurrentApprovalStage,
                CurrentStageRoleId = stageRoleId,
                CurrentStageRoleName = ApprovalWorkflowSettingsHelper.ResolveRoleName(roleLookup, stageRoleId),
                CurrentStageUserId = stageUserId,
                CurrentStageUserName = ResolveApproverDisplayName(stageUserId),
                ApprovalHistory = ApprovalWorkflowHelper.MapDecisionHistory(
                    actions.Select(x => ApprovalWorkflowHelper.ToSnapshot(
                        x.StageNumber, x.RoleId, x.ApproverUserId, x.Decision, x.Notes, x.DecisionDate)),
                    roleLookup)
            };
        }

        private PendingDisposalApprovalVm BuildPendingDisposalVm(DisposalRecord disposal, IDictionary<int, string> roleLookup, IEnumerable<DisposalApprovalAction> actions)
        {
            var stageRoleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(disposal.ApprovalStageRoleIds);
            var stageRoleId = disposal.CurrentApprovalStage > 0 && disposal.CurrentApprovalStage <= stageRoleIds.Count ? (int?)stageRoleIds[disposal.CurrentApprovalStage - 1] : null;
            var stageUserId = ApprovalWorkflowSettingsHelper.TryGetCurrentStageUserId(disposal.ApprovalStageUserIds, disposal.CurrentApprovalStage);

            return new PendingDisposalApprovalVm
            {
                DisposalRecordId = disposal.Id,
                RequestedByName = disposal.RequestedById,
                RequestedDateText = KenyaTimeHelper.FormatUtc(disposal.DisposalRequestDate, KenyaTimeHelper.ShortTimestampFormat),
                DisposalMethod = disposal.DisposalMethod.ToString(),
                DisposalReason = disposal.DisposalReason,
                Notes = disposal.Notes,
                CurrentApprovalStage = disposal.CurrentApprovalStage,
                CurrentStageRoleId = stageRoleId,
                CurrentStageRoleName = ApprovalWorkflowSettingsHelper.ResolveRoleName(roleLookup, stageRoleId),
                CurrentStageUserId = stageUserId,
                CurrentStageUserName = ResolveApproverDisplayName(stageUserId),
                ApprovalHistory = ApprovalWorkflowHelper.MapDecisionHistory(
                    actions.Select(x => ApprovalWorkflowHelper.ToSnapshot(
                        x.StageNumber, x.RoleId, x.ApproverUserId, x.Decision, x.Notes, x.DecisionDate)),
                    roleLookup)
            };
        }

        private string ResolveApproverDisplayName(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId) || _userService == null)
            {
                return userId;
            }

            var user = _userService.GetById(userId);
            if (user == null)
            {
                return userId;
            }

            var name = ((user.FirstName ?? string.Empty) + " " + (user.LastName ?? string.Empty)).Trim();
            return string.IsNullOrWhiteSpace(name) ? (user.Email ?? userId) : name;
        }

        private static void ApplyApprovalNotes(DisposalRecord pendingRequest, string notes)
        {
            pendingRequest.Notes = string.IsNullOrWhiteSpace(notes) ? pendingRequest.Notes : notes.Trim();
        }

        private void AddDisposalCustodyEvent(Asset asset, DisposalRecord pendingRequest, string approvedByUserId, string fromUserId, int? fromDepartmentId)
        {
            var disposalEvent = new AssetCustodyEvent
            {
                AssetId = asset.Id,
                ActionType = CustodyActionType.Disposed,
                ActionDate = pendingRequest.DisposalDate ?? DateTime.UtcNow,
                FromUserId = fromUserId,
                FromDepartmentId = fromDepartmentId,
                Reason = pendingRequest.DisposalReason,
                ApprovedById = approvedByUserId,
                Notes = pendingRequest.Notes,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };
            _unitOfWork.Repository<AssetCustodyEvent>().Add(disposalEvent);
            AssetMovementRecorder.FromCustodyEvent(_unitOfWork, asset, disposalEvent, AssetMovementType.Other, approvedByUserId, null, "disposal:" + pendingRequest.Id);
        }

        private void EnsureDisposalRequestInput(AssetDisposalRequestVm model, string requestedByUserId)
        {
            if (model == null)
            {
                throw new BusinessException("Disposal request payload is required.");
            }

            if (string.IsNullOrWhiteSpace(requestedByUserId))
            {
                throw new BusinessException("Current user is required for disposal request.");
            }

            if (string.IsNullOrWhiteSpace(model.DisposalReason))
            {
                throw new BusinessException("Disposal reason is required.");
            }
        }

        private void EnsureDisposalApprovalInput(AssetDisposalApprovalVm model, string approvedByUserId)
        {
            if (model == null)
            {
                throw new BusinessException("Disposal approval payload is required.");
            }

            if (string.IsNullOrWhiteSpace(approvedByUserId))
            {
                throw new BusinessException("Approver user is required.");
            }
        }

        private void EnsureAssetCreateAuthorized()
        {
            var actorUserId = _currentUser == null ? null : _currentUser.UserId;
            if (_authorizationService == null
                || string.IsNullOrWhiteSpace(actorUserId)
                || !_authorizationService.HasPermission(actorUserId, "Assets.Create"))
            {
                throw new BusinessException("You do not have permission to create assets.");
            }
        }

        private void EnsureCanRequestDisposal(Asset asset, int assetId)
        {
            if (asset.CurrentStatus == AssetStatus.Disposed || asset.CurrentStatus == AssetStatus.Retired)
            {
                throw new BusinessException("Disposed or retired assets cannot be submitted for disposal.");
            }

            var hasPendingDisposal = _unitOfWork.Repository<DisposalRecord>()
                .Find(x => x.AssetId == assetId && x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .Any();
            if (hasPendingDisposal)
            {
                throw new BusinessException("A pending disposal request already exists for this asset.");
            }

            if (asset.CurrentStatus == AssetStatus.AwaitingApproval)
            {
                throw new BusinessException("This asset has another approval workflow in progress. Resolve that request before submitting disposal.");
            }
        }

        private DisposalRecord GetPendingDisposalRequest(int assetId)
        {
            var pendingRequest = _unitOfWork.Repository<DisposalRecord>()
                .Find(x => x.AssetId == assetId && x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.DisposalRequestDate)
                .FirstOrDefault();
            if (pendingRequest == null)
            {
                throw new BusinessException("No pending disposal request found for this asset.");
            }

            return pendingRequest;
        }

        private string ResolveAssetTagForCreate(AssetCreateVm model)
        {
            if (!string.IsNullOrWhiteSpace(model.AssetTag))
            {
                return model.AssetTag;
            }

            // rel1013a: structured PREFIX-NNN tag (room/sub-department/department override, tenant prefix, or derived default).
            var tagOrganizationId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            if (tagOrganizationId.HasValue)
            {
                var history = _tagRenameStore == null
                    ? null
                    : _tagRenameStore.GetLatestAppliedRoomPrefixes(tagOrganizationId.Value);
                var structured = AssetTagPrefixGenerator.TryGenerate(_unitOfWork, _tagSequenceStore, tagOrganizationId.Value, NormalizeOptionalId(model.DepartmentId), null, history);
                if (structured != null)
                {
                    return structured;
                }
            }

            // Random 10-char tag (32^10 space); check only the candidate instead of reading every
            // tagged asset of the organisation (SELECT * FROM Asset) on each Create.
            var repository = _unitOfWork.Repository<Asset>();
            var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var candidate = AssetTagHelper.GenerateUniqueRandomTag(null, tried);
                tried.Add(candidate);
                var taken = candidate;
                // Tag-to-register phase 1: deleted / retired tags are never reused, so count every asset, active or not.
                if (repository.Count(x => x.AssetTag == taken) == 0)
                {
                    return candidate;
                }
            }

            throw new BusinessException("Unable to generate a unique asset tag. Enter one manually.");
        }

        private void ApplyCalculatedDepreciation(Asset entity)
        {
            if (entity == null)
            {
                return;
            }

            var assetType = _unitOfWork.Repository<AssetType>().GetById(entity.AssetTypeId);
            var category = _unitOfWork.Repository<AssetCategory>().GetById(entity.CategoryId);
            var settings = DepreciationSettingsResolver.Resolve(entity, assetType, category);
            DepreciationCalculator.ApplyToAsset(entity, settings, DateTime.UtcNow);
        }

        private void ValidateUniqueness(string assetTag, string serialNumber, int? ignoreId)
        {
            EnsureAssetTagAvailable(assetTag, ignoreId);

            if (!string.IsNullOrWhiteSpace(serialNumber))
            {
                var organizationId = _organizationScope.GetCurrentOrganizationId();
                if (!organizationId.HasValue)
                {
                    throw new BusinessException("Organization context is required.");
                }

                if (_operationsQueryRepository.ExistsActiveSerialNumber(
                    organizationId.Value,
                    serialNumber.Trim(),
                    ignoreId))
                {
                    throw new BusinessException("Serial number '" + serialNumber.Trim() + "' already exists.");
                }
            }
        }

        /// <summary>
        /// 2026-11-13 (tag-to-register phase 1): the shared tag check (AssetTagReuseRules). Looks at ALL assets of the company
        /// with this tag, active or not (deleted, Retired and Disposed tags are never reused), then at active rename aliases.
        /// The holder's name is shown only when the current user may see that asset.
        /// </summary>
        public AssetTagReuseRules.Result CheckAssetTag(string assetTag, int? ignoreAssetId)
        {
            return CheckAssetTag(assetTag, ignoreAssetId, null);
        }

        /// <param name="pending">An entity this save tried to insert (never counts as the holder of its own tag).</param>
        private AssetTagReuseRules.Result CheckAssetTag(string assetTag, int? ignoreAssetId, Asset pending)
        {
            if (string.IsNullOrWhiteSpace(assetTag))
            {
                return new AssetTagReuseRules.Result { Outcome = AssetTagReuseRules.Outcome.Available };
            }

            var tag = assetTag.Trim().ToUpperInvariant();
            var organizationId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            var query = _unitOfWork.Repository<Asset>().Query().Where(x => x.AssetTag == tag);
            if (organizationId.HasValue)
            {
                var org = organizationId.Value;
                query = query.Where(x => x.OrganizationId == org);
            }

            var holders = query.ToList()
                .Where(x => pending == null || (!ReferenceEquals(x, pending) && (pending.Id <= 0 || x.Id != pending.Id)))
                .ToList();
            var aliasExists = _tagRenameStore != null && organizationId.HasValue && _tagRenameStore.AliasExists(organizationId.Value, tag);
            return AssetTagReuseRules.Check(tag, ignoreAssetId, holders, aliasExists, CanCurrentUserSeeAsset);
        }

        private void EnsureAssetTagAvailable(string assetTag, int? ignoreAssetId)
        {
            var result = CheckAssetTag(assetTag, ignoreAssetId);
            if (!result.IsAvailable)
            {
                throw new BusinessException(result.Message);
            }
        }

        private bool CanCurrentUserSeeAsset(Asset asset)
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (asset == null || string.IsNullOrWhiteSpace(userId)
                || _authorizationService == null || !_authorizationService.HasPermission(userId, "Assets.View"))
            {
                return false;
            }

            if (_departmentScope == null)
            {
                return true;
            }

            try
            {
                _departmentScope.EnsureCanAccessAsset(asset);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Saves, turning a duplicate-key error on the asset tag index into the same message as the check (never SQL text).</summary>
        private void SaveChangesTranslatingTagClash(Asset entity, int? ignoreAssetId)
        {
            var assetTag = entity == null ? null : entity.AssetTag;
            var pending = ignoreAssetId.HasValue ? null : entity;
            try
            {
                _unitOfWork.SaveChanges();
            }
            catch (Exception ex) when (AssetTagReuseRules.IsAssetTagUniqueViolation(ex))
            {
                string message;
                try
                {
                    var result = CheckAssetTag(assetTag, ignoreAssetId, pending);
                    message = result.IsAvailable ? AssetTagReuseRules.UnknownHolderMessage(assetTag) : result.Message;
                }
                catch (Exception)
                {
                    message = AssetTagReuseRules.UnknownHolderMessage(assetTag);
                }

                throw new BusinessException(message);
            }
        }

        public static string NormalizeAssetTag(string assetTag)
        {
            if (string.IsNullOrWhiteSpace(assetTag))
            {
                throw new BusinessException("Asset tag is required.");
            }

            return assetTag.Trim().ToUpperInvariant();
        }

        private static string BuildStatusGuidance(AssetStatus status)
        {
            switch (status)
            {
                case AssetStatus.Assigned:
                    return "This asset is assigned. Use transfer to move custody; return before disposal.";
                case AssetStatus.InStore:
                    return "Asset is in store and available for assignment.";
                case AssetStatus.AwaitingApproval:
                    return "A workflow is awaiting approval. Resolve pending transfer or disposal before other actions.";
                case AssetStatus.Disposed:
                case AssetStatus.Retired:
                    return "This asset is closed. No assignment, transfer, or disposal actions are allowed.";
                case AssetStatus.UnderMaintenance:
                    return "Asset is under maintenance. Complete maintenance before reassignment when possible.";
                case AssetStatus.Lost:
                case AssetStatus.Stolen:
                    return "This asset is reported lost or stolen. Custody changes are blocked until it is recovered or written off.";
                case AssetStatus.Damaged:
                    return "This asset is marked damaged. Resolve the incident before assigning or transferring custody.";
                case AssetStatus.Returned:
                    return "Asset has been returned to store and is available for assignment.";
                default:
                    return "Review custody history before initiating assignment or transfer.";
            }
        }

        private IDictionary<string, string> BuildUserDisplayLookup(int organizationId, IEnumerable<string> userIds)
        {
            var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (userIds == null || _referenceDataCache == null)
            {
                return lookup;
            }

            var ids = userIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (ids.Count == 0)
            {
                return lookup;
            }

            var users = _referenceDataCache.GetUsersByIds(organizationId, ids) ?? new List<UserVm>();
            foreach (var user in users)
            {
                if (user == null || string.IsNullOrWhiteSpace(user.Id))
                {
                    continue;
                }

                lookup[user.Id] = FormatUserDisplayName(user, user.Id);
            }

            return lookup;
        }

        private static string FormatUserDisplayName(UserVm user, string fallbackId)
        {
            if (user == null)
            {
                return fallbackId;
            }

            var name = ((user.FirstName ?? string.Empty) + " " + (user.LastName ?? string.Empty)).Trim();
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }

            return string.IsNullOrWhiteSpace(user.Email) ? fallbackId : user.Email;
        }

        private static string ResolveUserDisplayName(string userId, IDictionary<string, string> userLookup)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            string label;
            if (userLookup != null && userLookup.TryGetValue(userId, out label) && !string.IsNullOrWhiteSpace(label))
            {
                return label;
            }

            return userId;
        }

        private static string BuildTransferEntityLabel(string userId, int? departmentId, IDictionary<int, string> departmentLookup)
        {
            return BuildTransferEntityLabel(userId, departmentId, departmentLookup, null);
        }

        private static string BuildTransferEntityLabel(string userId, int? departmentId, IDictionary<int, string> departmentLookup, IDictionary<string, string> userLookup)
        {
            if (!string.IsNullOrWhiteSpace(userId))
            {
                return ResolveUserDisplayName(userId, userLookup);
            }

            if (departmentId.HasValue && departmentLookup != null && departmentLookup.ContainsKey(departmentId.Value))
            {
                return departmentLookup[departmentId.Value];
            }

            return null;
        }

        private void ApplySubType(Asset entity, AssetCreateVm model)
        {
            ApplySubType(entity, model, false);
        }

        private void ApplySubType(Asset entity, AssetCreateVm model, bool allowBlankSubTypeWhenTypeHasNone)
        {
            if (entity == null || model == null)
            {
                return;
            }

            if (!model.AssetSubTypeId.HasValue || model.AssetSubTypeId.Value <= 0)
            {
                // Service-internal only (CreateReceived): a type with no active sub-types has nothing to choose from.
                if (allowBlankSubTypeWhenTypeHasNone
                    && !_unitOfWork.Repository<AssetSubType>().Find(x => x.AssetTypeId == model.AssetTypeId && x.IsActive).Any())
                {
                    entity.AssetSubTypeId = null;
                    if (!string.IsNullOrWhiteSpace(model.Brand))
                    {
                        entity.Brand = model.Brand.Trim();
                    }
                    if (!string.IsNullOrWhiteSpace(model.Model))
                    {
                        entity.Model = model.Model.Trim();
                    }
                    return;
                }

                throw new BusinessException("Choose an asset sub-type in classification before saving.");
            }

            var assigned = _assetSubTypeService.GetById(model.AssetSubTypeId.Value);
            if (assigned == null)
            {
                throw new BusinessException("Selected asset sub-type was not found.");
            }

            if (assigned.AssetTypeId != model.AssetTypeId)
            {
                throw new BusinessException("Selected sub-type does not match the chosen asset type.");
            }

            var resolver = new AssetSubTypeResolver(_assetSubTypeService);
            resolver.ApplyToAsset(entity, assigned);
        }

        private static string NormalizeText(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private OrgReferenceValidator NewReferenceGuard()
        {
            return new OrgReferenceValidator(_unitOfWork, _auditWriter, _referenceDataCache, _userService);
        }

        /// <summary>Serializes posted stages after the same-org check (foreign stages are dropped and logged).</summary>
        private void ApplyGuardedApprovalStages(
            Asset entity,
            IList<ApprovalProcessSettingsVm> processes,
            int? organizationId,
            OrgReferenceValidator referenceGuard,
            string context)
        {
            if (!organizationId.HasValue)
            {
                // No organisation context (should not happen for tenant writes): store nothing we cannot verify.
                AssetApprovalSettingsHelper.ApplyToAsset(entity, processes, id => false, id => false);
                return;
            }

            var org = organizationId.Value;
            var dropped = AssetApprovalSettingsHelper.ApplyToAsset(
                entity,
                processes,
                id => referenceGuard.RoleInOrganization(org, id),
                id => referenceGuard.UserInOrganization(org, id));
            foreach (var item in dropped)
            {
                referenceGuard.Report(org, context, nameof(Asset), entity.Id > 0 ? entity.Id.ToString() : null, item.Key + " stages", item.Value.DescribeDrops(), false);
            }
        }

        /// <summary>
        /// Edit: keeps stored stages of a process that does not require approval, minus any role/person that is
        /// not in the asset's organisation (dropped, audit-logged, and listed in <see cref="AssetEditVm.ReferenceGuardNotices"/>).
        /// Clean stored values are written back byte-for-byte so an unchanged save stays a no-op on these columns.
        /// </summary>
        private void RestoreStoredStages(
            Asset entity,
            int? organizationId,
            OrgReferenceValidator referenceGuard,
            string storedRoleIds,
            string storedUserIds,
            string column,
            string processLabel,
            AssetEditVm model,
            Action<string, string> write)
        {
            if (!organizationId.HasValue || string.IsNullOrWhiteSpace(storedRoleIds))
            {
                write(storedRoleIds, storedUserIds);
                return;
            }

            var checkedStages = referenceGuard.GuardStoredStages(
                organizationId.Value,
                storedRoleIds,
                storedUserIds,
                column,
                "Assets.Edit",
                nameof(Asset),
                entity.Id.ToString());
            if (!checkedStages.HasDrops)
            {
                write(storedRoleIds, storedUserIds);
                return;
            }

            write(
                string.IsNullOrEmpty(checkedStages.RoleCsv) ? null : checkedStages.RoleCsv,
                string.IsNullOrEmpty(checkedStages.UserCsv) ? null : checkedStages.UserCsv);
            if (model != null)
            {
                model.ReferenceGuardNotices.Add(
                    processLabel + " approval stages: removed " + checkedStages.DescribeDrops()
                    + " that belonged to another company. Review the approval stages for this asset.");
            }
        }

        private static string NormalizeId(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static int? NormalizeOptionalId(int? value)
        {
            return value.HasValue && value.Value > 0 ? value : null;
        }

        private static bool MatchesOptionalId(int? actual, int? expected)
        {
            var normalizedActual = NormalizeOptionalId(actual);
            var normalizedExpected = NormalizeOptionalId(expected);
            if (!normalizedExpected.HasValue)
            {
                return !normalizedActual.HasValue;
            }

            return normalizedActual.HasValue && normalizedActual.Value == normalizedExpected.Value;
        }

        private IList<Asset> ResolveAcquisitionCostTargets(
            int sourceAssetId,
            string scope,
            AssetFilterVm filter,
            bool includeSource)
        {
            if (!AcquisitionCostApplyScopes.IsValid(scope)
                && !string.Equals(scope, AcquisitionCostApplyScopes.Individual, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException("Unsupported acquisition cost apply scope.");
            }

            if (string.Equals(scope, AcquisitionCostApplyScopes.Individual, StringComparison.OrdinalIgnoreCase))
            {
                return new List<Asset>();
            }

            Asset source = null;
            if (sourceAssetId > 0)
            {
                source = _unitOfWork.Repository<Asset>().GetById(sourceAssetId);
                if (source == null || !source.IsActive)
                {
                    throw new BusinessException("Source asset was not found.");
                }

                _departmentScope.EnsureCanAccessAsset(source);
            }

            // Query() (not GetAll()): the Where clauses below run as one SQL WHERE instead of filtering
            // every asset of the organisation in memory.
            var query = _unitOfWork.Repository<Asset>().Query()
                .Where(x => x.IsActive && x.CurrentStatus != AssetStatus.Disposed);

            if (sourceAssetId > 0 && !includeSource)
            {
                query = query.Where(x => x.Id != sourceAssetId);
            }

            if (string.Equals(scope, AcquisitionCostApplyScopes.SameSubType, StringComparison.OrdinalIgnoreCase))
            {
                var subTypeId = source != null ? source.AssetSubTypeId : filter == null ? null : filter.AssetSubTypeId;
                if (!subTypeId.HasValue)
                {
                    throw new BusinessException("Assign a sub-type before applying price to matching units.");
                }

                query = query.Where(x => x.AssetSubTypeId == subTypeId);
            }
            else if (string.Equals(scope, AcquisitionCostApplyScopes.FilteredGroup, StringComparison.OrdinalIgnoreCase))
            {
                if (!HasPriceApplyFilter(filter))
                {
                    throw new BusinessException("Select at least one filter when applying price to a custom group.");
                }

                if (filter.CategoryId.HasValue)
                {
                    query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
                }

                if (filter.AssetTypeId.HasValue)
                {
                    query = query.Where(x => x.AssetTypeId == filter.AssetTypeId.Value);
                }

                if (filter.AssetSubTypeId.HasValue)
                {
                    query = query.Where(x => x.AssetSubTypeId == filter.AssetSubTypeId.Value);
                }

                if (filter.DepartmentId.HasValue)
                {
                    query = query.Where(x => x.DepartmentId == filter.DepartmentId.Value);
                }

                if (filter.Status.HasValue)
                {
                    query = query.Where(x => x.CurrentStatus == filter.Status.Value);
                }
            }
            else
            {
                return new List<Asset>();
            }

            return query.OrderBy(x => x.AssetTag).ToList();
        }

        private static bool HasPriceApplyFilter(AssetFilterVm filter)
        {
            if (filter == null)
            {
                return false;
            }

            return filter.CategoryId.HasValue
                || filter.AssetTypeId.HasValue
                || filter.AssetSubTypeId.HasValue
                || filter.DepartmentId.HasValue
                || filter.Status.HasValue;
        }

        private void ApplyAcquisitionCostToAsset(Asset asset, decimal acquisitionCost)
        {
            asset.AcquisitionCost = acquisitionCost;
            asset.UpdatedAt = DateTime.UtcNow;
            ApplyCalculatedDepreciation(asset);
            _unitOfWork.Repository<Asset>().Update(asset);
        }

        private bool IsCurrentUserCustodian(Asset asset)
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            return asset != null
                && asset.IsActive
                && !string.IsNullOrWhiteSpace(userId)
                && !string.IsNullOrWhiteSpace(asset.CurrentCustodianId)
                && string.Equals(asset.CurrentCustodianId, userId, StringComparison.OrdinalIgnoreCase);
        }

        private bool CanViewAssetForPendingTransferApproval(Asset asset)
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            return ApprovalWorkflowHelper.CanAccessAssetForPendingApproval(
                _unitOfWork,
                _userService,
                userId,
                asset,
                _departmentScope.BypassesDepartmentScope);
        }

        private bool CanViewAssetForRequisitionApproval(Asset asset)
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            return ApprovalWorkflowHelper.CanViewAssetTaggedOnRequisitionApproval(_unitOfWork, _userService, userId, asset);
        }

        private void EnsureRelocateScope(Asset asset, Department targetDepartment, string actorUserId)
        {
            var canRelocateAcrossDepartments = _departmentScope.BypassesDepartmentScope
                || _authorizationService.HasPermission(actorUserId, "Assets.Transfer");

            if (canRelocateAcrossDepartments)
            {
                return;
            }

            _departmentScope.EnsureCanAccessAsset(asset);
            _departmentScope.EnsureCanAccessDepartment(targetDepartment);
        }

        /// <summary>
        /// Edit may change the department only for unassigned assets, and only to an active department.
        /// An Assigned asset (person or department pool) must move through Transfer so the custodian and the
        /// department never disagree.
        /// </summary>
        private void EnsureEditDepartmentChangeAllowed(Asset entity, int? newDepartmentId)
        {
            if (entity.CurrentStatus == AssetStatus.Assigned || !string.IsNullOrWhiteSpace(entity.CurrentCustodianId))
            {
                throw new BusinessException(string.IsNullOrWhiteSpace(entity.CurrentCustodianId)
                    ? "This asset is assigned to a department pool, so its department can't be changed here. Use Transfer to move it to another department."
                    : "This asset is assigned to a custodian, so its department can't be changed here. Use Transfer to move it to another department or person.");
            }

            if (newDepartmentId.HasValue)
            {
                var target = _unitOfWork.Repository<Department>().GetById(newDepartmentId.Value);
                if (target == null || !target.IsActive)
                {
                    throw new BusinessException("The selected department is inactive or no longer exists. Choose an active department.");
                }
            }

            // Asset move rules: room to room, room to class (2026-10-29), class to room, class to class (2026-10-27), room to sub-department, sub-department to room, Administration (top-level, directly) to room.
            var oldDepartmentId = NormalizeOptionalId(entity.DepartmentId);
            if (oldDepartmentId.HasValue)
            {
                if (!newDepartmentId.HasValue)
                {
                    throw new BusinessException(AssetMoveRules.RefusedMessage);
                }

                var from = _unitOfWork.Repository<Department>().GetById(oldDepartmentId.Value);
                var to = _unitOfWork.Repository<Department>().GetById(newDepartmentId.Value);
                AssetMoveRules.Ensure(from == null ? (DepartmentKind?)null : from.DepartmentKind, AssetMoveRules.IsAdministrationRoot(from), to.DepartmentKind);
            }
        }

        private string DescribeDepartmentForAudit(int? departmentId)
        {
            if (!departmentId.HasValue)
            {
                return "department=(company custody)";
            }

            var department = _unitOfWork.Repository<Department>().GetById(departmentId.Value);
            return "departmentId=" + departmentId.Value + ";department=" + (department == null ? "#" + departmentId.Value : department.Name);
        }

        private static void EnsureRelocatableAssetState(Asset asset, string plural)
        {
            if (AssetCustodyRules.BlocksCustodyChange(asset.CurrentStatus))
            {
                throw new BusinessException("This asset cannot be moved between " + plural + " in its current status.");
            }

            // Assigned (including department pool with null CurrentCustodianId): Move is not allowed.
            // Transfer FROM department pool TO a person is the supported next step.
            if (asset.CurrentStatus == AssetStatus.Assigned)
            {
                if (string.IsNullOrWhiteSpace(asset.CurrentCustodianId))
                {
                    throw new BusinessException("This asset is in the department pool. Transfer it to a person before moving between " + plural + ", or return it to store first.");
                }

                throw new BusinessException("This asset is assigned to a custodian. Use Transfer to move custody first.");
            }

            if (!string.IsNullOrWhiteSpace(asset.CurrentCustodianId))
            {
                throw new BusinessException("This asset is assigned to a custodian. Use Transfer to move custody first.");
            }

            if (asset.CurrentStatus != AssetStatus.InStore
                && asset.CurrentStatus != AssetStatus.Received
                && asset.CurrentStatus != AssetStatus.Returned)
            {
                throw new BusinessException("Only in-store assets without a custodian can be moved between " + plural + ".");
            }
        }

    }
}
