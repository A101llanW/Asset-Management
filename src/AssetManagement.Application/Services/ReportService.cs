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
    public partial class ReportService : IReportService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IMetricsService _metricsService;
        private readonly IDashboardQueryService _dashboardQueryService;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAssetQueryService _assetQueryService;
        private readonly IAuthorizationService _authorizationService;
        private readonly ICurrentUserContext _currentUser;
        private readonly IAssetSubTypeLinkService _linkService;

        public ReportService(
            IUnitOfWork unitOfWork,
            IDepartmentScopeService departmentScope,
            IMetricsService metricsService,
            IDashboardQueryService dashboardQueryService,
            IOrganizationScopeService organizationScope,
            IAssetQueryService assetQueryService,
            IAuthorizationService authorizationService = null,
            ICurrentUserContext currentUser = null,
            IAssetSubTypeLinkService linkService = null)
        {
            _linkService = linkService;
            _authorizationService = authorizationService;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _departmentScope = departmentScope;
            _metricsService = metricsService;
            _dashboardQueryService = dashboardQueryService;
            _organizationScope = organizationScope;
            _assetQueryService = assetQueryService;
        }

        private bool CanCurrentUserApprovePurchases()
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            return !string.IsNullOrWhiteSpace(userId)
                && _authorizationService != null
                && _authorizationService.HasPermission(userId, "Purchases.Approve");
        }

        public DashboardVm GetDashboard()
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                throw new InvalidOperationException("Organization context is required for dashboard queries.");
            }

            // Depreciation is month-granular; refreshing every asset row on every dashboard hit
            // read the whole org (SELECT *) each time. Throttled per org (see DepreciationCalculator).
            DepreciationCalculator.RefreshOrganizationIfStale(
                _unitOfWork,
                organizationId.Value,
                DateTime.UtcNow,
                DepreciationCalculator.DashboardRefreshInterval);

            var bypassDepartmentScope = _departmentScope.BypassesDepartmentScope;
            int? departmentId = null;
            var denyDepartmentScope = false;
            if (!bypassDepartmentScope)
            {
                departmentId = _departmentScope.ScopedDepartmentId;
                denyDepartmentScope = !departmentId.HasValue;
            }

            var kpis = _dashboardQueryService.GetKpis(
                organizationId.Value,
                departmentId,
                bypassDepartmentScope,
                denyDepartmentScope);
            var warrantyThresholdDays = _metricsService.GetWarrantyThresholdDays();
            var insuranceThresholdDays = _metricsService.GetInsuranceThresholdDays();
            var nowUtc = DateTime.UtcNow;
            var expiryCounts = _dashboardQueryService.GetExpiryCounts(
                organizationId.Value,
                departmentId,
                bypassDepartmentScope,
                denyDepartmentScope,
                !bypassDepartmentScope && _departmentScope.IncludesClassDepartmentAssets,
                nowUtc.AddDays(warrantyThresholdDays),
                nowUtc.AddDays(insuranceThresholdDays)) ?? new DashboardExpiryCountsDto();
            var activeCount = kpis.TotalAssets;
            var lostDamageCount = kpis.LostDamagedStolenAssets;
            var depreciationToDatePercent = kpis.TotalAcquisitionValue <= 0m
                ? 0m
                : Math.Round(kpis.TotalAccumulatedDepreciation * 100m / kpis.TotalAcquisitionValue, 1);

            return new DashboardVm
            {
                TotalAssets = activeCount,
                AssignedAssets = kpis.AssignedAssets,
                UnassignedAssets = kpis.UnassignedAssets,
                MaintenanceAndDamagedAssets = kpis.MaintenanceAndDamagedAssets,
                LostAssets = kpis.LostAssets,
                LostDamagedStolenAssets = lostDamageCount,
                TotalAcquisitionValue = kpis.TotalAcquisitionValue,
                TotalCurrentBookValue = kpis.TotalCurrentBookValue,
                TotalAccumulatedDepreciation = kpis.TotalAccumulatedDepreciation,
                AverageAnnualDepreciationRatePercent = Math.Round(kpis.AverageAnnualDepreciationRatePercent, 1),
                DepreciationToDatePercent = depreciationToDatePercent,
                ExpiringWarrantyCount = expiryCounts.ExpiringWarrantyCount,
                ExpiringInsuranceCount = expiryCounts.ExpiringInsuranceCount,
                AssignmentsPerMonth = kpis.AssignmentsPerMonth,
                ApprovalBacklogCount = _metricsService.CountPendingApprovals(PendingApprovalCountMode.UserInboxTotal),
                TopDepartmentValues = kpis.TopDepartmentValues,
                LossDamageRatePercent = activeCount == 0 ? 0m : Math.Round((decimal)lostDamageCount * 100m / activeCount, 1),
                TotalCostOfOwnership = kpis.TotalCostOfOwnership,
                WarrantyThresholdDays = warrantyThresholdDays,
                InsuranceThresholdDays = insuranceThresholdDays,
                IsDepartmentScoped = !_departmentScope.BypassesDepartmentScope && _departmentScope.ScopedDepartmentId.HasValue
            };
        }

        public ReportsHubVm GetReportsHub()
        {
            var now = DateTime.UtcNow;
            var custodyFrom = now.AddMonths(-3).Date;
            var departments = _departmentScope.ApplyDepartmentScope(_unitOfWork.Repository<Department>().Query())
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new ReportLookupVm { Id = x.Id, Name = x.Name })
                .ToList();
            var categories = _unitOfWork.Repository<AssetCategory>().GetAll()
                .OrderBy(x => x.Name)
                .Select(x => new ReportLookupVm { Id = x.Id, Name = x.Name })
                .ToList();

            return new ReportsHubVm
            {
                Dashboard = GetDashboard(),
                AssetRegisterCount = _metricsService.CountAssets(null),
                CustodyMovementCount = CountCustodyMovementsForHub(custodyFrom, now.Date),
                DepartmentCount = _metricsService.CountDepartments(true),
                PendingApprovalCount = _metricsService.CountPendingApprovals(PendingApprovalCountMode.GlobalPending),
                ReportDefinitions = BuildReportDefinitions(),
                Departments = departments,
                Categories = categories,
                Sections = BuildSectionLookups()
            };
        }

        /// <summary>Migration 116: the company's active sections and sub-groups for the report Section filter (empty = hidden).</summary>
        private IList<ReportLookupVm> BuildSectionLookups()
        {
            var catalog = OrganizationSectionService.LoadCatalog(_unitOfWork);
            return catalog.Ordered(true).Select(x => new ReportLookupVm { Id = x.Id, Name = catalog.Label(x.Id) }).ToList();
        }

        private int CountCustodyMovementsForHub(DateTime fromDate, DateTime toDate)
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                return _metricsService.CountCustodyMovements(fromDate, toDate);
            }

            var bypassDepartmentScope = _departmentScope.BypassesDepartmentScope;
            int? departmentId = null;
            var denyDepartmentScope = false;
            if (!bypassDepartmentScope)
            {
                departmentId = _departmentScope.ScopedDepartmentId;
                denyDepartmentScope = !departmentId.HasValue;
            }

            return _dashboardQueryService.CountCustodyMovements(
                organizationId.Value,
                departmentId,
                bypassDepartmentScope,
                denyDepartmentScope,
                !bypassDepartmentScope && _departmentScope.IncludesClassDepartmentAssets,
                fromDate,
                toDate);
        }

        private static IList<ReportDefinitionVm> BuildReportDefinitions()
        {
            return new List<ReportDefinitionVm>
            {
                new ReportDefinitionVm
                {
                    Key = "asset-register",
                    Title = "Asset Register",
                    Description = "Full inventory with category, department, custodian, and acquisition details.",
                    Section = "Asset & custody",
                    ThemeColor = "#0d6efd",
                    SupportsDepartmentFilter = true,
                    SupportsDateRange = true,
                    SupportsCategoryFilter = true,
                    SupportsStatusFilter = true,
                    DefaultPeriodPreset = "this-month"
                },
                new ReportDefinitionVm
                {
                    Key = "custody-movement",
                    Title = "Custody Movement",
                    Description = "Transfers and assignments. Ideal for weekly department custody reviews.",
                    Section = "Asset & custody",
                    ThemeColor = "#198754",
                    SupportsDepartmentFilter = true,
                    SupportsDateRange = true,
                    DefaultPeriodPreset = "this-week"
                },
                new ReportDefinitionVm
                {
                    Key = "department-summary",
                    Title = "Department Summary",
                    Description = "Roll-up of active assets and acquisition totals by department.",
                    Section = "Asset & custody",
                    ThemeColor = "#6f42c1",
                    SupportsDepartmentFilter = true,
                    DefaultPeriodPreset = string.Empty
                },
                new ReportDefinitionVm
                {
                    Key = "general-ledger",
                    Title = "General Ledger Extract",
                    Description = "Capitalization postings for finance integration.",
                    Section = "Financial",
                    ThemeColor = "#20c997",
                    SupportsDepartmentFilter = true,
                    SupportsDateRange = true,
                    DefaultPeriodPreset = "this-year"
                },
                new ReportDefinitionVm
                {
                    Key = "asset-depreciation",
                    Title = "Asset Depreciation",
                    Description = "Depreciation expense and book values for assets across a custom period. Compare opening and closing positions.",
                    Section = "Financial",
                    ThemeColor = "#0dcaf0",
                    SupportsDepartmentFilter = true,
                    SupportsCategoryFilter = true,
                    SupportsStatusFilter = true,
                    SupportsDateRange = true,
                    DefaultPeriodPreset = "this-year",
                    RequiredPermission = "Depreciation.View"
                },
                new ReportDefinitionVm
                {
                    Key = "pending-approvals",
                    Title = "Pending Approvals Aging",
                    Description = "Open workflow items with aging bands for operational follow-up.",
                    Section = "Workflow",
                    ThemeColor = "#fd7e14",
                    SupportsDepartmentFilter = true,
                    SupportsDateRange = true,
                    DefaultPeriodPreset = "last-3-months"
                },
                new ReportDefinitionVm
                {
                    Key = "warranty-expiry",
                    Title = "Warranty Expiry",
                    Description = "Assets with warranties expiring in the selected window. Plan renewals before coverage lapses.",
                    Section = "Risk & compliance",
                    ThemeColor = "#dc3545",
                    SupportsDepartmentFilter = true,
                    SupportsDateRange = true,
                    UsesForwardPeriods = true,
                    DefaultPeriodPreset = "next-90-days"
                },
                new ReportDefinitionVm
                {
                    Key = "insurance-coverage",
                    Title = "Insurance Coverage",
                    Description = "Policies approaching renewal with insured values and eligibility flags.",
                    Section = "Risk & compliance",
                    ThemeColor = "#6610f2",
                    SupportsDepartmentFilter = true,
                    SupportsDateRange = true,
                    UsesForwardPeriods = true,
                    DefaultPeriodPreset = "next-90-days"
                },
                new ReportDefinitionVm
                {
                    Key = LinkedItemsReportKey,
                    Title = "Item Counts by Section",
                    Description = "Units per sub-type in each of your sections. Linked items are counted together (untick to list each sub-type).",
                    Section = "Asset & custody",
                    ThemeColor = "#0b7285",
                    SupportsDepartmentFilter = true,
                    SupportsCategoryFilter = true,
                    SupportsStatusFilter = true,
                    SupportsLinkedItems = true,
                    DefaultPeriodPreset = string.Empty
                }
            };
        }

        public byte[] ExportAssetRegisterCsv()
        {
            var rows = new List<string[]>
            {
                new[]
                {
                    "AssetTag", "AssetName", "Status", "Category", "Department", ReportSectionColumn.Header, "Custodian",
                    "AcquisitionCost", "PurchaseDate", "SerialNumber"
                }
            };
            var sections = ReportSectionColumn.LoadSections(_unitOfWork.Repository<Department>().GetAll(), OrganizationSectionService.LoadCatalog(_unitOfWork));

            var exportResult = _assetQueryService.StreamExport(new AssetFilterVm(), "tag", "asc", asset =>
            {
                rows.Add(new[]
                {
                    asset.AssetTag,
                    asset.AssetName,
                    asset.CurrentStatus.ToString(),
                    asset.CategoryName ?? string.Empty,
                    asset.DepartmentName ?? string.Empty,
                    ReportSectionColumn.Label(asset.DepartmentId, sections),
                    asset.CurrentCustodianId ?? string.Empty,
                    CurrencyFormatter.Format(asset.AcquisitionCost),
                    asset.PurchaseDate.HasValue ? asset.PurchaseDate.Value.ToString("yyyy-MM-dd") : string.Empty,
                    asset.SerialNumber ?? string.Empty
                });
            });

            if (exportResult.Truncated && !string.IsNullOrWhiteSpace(exportResult.WarningMessage))
            {
                rows.Add(new[] { exportResult.WarningMessage });
            }

            return CsvExportHelper.ToUtf8Bytes(rows);
        }

        public byte[] ExportCustodyMovementCsv(DateTime? fromDate, DateTime? toDate)
        {
            var from = fromDate?.Date ?? DateTime.UtcNow.AddMonths(-3).Date;
            var to = toDate?.Date ?? DateTime.UtcNow.Date;
            var assets = _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query())
                .ToDictionary(x => x.Id, x => x);
            var assetIds = assets.Keys.ToList();
            var rows = new List<string[]>
            {
                new[] { "MovementType", "AssetTag", "AssetName", "EventDate (EAT)", "FromParty", "ToParty", "Status", "Notes" }
            };

            var transfers = _unitOfWork.Repository<AssetTransfer>().GetAll()
                .Where(x => assetIds.Contains(x.AssetId))
                .Where(x => x.TransferDate.Date >= from && x.TransferDate.Date <= to)
                .OrderByDescending(x => x.TransferDate);
            foreach (var transfer in transfers)
            {
                Asset asset;
                assets.TryGetValue(transfer.AssetId, out asset);
                rows.Add(new[]
                {
                    "Transfer",
                    asset?.AssetTag ?? ("Asset#" + transfer.AssetId),
                    asset?.AssetName ?? string.Empty,
                    KenyaTimeHelper.FormatUtc(transfer.TransferDate, KenyaTimeHelper.ShortTimestampFormat),
                    transfer.FromDepartmentId.ToString(),
                    transfer.ToDepartmentId.ToString(),
                    transfer.ApprovalStatus.ToString(),
                    transfer.Reason ?? string.Empty
                });
            }

            var assignments = _unitOfWork.Repository<AssetAssignment>().GetAll()
                .Where(x => assetIds.Contains(x.AssetId) && x.AssignedDate.Date >= from && x.AssignedDate.Date <= to)
                .OrderByDescending(x => x.AssignedDate);
            foreach (var assignment in assignments)
            {
                Asset asset;
                assets.TryGetValue(assignment.AssetId, out asset);
                rows.Add(new[]
                {
                    "Assignment",
                    asset?.AssetTag ?? ("Asset#" + assignment.AssetId),
                    asset?.AssetName ?? string.Empty,
                    KenyaTimeHelper.FormatUtc(assignment.AssignedDate, KenyaTimeHelper.ShortTimestampFormat),
                    assignment.HandedOverById ?? string.Empty,
                    assignment.ToUserId ?? string.Empty,
                    assignment.IsActive ? "Active" : "Closed",
                    assignment.HandoverNotes ?? string.Empty
                });
            }

            return CsvExportHelper.ToUtf8Bytes(rows);
        }

        public byte[] ExportDepartmentSummaryCsv()
        {
            var departments = _departmentScope.ApplyDepartmentScope(_unitOfWork.Repository<Department>().Query())
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .ToList();
            var assets = _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query())
                .Where(x => x.IsActive)
                .ToList();
            var rows = new List<string[]>
            {
                new[]
                {
                    "DepartmentCode", "DepartmentName", "ActiveAssets", "AcquisitionTotal"
                }
            };

            foreach (var department in departments)
            {
                var deptAssets = assets.Where(x => x.DepartmentId == department.Id).ToList();
                rows.Add(new[]
                {
                    department.Code ?? string.Empty,
                    department.Name,
                    deptAssets.Count.ToString(),
                    CurrencyFormatter.Format(deptAssets.Sum(x => x.AcquisitionCost))
                });
            }

            var unassigned = assets.Where(x => !departments.Any(d => d.Id == x.DepartmentId)).ToList();
            if (unassigned.Any())
            {
                rows.Add(new[]
                {
                    string.Empty,
                    "Unassigned Department",
                    unassigned.Count.ToString(),
                    CurrencyFormatter.Format(unassigned.Sum(x => x.AcquisitionCost))
                });
            }

            return CsvExportHelper.ToUtf8Bytes(rows);
        }

        public byte[] ExportPendingApprovalsAgingCsv()
        {
            var now = DateTime.UtcNow;
            var pendingTransfers = _unitOfWork.Repository<AssetTransfer>()
                .Find(x => x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.TransferDate)
                .ToList();
            var pendingDisposals = _unitOfWork.Repository<DisposalRecord>()
                .Find(x => x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.DisposalRequestDate)
                .ToList();

            // Only the assets named by pending transfers/disposals (was: every asset id of the org for
            // visibility plus every asset row of the org). Each asset is read by Id in SQL, then the
            // department scope is applied to that one row in memory, so a scope predicate that SQL
            // cannot translate never turns into a full-table load per asset.
            var assets = new Dictionary<int, Asset>();
            foreach (var assetId in pendingTransfers.Select(x => x.AssetId).Concat(pendingDisposals.Select(x => x.AssetId)).Distinct())
            {
                var id = assetId;
                var asset = _unitOfWork.Repository<Asset>().Query()
                    .Where(x => x.Id == id)
                    .ToList()
                    .FirstOrDefault();
                if (asset != null && _departmentScope.ApplyAssetScope(new[] { asset }.AsQueryable()).Any())
                {
                    assets[id] = asset;
                }
            }

            var visibleAssetIds = new HashSet<int>(assets.Keys);
            var rows = new List<string[]>
            {
                new[]
                {
                    "Process", "RequestId", "AssetTag", "AssetName", "RequestedBy",
                    "Submitted (EAT)", "AgeDays", "AgingBand", "ApprovalStatus", "CurrentStage"
                }
            };

            foreach (var transfer in pendingTransfers)
            {
                if (!visibleAssetIds.Contains(transfer.AssetId))
                {
                    continue;
                }

                AppendPendingApprovalRow(rows, now, assets, "Asset Transfer", transfer.Id, transfer.AssetId,
                    transfer.RequestedById, transfer.TransferDate, transfer.ApprovalStatus.ToString(),
                    transfer.CurrentApprovalStage.ToString());
            }

            foreach (var disposal in pendingDisposals)
            {
                if (!visibleAssetIds.Contains(disposal.AssetId))
                {
                    continue;
                }

                AppendPendingApprovalRow(rows, now, assets, "Asset Disposal", disposal.Id, disposal.AssetId,
                    disposal.RequestedById, disposal.DisposalRequestDate, disposal.ApprovalStatus.ToString(),
                    disposal.CurrentApprovalStage.ToString());
            }

            // 2026-10-29 (#9): same scope as the requisition list (see GenerateReportDocument "pending-approvals").
            var purchaseListScope = AssetManagement.Application.Security.RequisitionAccessRules.ResolveListScope(
                _departmentScope,
                CanCurrentUserApprovePurchases(),
                AssetManagement.Application.Security.RequisitionTargetScope.ToParentPairs(
                    _unitOfWork.Repository<Department>() == null ? null : _unitOfWork.Repository<Department>().GetAll()));
            foreach (var purchaseRequest in _unitOfWork.Repository<PurchaseRequest>()
                .Find(x => x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.CreatedAt))
            {
                if (!purchaseListScope.Includes(purchaseRequest.DepartmentId))
                {
                    continue;
                }

                var deptLabel = ResolveDepartmentName(purchaseRequest.DepartmentId);
                var ageDays = Math.Max(0, (int)(now - purchaseRequest.CreatedAt).TotalDays);
                rows.Add(new[]
                {
                    ApprovalProcessCodes.GetDisplayName(ApprovalProcessCodes.Purchase),
                    purchaseRequest.Id.ToString(),
                    purchaseRequest.RequestNumber ?? string.Empty,
                    deptLabel,
                    purchaseRequest.RequestedById ?? string.Empty,
                    KenyaTimeHelper.FormatUtc(purchaseRequest.CreatedAt, KenyaTimeHelper.ShortTimestampFormat),
                    ageDays.ToString(),
                    ResolveAgingBand(ageDays),
                    purchaseRequest.ApprovalStatus.ToString(),
                    purchaseRequest.CurrentApprovalStage.ToString()
                });
            }

            foreach (var assetRequest in _unitOfWork.Repository<AssetRequest>()
                .Find(x => x.Status == AssetRequestStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.CreatedAt))
            {
                if (!_departmentScope.BypassesDepartmentScope
                    && _departmentScope.ScopedDepartmentId.HasValue
                    && (!assetRequest.DepartmentId.HasValue || assetRequest.DepartmentId.Value != _departmentScope.ScopedDepartmentId.Value))
                {
                    continue;
                }

                var ageDays = Math.Max(0, (int)(now - assetRequest.CreatedAt).TotalDays);
                var requestedAsset = assetRequest.RequestedAssetId.HasValue
                    ? (assetRequest.RequestedAsset ?? _unitOfWork.Repository<Asset>().GetById(assetRequest.RequestedAssetId.Value))
                    : null;
                var requestedLabel = requestedAsset != null && !string.IsNullOrWhiteSpace(requestedAsset.AssetName)
                    ? requestedAsset.AssetName
                    : (string.IsNullOrWhiteSpace(assetRequest.RequestedAssetTag)
                        ? ("REQ-" + assetRequest.Id)
                        : assetRequest.RequestedAssetTag);
                rows.Add(new[]
                {
                    "Asset Request",
                    assetRequest.Id.ToString(),
                    requestedLabel,
                    requestedAsset != null && !string.IsNullOrWhiteSpace(requestedAsset.AssetName)
                        ? requestedAsset.AssetName
                        : "Employee asset request",
                    assetRequest.RequestedById ?? string.Empty,
                    KenyaTimeHelper.FormatUtc(assetRequest.CreatedAt, KenyaTimeHelper.ShortTimestampFormat),
                    ageDays.ToString(),
                    ResolveAgingBand(ageDays),
                    assetRequest.Status.ToString(),
                    "1"
                });
            }

            return CsvExportHelper.ToUtf8Bytes(rows);
        }

        private string ResolveDepartmentName(int departmentId)
        {
            var department = _unitOfWork.Repository<Department>().GetById(departmentId);
            return department == null ? ("Dept #" + departmentId) : department.Name;
        }

        private static void AppendPendingApprovalRow(
            ICollection<string[]> rows,
            DateTime now,
            IDictionary<int, Asset> assets,
            string process,
            int requestId,
            int assetId,
            string requestedById,
            DateTime submittedUtc,
            string approvalStatus,
            string currentStage)
        {
            Asset asset;
            assets.TryGetValue(assetId, out asset);
            var ageDays = Math.Max(0, (int)(now - submittedUtc).TotalDays);
            rows.Add(new[]
            {
                process,
                requestId.ToString(),
                asset?.AssetTag ?? (assetId > 0 ? ("Asset#" + assetId) : string.Empty),
                asset?.AssetName ?? string.Empty,
                requestedById ?? string.Empty,
                KenyaTimeHelper.FormatUtc(submittedUtc, KenyaTimeHelper.ShortTimestampFormat),
                ageDays.ToString(),
                ResolveAgingBand(ageDays),
                approvalStatus,
                currentStage
            });
        }

        private static string ResolveAgingBand(int ageDays)
        {
            if (ageDays >= 14)
            {
                return "Critical (14+ days)";
            }

            if (ageDays >= 7)
            {
                return "Warning (7-13 days)";
            }

            return "Current (0-6 days)";
        }

        public byte[] ExportGeneralLedgerCsv()
        {
            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id, x => x.Name);
            var rows = new List<string[]>
            {
                new[]
                {
                    "PostingDate", "AccountCode", "Department", "AssetTag", "Description",
                    "Debit", "Credit"
                }
            };

            foreach (var asset in _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query())
                .Where(x => x.IsActive).OrderBy(x => x.AssetTag))
            {
                var dept = asset.DepartmentId.HasValue && departments.ContainsKey(asset.DepartmentId.Value)
                    ? departments[asset.DepartmentId.Value]
                    : string.Empty;
                rows.Add(new[]
                {
                    asset.PurchaseDate.ToString("yyyy-MM-dd"),
                    "1500-ASSET",
                    dept,
                    asset.AssetTag,
                    "Capitalize acquisition",
                    CurrencyFormatter.Format(asset.AcquisitionCost),
                    "0.00"
                });
            }

            return CsvExportHelper.ToUtf8Bytes(rows);
        }
    }
}
