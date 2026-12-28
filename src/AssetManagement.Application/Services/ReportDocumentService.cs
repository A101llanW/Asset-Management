using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public partial class ReportService
    {
        public ReportDocumentResultVm GenerateReportDocument(ReportExportRequestVm request, string generatedBy)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            request.NormalizeMultiSelectFilters();
            // Section filter (company section or sub-group, migration 116): every builder filters on DepartmentIds, so the section is
            // resolved to the department ids inside it (intersected with any explicit departments). The summary
            // line is rebuilt afterwards from the request as the user posted it.
            ReportExportRequestVm summaryRequest = null;
            if (request.Section.HasValue)
            {
                summaryRequest = CopyForSummary(request);
                ApplySectionFilter(request);
            }

            var reportType = (request.ReportType ?? string.Empty).Trim().ToLowerInvariant();
            var period = request.SupportsDateRange()
                ? ReportPeriodHelper.ResolveRange(request.PeriodPreset, request.FromDate, request.ToDate)
                : default(ReportPeriodHelper.DateRange);

            ReportBuildContext context;
            switch (reportType)
            {
                case "asset-register":
                    context = BuildAssetRegisterContext(request, period);
                    break;
                case "custody-movement":
                    context = BuildCustodyMovementContext(request, period);
                    break;
                case "department-summary":
                    context = BuildDepartmentSummaryContext(request);
                    break;
                case "pending-approvals":
                    context = BuildPendingApprovalsContext(request, period);
                    break;
                case "general-ledger":
                    context = BuildGeneralLedgerContext(request, period);
                    break;
                case "warranty-expiry":
                    context = BuildWarrantyExpiryContext(request, period);
                    break;
                case "insurance-coverage":
                    context = BuildInsuranceCoverageContext(request, period);
                    break;
                case "asset-depreciation":
                    context = BuildAssetDepreciationContext(request, period);
                    break;
                case LinkedItemsReportKey:
                    context = BuildLinkedItemsContext(request);
                    break;
                default:
                    throw new InvalidOperationException("Unknown report type: " + reportType);
            }

            if (summaryRequest != null)
            {
                context.FilterSummary = BuildFilterSummary(summaryRequest);
            }

            // QA W5.4: preview / PDF show "Year" for department names; the CSV keeps the stored names.
            context.Rows = ReportYearLabels.Apply(context.Headers, context.Rows);

            var branding = ReportBrandingHelper.Resolve(_unitOfWork, _organizationScope, request.ApplicationBaseUrl);
            var html = ReportHtmlBuilder.BuildReportFragment(
                context.Title,
                context.Subtitle,
                context.ThemeColor,
                generatedBy,
                context.ReportCode,
                context.PeriodLabel,
                context.FilterSummary,
                context.Stats,
                context.Headers,
                context.Rows,
                context.FooterNote,
                branding,
                context.RowAssetIds);

            return new ReportDocumentResultVm
            {
                Html = html,
                CsvBytes = CsvExportHelper.ToUtf8Bytes(context.CsvRows),
                RowCount = Math.Max(0, context.CsvRows.Count - 1),
                FileName = context.FileStem + "-" + DateTime.UtcNow.ToString("yyyyMMdd") + ".csv",
                Title = context.Title
            };
        }

        private ReportBuildContext BuildAssetRegisterContext(ReportExportRequestVm request, ReportPeriodHelper.DateRange period)
        {
            var filter = new AssetFilterVm
            {
                DepartmentIds = request.DepartmentIds,
                CategoryIds = request.CategoryIds,
                Status = request.Status
            };

            var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "tag" : request.SortBy;
            var sortDirection = string.IsNullOrWhiteSpace(request.SortDirection) ? "asc" : request.SortDirection;
            var csvRows = new List<string[]>
            {
                new[]
                {
                    "AssetTag", "AssetName", "Status", "Category", "Department", ReportSectionColumn.Header, "Custodian",
                    "AcquisitionCost", "PurchaseDate", "SerialNumber"
                }
            };
            var displayRows = new List<IList<string>>();
            var rowAssetIds = new List<int?>();
            var sections = ReportSectionColumn.LoadSections(_unitOfWork.Repository<Department>().GetAll(), OrganizationSectionService.LoadCatalog(_unitOfWork));
            decimal totalValue = 0m;
            var unpricedCount = 0;
            var statusCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            var exportResult = _assetQueryService.StreamExport(filter, sortBy, sortDirection, asset =>
            {
                // INCLUDE rows with null/blank PurchaseDate; only apply From/To when date has a value.
                if (asset.PurchaseDate.HasValue &&
                    (asset.PurchaseDate.Value.Date < period.From || asset.PurchaseDate.Value.Date > period.To))
                {
                    return;
                }

                // Unpriced ("Not set") assets are excluded from the total and counted instead.
                if (asset.AcquisitionCost.HasValue)
                {
                    totalValue += asset.AcquisitionCost.Value;
                }
                else
                {
                    unpricedCount++;
                }

                var statusKey = asset.CurrentStatus.ToString();
                if (!statusCounts.ContainsKey(statusKey))
                {
                    statusCounts[statusKey] = 0;
                }
                statusCounts[statusKey]++;

                var row = new[]
                {
                    asset.AssetTag,
                    asset.AssetName,
                    statusKey,
                    asset.CategoryName ?? string.Empty,
                    asset.DepartmentName ?? string.Empty,
                    ReportSectionColumn.Label(asset.DepartmentId, sections),
                    asset.CurrentCustodianId ?? string.Empty,
                    AssetPriceRules.Format(asset.AcquisitionCost),
                    asset.PurchaseDate.HasValue ? asset.PurchaseDate.Value.ToString("yyyy-MM-dd") : string.Empty,
                    asset.SerialNumber ?? string.Empty
                };
                csvRows.Add(row);
                displayRows.Add(row);
                rowAssetIds.Add(asset.Id > 0 ? asset.Id : (int?)null);
            });

            if (exportResult.Truncated && !string.IsNullOrWhiteSpace(exportResult.WarningMessage))
            {
                csvRows.Add(new[] { exportResult.WarningMessage });
            }

            // Preview/PDF show the custodian's name; the CSV keeps the raw user id.
            ApplyUserLabels(displayRows, 6);

            return new ReportBuildContext
            {
                Title = "Asset Register",
                Subtitle = "Detailed asset inventory with acquisition and custody attributes",
                ThemeColor = "#0d6efd",
                ReportCode = "AM-RPT-REG",
                FileStem = "asset-register",
                PeriodLabel = period.Label,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = exportResult.Truncated ? exportResult.WarningMessage : "Purchase date used for period filtering.",
                Headers = new List<string> { "Tag", "Name", "Status", "Category", "Department", ReportSectionColumn.Header, "Custodian", "Cost", "Purchased", "Serial" },
                Rows = displayRows,
                RowAssetIds = rowAssetIds,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Assets", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Total Value", Value = CurrencyFormatter.Format(totalValue) },
                    new ReportStatCard { Label = "Statuses", Value = statusCounts.Count.ToString() },
                    new ReportStatCard { Label = "Unpriced (excluded)", Value = unpricedCount.ToString() }
                }
            };
        }

        private ReportBuildContext BuildCustodyMovementContext(ReportExportRequestVm request, ReportPeriodHelper.DateRange period)
        {
            var from = period.From;
            var to = period.To;
            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id, x => x.Name);
            var assetsQuery = _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query());
            if (request.DepartmentIds.Count > 0)
            {
                var deptIds = request.DepartmentIds;
                assetsQuery = assetsQuery.Where(x => x.DepartmentId.HasValue && deptIds.Contains(x.DepartmentId.Value));
            }

            var assets = assetsQuery.ToDictionary(x => x.Id, x => x);
            var assetIds = assets.Keys.ToList();
            var csvRows = new List<string[]>
            {
                new[] { "MovementType", "AssetTag", "AssetName", "EventDate (EAT)", "FromParty", "ToParty", "Status", "Notes" }
            };
            var displayRows = new List<IList<string>>();
            var rowAssetIds = new List<int?>();
            var transferCount = 0;
            var assignmentCount = 0;

            foreach (var transfer in _unitOfWork.Repository<AssetTransfer>().GetAll()
                .Where(x => assetIds.Contains(x.AssetId))
                .Where(x => x.TransferDate.Date >= from && x.TransferDate.Date <= to)
                .OrderByDescending(x => x.TransferDate))
            {
                Asset asset;
                assets.TryGetValue(transfer.AssetId, out asset);
                var fromParty = ResolveDepartmentLabel(departments, transfer.FromDepartmentId);
                var toParty = ResolveDepartmentLabel(departments, transfer.ToDepartmentId);
                var row = new[]
                {
                    "Transfer",
                    asset?.AssetTag ?? ("Asset#" + transfer.AssetId),
                    asset?.AssetName ?? string.Empty,
                    KenyaTimeHelper.FormatUtc(transfer.TransferDate, KenyaTimeHelper.ShortTimestampFormat),
                    fromParty,
                    toParty,
                    transfer.ApprovalStatus.ToString(),
                    transfer.Reason ?? string.Empty
                };
                csvRows.Add(row);
                displayRows.Add(row);
                rowAssetIds.Add(transfer.AssetId);
                transferCount++;
            }

            foreach (var assignment in _unitOfWork.Repository<AssetAssignment>().GetAll()
                .Where(x => assetIds.Contains(x.AssetId) && x.AssignedDate.Date >= from && x.AssignedDate.Date <= to)
                .OrderByDescending(x => x.AssignedDate))
            {
                Asset asset;
                assets.TryGetValue(assignment.AssetId, out asset);
                var row = new[]
                {
                    "Assignment",
                    asset?.AssetTag ?? ("Asset#" + assignment.AssetId),
                    asset?.AssetName ?? string.Empty,
                    KenyaTimeHelper.FormatUtc(assignment.AssignedDate, KenyaTimeHelper.ShortTimestampFormat),
                    assignment.HandedOverById ?? string.Empty,
                    assignment.ToUserId ?? string.Empty,
                    assignment.IsActive ? "Active" : "Closed",
                    assignment.HandoverNotes ?? string.Empty
                };
                csvRows.Add(row);
                displayRows.Add(row);
                rowAssetIds.Add(assignment.AssetId);
                assignmentCount++;
            }

            return new ReportBuildContext
            {
                Title = "Custody Movement",
                Subtitle = "Transfers and assignments within the selected period",
                ThemeColor = "#198754",
                ReportCode = "AM-RPT-CUS",
                FileStem = "custody-movement",
                PeriodLabel = period.Label,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = "Includes department-scoped assets only.",
                Headers = new List<string> { "Type", "Tag", "Asset", "Date", "From", "To", "Status", "Notes" },
                Rows = displayRows,
                RowAssetIds = rowAssetIds,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Movements", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Transfers", Value = transferCount.ToString() },
                    new ReportStatCard { Label = "Assignments", Value = assignmentCount.ToString() }
                }
            };
        }

        private ReportBuildContext BuildDepartmentSummaryContext(ReportExportRequestVm request)
        {
            var departments = _departmentScope.ApplyDepartmentScope(_unitOfWork.Repository<Department>().Query())
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .ToList();
            if (request.DepartmentIds.Count > 0)
            {
                departments = departments.Where(x => request.DepartmentIds.Contains(x.Id)).ToList();
            }

            var assets = _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query())
                .Where(x => x.IsActive)
                .ToList();
            var csvRows = new List<string[]>
            {
                new[] { "DepartmentCode", "DepartmentName", "ActiveAssets", "AcquisitionTotal" }
            };
            var displayRows = new List<IList<string>>();
            var totalAssets = 0;
            decimal totalValue = 0m;
            var unpricedCount = assets.Count(x => !x.AcquisitionCost.HasValue);

            foreach (var department in departments)
            {
                var deptAssets = assets.Where(x => x.DepartmentId == department.Id).ToList();
                var deptValue = AssetPriceRules.Summarize(deptAssets.Select(x => x.AcquisitionCost)).Total;
                totalAssets += deptAssets.Count;
                totalValue += deptValue;
                var row = new[]
                {
                    department.Code ?? string.Empty,
                    department.Name,
                    deptAssets.Count.ToString(),
                    CurrencyFormatter.Format(deptValue)
                };
                csvRows.Add(row);
                displayRows.Add(row);
            }

            if (request.DepartmentIds.Count == 0)
            {
                var unassigned = assets.Where(x => !departments.Any(d => d.Id == x.DepartmentId)).ToList();
                if (unassigned.Any())
                {
                    var unassignedValue = AssetPriceRules.Summarize(unassigned.Select(x => x.AcquisitionCost)).Total;
                    totalAssets += unassigned.Count;
                    totalValue += unassignedValue;
                    var row = new[]
                    {
                        string.Empty,
                        "Unassigned Department",
                        unassigned.Count.ToString(),
                        CurrencyFormatter.Format(unassignedValue)
                    };
                    csvRows.Add(row);
                    displayRows.Add(row);
                }
            }

            return new ReportBuildContext
            {
                Title = "Department Summary",
                Subtitle = "Active asset counts and acquisition totals by department",
                ThemeColor = "#6f42c1",
                ReportCode = "AM-RPT-DEPT",
                FileStem = "department-summary",
                FilterSummary = BuildFilterSummary(request),
                FooterNote = "Totals reflect active assets in your scope.",
                Headers = new List<string> { "Code", "Department", "Assets", "Acquisition Total" },
                Rows = displayRows,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Departments", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Assets", Value = totalAssets.ToString() },
                    new ReportStatCard { Label = "Portfolio Value", Value = CurrencyFormatter.Format(totalValue) },
                    new ReportStatCard { Label = "Unpriced (excluded)", Value = unpricedCount.ToString() }
                }
            };
        }

        private ReportBuildContext BuildPendingApprovalsContext(ReportExportRequestVm request, ReportPeriodHelper.DateRange period)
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
            // Only the assets these requests point at (was: every org asset loaded twice, SELECT *).
            HashSet<int> visibleAssetIds;
            IDictionary<int, Asset> assets;
            LoadPendingApprovalAssets(
                pendingTransfers.Select(x => x.AssetId).Concat(pendingDisposals.Select(x => x.AssetId)),
                out visibleAssetIds,
                out assets);
            var csvRows = new List<string[]>
            {
                new[]
                {
                    "Process", "RequestId", "AssetTag", "AssetName", "RequestedBy",
                    "Submitted (EAT)", "AgeDays", "AgingBand", "ApprovalStatus", "CurrentStage"
                }
            };
            var displayRows = new List<IList<string>>();
            var rowAssetIds = new List<int?>();
            var criticalCount = 0;
            var warningCount = 0;

            Action<string[], int, int?> addRow = (row, ageDays, rowAssetId) =>
            {
                if (ageDays >= 14)
                {
                    criticalCount++;
                }
                else if (ageDays >= 7)
                {
                    warningCount++;
                }

                csvRows.Add(row);
                displayRows.Add(row);
                rowAssetIds.Add(rowAssetId);
            };

            foreach (var transfer in pendingTransfers)
            {
                if (!visibleAssetIds.Contains(transfer.AssetId))
                {
                    continue;
                }

                if (!IsWithinPeriod(transfer.TransferDate, period))
                {
                    continue;
                }

                if (request.DepartmentIds.Count > 0
                    && !InIds(request.DepartmentIds, transfer.ToDepartmentId)
                    && !InIds(request.DepartmentIds, transfer.FromDepartmentId))
                {
                    continue;
                }

                var row = BuildPendingApprovalRow(now, assets, "Asset Transfer", transfer.Id, transfer.AssetId,
                    transfer.RequestedById, transfer.TransferDate, transfer.ApprovalStatus.ToString(),
                    transfer.CurrentApprovalStage.ToString());
                addRow(row, Math.Max(0, (int)(now - transfer.TransferDate).TotalDays), transfer.AssetId);
            }

            foreach (var disposal in pendingDisposals)
            {
                if (!visibleAssetIds.Contains(disposal.AssetId))
                {
                    continue;
                }

                if (!IsWithinPeriod(disposal.DisposalRequestDate, period))
                {
                    continue;
                }

                Asset asset;
                assets.TryGetValue(disposal.AssetId, out asset);
                if (request.DepartmentIds.Count > 0 && asset != null && !InIds(request.DepartmentIds, asset.DepartmentId))
                {
                    continue;
                }

                var row = BuildPendingApprovalRow(now, assets, "Asset Disposal", disposal.Id, disposal.AssetId,
                    disposal.RequestedById, disposal.DisposalRequestDate, disposal.ApprovalStatus.ToString(),
                    disposal.CurrentApprovalStage.ToString());
                addRow(row, Math.Max(0, (int)(now - disposal.DisposalRequestDate).TotalDays), disposal.AssetId);
            }

            // 2026-10-29 (#9): same scope as the requisition list (PurchaseRequestService): a Purchases.Approve holder sees
            // every pending requisition (e.g. Finance, which most flows pass through); a scoped user sees their own
            // department's; a scoped user with no department sees none.
            var purchaseListScope = AssetManagement.Application.Security.RequisitionAccessRules.ResolveListScope(
                _departmentScope,
                CanCurrentUserApprovePurchases(),
                AssetManagement.Application.Security.RequisitionTargetScope.ToParentPairs(
                    _unitOfWork.Repository<Department>() == null ? null : _unitOfWork.Repository<Department>().GetAll()));
            foreach (var purchaseRequest in _unitOfWork.Repository<PurchaseRequest>()
                .Find(x => x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.CreatedAt))
            {
                if (!IsWithinPeriod(purchaseRequest.CreatedAt, period))
                {
                    continue;
                }

                if (request.DepartmentIds.Count > 0 && !InIds(request.DepartmentIds, purchaseRequest.DepartmentId))
                {
                    continue;
                }

                if (!purchaseListScope.Includes(purchaseRequest.DepartmentId))
                {
                    continue;
                }

                var deptLabel = ResolveDepartmentName(purchaseRequest.DepartmentId);
                var ageDays = Math.Max(0, (int)(now - purchaseRequest.CreatedAt).TotalDays);
                var row = new[]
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
                };
                addRow(row, ageDays, null);
            }

            foreach (var assetRequest in _unitOfWork.Repository<AssetRequest>()
                .Find(x => x.Status == AssetRequestStatus.Pending && x.IsActive)
                .OrderByDescending(x => x.CreatedAt))
            {
                if (!IsWithinPeriod(assetRequest.CreatedAt, period))
                {
                    continue;
                }

                if (request.DepartmentIds.Count > 0 && !InIds(request.DepartmentIds, assetRequest.DepartmentId))
                {
                    continue;
                }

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
                var row = new[]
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
                };
                addRow(row, ageDays, requestedAsset != null ? requestedAsset.Id : (int?)null);
            }

            // Preview/PDF show "Requested By" names; the CSV keeps the raw value.
            ApplyUserLabels(displayRows, 4);

            return new ReportBuildContext
            {
                Title = "Pending Approvals Aging",
                Subtitle = "Open workflow items grouped by aging bands",
                ThemeColor = "#fd7e14",
                ReportCode = "AM-RPT-APP",
                FileStem = "pending-approvals-aging",
                PeriodLabel = period.Label,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = "Submitted date used for period filtering.",
                Headers = new List<string> { "Process", "Request", "Tag", "Subject", "Requested By", "Submitted", "Age", "Band", "Status", "Stage" },
                Rows = displayRows,
                RowAssetIds = rowAssetIds,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Pending", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Warning (7+ d)", Value = warningCount.ToString() },
                    new ReportStatCard { Label = "Critical (14+ d)", Value = criticalCount.ToString() }
                }
            };
        }

        private void LoadPendingApprovalAssets(IEnumerable<int> assetIds, out HashSet<int> visibleAssetIds, out IDictionary<int, Asset> assets)
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                visibleAssetIds = new HashSet<int>(_departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query()).Select(x => x.Id));
                assets = _unitOfWork.Repository<Asset>().GetAll().ToDictionary(x => x.Id, x => x);
                return;
            }

            var bypassDepartmentScope = _departmentScope.BypassesDepartmentScope;
            int? departmentId = null;
            var denyDepartmentScope = false;
            if (!bypassDepartmentScope)
            {
                departmentId = _departmentScope.ScopedDepartmentId;
                denyDepartmentScope = !departmentId.HasValue;
            }

            var refs = _dashboardQueryService.GetAssetRefs(
                organizationId.Value,
                departmentId,
                bypassDepartmentScope,
                denyDepartmentScope,
                !bypassDepartmentScope && _departmentScope.IncludesClassDepartmentAssets,
                assetIds) ?? new List<ReportAssetRefDto>();
            visibleAssetIds = new HashSet<int>(refs.Where(x => x.InScope).Select(x => x.Id));
            assets = refs.ToDictionary(
                x => x.Id,
                x => new Asset { Id = x.Id, AssetTag = x.AssetTag, AssetName = x.AssetName, DepartmentId = x.DepartmentId });
        }

        /// <summary>
        /// Display-only: replaces raw user ids in one column with "First Last (email)" labels from one
        /// batched, org-scoped lookup. Rows are copied, so the CSV rows (same arrays) keep the raw value.
        /// </summary>
        private void ApplyUserLabels(IList<IList<string>> displayRows, int column)
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue || displayRows == null || displayRows.Count == 0)
            {
                return;
            }

            var keys = displayRows
                .Where(r => r != null && r.Count > column && !string.IsNullOrWhiteSpace(r[column]))
                .Select(r => r[column])
                .ToList();
            if (keys.Count == 0)
            {
                return;
            }

            var labels = _dashboardQueryService.GetUserLabels(organizationId.Value, keys);
            if (labels == null || labels.Count == 0)
            {
                return;
            }

            for (var i = 0; i < displayRows.Count; i++)
            {
                var row = displayRows[i];
                string label;
                if (row != null && row.Count > column && !string.IsNullOrWhiteSpace(row[column])
                    && labels.TryGetValue(row[column].Trim(), out label))
                {
                    var copy = row.ToArray();
                    copy[column] = label;
                    displayRows[i] = copy;
                }
            }
        }

        private ReportBuildContext BuildGeneralLedgerContext(ReportExportRequestVm request, ReportPeriodHelper.DateRange period)
        {
            var deptFilter = request.DepartmentIds;
            var anyDept = deptFilter.Count > 0;
            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id, x => x.Name);
            var csvRows = new List<string[]>
            {
                new[] { "PostingDate", "AccountCode", "Department", "AssetTag", "Description", "Debit", "Credit" }
            };
            var displayRows = new List<IList<string>>();
            var rowAssetIds = new List<int?>();
            decimal totalDebit = 0m;
            var unpricedCount = 0;

            foreach (var asset in _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query())
                .Where(x => x.IsActive)
                .Where(x => !anyDept || (x.DepartmentId.HasValue && deptFilter.Contains(x.DepartmentId.Value)))
                .Where(x => x.PurchaseDate.Date >= period.From && x.PurchaseDate.Date <= period.To)
                .OrderBy(x => x.AssetTag))
            {
                var dept = asset.DepartmentId.HasValue && departments.ContainsKey(asset.DepartmentId.Value)
                    ? departments[asset.DepartmentId.Value]
                    : string.Empty;
                if (!asset.AcquisitionCost.HasValue)
                {
                    // Unpriced ("Not set"): nothing to capitalize; never post a sub-type/default price.
                    unpricedCount++;
                    continue;
                }

                totalDebit += asset.AcquisitionCost.Value;
                var row = new[]
                {
                    asset.PurchaseDate.ToString("yyyy-MM-dd"),
                    "1500-ASSET",
                    dept,
                    asset.AssetTag,
                    "Capitalize acquisition",
                    CurrencyFormatter.Format(asset.AcquisitionCost.Value),
                    "0.00"
                };
                csvRows.Add(row);
                displayRows.Add(row);
                rowAssetIds.Add(asset.Id);
            }

            return new ReportBuildContext
            {
                Title = "General Ledger Extract",
                Subtitle = "Capitalization postings for active assets",
                ThemeColor = "#20c997",
                ReportCode = "AM-RPT-GL",
                FileStem = "general-ledger",
                PeriodLabel = period.Label,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = "Debit entries use account 1500-ASSET.",
                Headers = new List<string> { "Posting Date", "Account", "Department", "Asset Tag", "Description", "Debit", "Credit" },
                Rows = displayRows,
                RowAssetIds = rowAssetIds,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Postings", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Total Debit", Value = CurrencyFormatter.Format(totalDebit) },
                    new ReportStatCard { Label = "Account", Value = "1500-ASSET" },
                    new ReportStatCard { Label = "Unpriced (skipped)", Value = unpricedCount.ToString() }
                }
            };
        }

        private ReportBuildContext BuildWarrantyExpiryContext(ReportExportRequestVm request, ReportPeriodHelper.DateRange period)
        {
            var deptFilter = request.DepartmentIds;
            var anyDept = deptFilter.Count > 0;
            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id, x => x.Name);
            var today = DateTime.UtcNow.Date;
            var csvRows = new List<string[]>
            {
                new[] { "AssetTag", "AssetName", "Department", "WarrantyStart", "WarrantyEnd", "DaysRemaining", "RiskBand", "AcquisitionCost" }
            };
            var displayRows = new List<IList<string>>();
            var rowAssetIds = new List<int?>();
            var expiredCount = 0;
            var criticalCount = 0;

            foreach (var asset in _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query())
                .Where(x => x.IsActive && x.WarrantyEndDate.HasValue)
                .Where(x => !anyDept || (x.DepartmentId.HasValue && deptFilter.Contains(x.DepartmentId.Value)))
                .Where(x => x.WarrantyEndDate.Value.Date >= period.From && x.WarrantyEndDate.Value.Date <= period.To)
                .OrderBy(x => x.WarrantyEndDate))
            {
                var daysRemaining = (int)(asset.WarrantyEndDate.Value.Date - today).TotalDays;
                var band = ResolveExpiryBand(daysRemaining);
                if (daysRemaining < 0)
                {
                    expiredCount++;
                }
                else if (daysRemaining <= 30)
                {
                    criticalCount++;
                }

                var dept = asset.DepartmentId.HasValue && departments.ContainsKey(asset.DepartmentId.Value)
                    ? departments[asset.DepartmentId.Value]
                    : string.Empty;
                var row = new[]
                {
                    asset.AssetTag,
                    asset.AssetName,
                    dept,
                    asset.WarrantyStartDate.HasValue ? asset.WarrantyStartDate.Value.ToString("yyyy-MM-dd") : string.Empty,
                    asset.WarrantyEndDate.Value.ToString("yyyy-MM-dd"),
                    daysRemaining.ToString(),
                    band,
                    AssetPriceRules.Format(asset.AcquisitionCost)
                };
                csvRows.Add(row);
                displayRows.Add(row);
                rowAssetIds.Add(asset.Id);
            }

            return new ReportBuildContext
            {
                Title = "Warranty Expiry",
                Subtitle = "Assets with warranty coverage ending in the selected window",
                ThemeColor = "#dc3545",
                ReportCode = "AM-RPT-WAR",
                FileStem = "warranty-expiry",
                PeriodLabel = period.Label,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = "Days remaining calculated from UTC today.",
                Headers = new List<string> { "Tag", "Asset", "Department", "Start", "End", "Days Left", "Band", "Cost" },
                Rows = displayRows,
                RowAssetIds = rowAssetIds,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "In window", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Expired", Value = expiredCount.ToString() },
                    new ReportStatCard { Label = "Critical (30d)", Value = criticalCount.ToString() }
                }
            };
        }

        private ReportBuildContext BuildInsuranceCoverageContext(ReportExportRequestVm request, ReportPeriodHelper.DateRange period)
        {
            var deptFilter = request.DepartmentIds;
            var anyDept = deptFilter.Count > 0;
            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id, x => x.Name);
            var scopedAssets = _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query())
                .Where(x => x.IsActive)
                .Where(x => !anyDept || (x.DepartmentId.HasValue && deptFilter.Contains(x.DepartmentId.Value)))
                .ToDictionary(x => x.Id, x => x);
            var today = DateTime.UtcNow.Date;
            var csvRows = new List<string[]>
            {
                new[] { "PolicyNumber", "Insurer", "AssetTag", "AssetName", "Department", "PolicyStart", "PolicyEnd", "DaysRemaining", "InsuredValue", "ClaimEligible" }
            };
            var displayRows = new List<IList<string>>();
            var rowAssetIds = new List<int?>();
            decimal totalInsured = 0m;
            var expiringCount = 0;

            foreach (var policy in _unitOfWork.Repository<InsurancePolicy>().GetAll()
                .Where(x => scopedAssets.ContainsKey(x.AssetId))
                .Where(x => x.PolicyEndDate.Date >= period.From && x.PolicyEndDate.Date <= period.To)
                .OrderBy(x => x.PolicyEndDate))
            {
                Asset asset;
                scopedAssets.TryGetValue(policy.AssetId, out asset);
                var daysRemaining = (int)(policy.PolicyEndDate.Date - today).TotalDays;
                if (daysRemaining <= 90)
                {
                    expiringCount++;
                }

                totalInsured += policy.InsuredValue;
                var dept = asset != null && asset.DepartmentId.HasValue && departments.ContainsKey(asset.DepartmentId.Value)
                    ? departments[asset.DepartmentId.Value]
                    : string.Empty;
                var row = new[]
                {
                    policy.PolicyNumber ?? string.Empty,
                    policy.InsurerName ?? string.Empty,
                    asset?.AssetTag ?? ("Asset#" + policy.AssetId),
                    asset?.AssetName ?? string.Empty,
                    dept,
                    policy.PolicyStartDate.ToString("yyyy-MM-dd"),
                    policy.PolicyEndDate.ToString("yyyy-MM-dd"),
                    daysRemaining.ToString(),
                    CurrencyFormatter.Format(policy.InsuredValue),
                    policy.ClaimEligibility ? "Yes" : "No"
                };
                csvRows.Add(row);
                displayRows.Add(row);
                rowAssetIds.Add(asset != null ? asset.Id : (int?)null);
            }

            return new ReportBuildContext
            {
                Title = "Insurance Coverage",
                Subtitle = "Policies renewing within the selected window",
                ThemeColor = "#6610f2",
                ReportCode = "AM-RPT-INS",
                FileStem = "insurance-coverage",
                PeriodLabel = period.Label,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = "Includes active assets in your department scope.",
                Headers = new List<string> { "Policy", "Insurer", "Tag", "Asset", "Department", "Start", "End", "Days Left", "Insured", "Eligible" },
                Rows = displayRows,
                RowAssetIds = rowAssetIds,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Policies", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Expiring (90d)", Value = expiringCount.ToString() },
                    new ReportStatCard { Label = "Total insured", Value = CurrencyFormatter.Format(totalInsured) }
                }
            };
        }

        private ReportBuildContext BuildAssetDepreciationContext(ReportExportRequestVm request, ReportPeriodHelper.DateRange period)
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (organizationId.HasValue)
            {
                // Report rows are computed below from scratch (Compute at period.From/To), so the stored
                // positions only need the normal current-month refresh. Share the dashboard throttle
                // (background) instead of a synchronous full-org rewrite as of period.To, which also
                // reset the dashboard timer and parked past-period values in Asset.
                DepreciationCalculator.RefreshOrganizationIfStale(
                    _unitOfWork,
                    organizationId.Value,
                    DateTime.UtcNow,
                    DepreciationCalculator.DashboardRefreshInterval);
            }

            var types = _unitOfWork.Repository<AssetType>().GetAll().ToDictionary(x => x.Id);
            var categories = _unitOfWork.Repository<AssetCategory>().GetAll().ToDictionary(x => x.Id);
            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id, x => x.Name);
            var csvRows = new List<string[]>
            {
                new[]
                {
                    "AssetTag", "AssetName", "Department", "Category", "Method", "DepreciationStart",
                    "AcquisitionCost", "OpeningBookValue", "PeriodDepreciation", "ClosingBookValue",
                    "AccumulatedDepreciation", "SalvageValue"
                }
            };
            var displayRows = new List<IList<string>>();
            var rowAssetIds = new List<int?>();
            var rowModels = new List<DepreciationReportRow>();
            decimal totalPeriodDepreciation = 0m;
            decimal totalClosingBook = 0m;

            var assetsQuery = _departmentScope.ApplyAssetScope(_unitOfWork.Repository<Asset>().Query());
            if (!request.Status.HasValue)
            {
                assetsQuery = assetsQuery.Where(x => x.IsActive);
            }
            else
            {
                assetsQuery = assetsQuery.Where(x => x.CurrentStatus == request.Status.Value);
            }

            if (request.DepartmentIds.Count > 0)
            {
                var deptIds = request.DepartmentIds;
                assetsQuery = assetsQuery.Where(x => x.DepartmentId.HasValue && deptIds.Contains(x.DepartmentId.Value));
            }

            if (request.CategoryIds.Count > 0)
            {
                var catIds = request.CategoryIds;
                assetsQuery = assetsQuery.Where(x => catIds.Contains(x.CategoryId));
            }

            foreach (var asset in assetsQuery.ToList())
            {
                AssetType assetType;
                types.TryGetValue(asset.AssetTypeId, out assetType);
                AssetCategory category;
                categories.TryGetValue(asset.CategoryId, out category);
                var settings = DepreciationSettingsResolver.Resolve(asset, assetType, category);
                if (settings.LifeMonths <= 0 || settings.AnnualRatePercent <= 0)
                {
                    continue;
                }

                if (asset.DepreciationStartDate.Date > period.To)
                {
                    continue;
                }

                var opening = DepreciationCalculator.Compute(asset, settings, period.From);
                var closing = DepreciationCalculator.Compute(asset, settings, period.To);
                var periodDepreciation = closing.AccumulatedDepreciation - opening.AccumulatedDepreciation;
                if (periodDepreciation < 0m)
                {
                    periodDepreciation = 0m;
                }

                if (!asset.AcquisitionCost.HasValue)
                {
                    // Unpriced ("Not set"): nothing to depreciate.
                    continue;
                }

                var depreciable = asset.AcquisitionCost.Value - asset.SalvageValue;
                var fullyDepreciatedAtStart = depreciable > 0m && opening.AccumulatedDepreciation >= depreciable;
                if (periodDepreciation <= 0m && fullyDepreciatedAtStart)
                {
                    continue;
                }

                if (periodDepreciation <= 0m && asset.DepreciationStartDate.Date > period.From)
                {
                    continue;
                }

                var dept = asset.DepartmentId.HasValue && departments.ContainsKey(asset.DepartmentId.Value)
                    ? departments[asset.DepartmentId.Value]
                    : string.Empty;
                var categoryName = category != null ? category.Name : string.Empty;
                rowModels.Add(new DepreciationReportRow
                {
                    AssetId = asset.Id,
                    AssetTag = asset.AssetTag,
                    AssetName = asset.AssetName,
                    Department = dept,
                    Category = categoryName,
                    Method = asset.DepreciationMethod.ToString(),
                    DepreciationStart = asset.DepreciationStartDate.ToString("yyyy-MM-dd"),
                    AcquisitionCost = asset.AcquisitionCost.Value,
                    OpeningBookValue = opening.CurrentBookValue,
                    PeriodDepreciation = periodDepreciation,
                    ClosingBookValue = closing.CurrentBookValue,
                    AccumulatedDepreciation = closing.AccumulatedDepreciation,
                    SalvageValue = asset.SalvageValue
                });
            }

            var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "tag" : request.SortBy.Trim().ToLowerInvariant();
            var descending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
            IEnumerable<DepreciationReportRow> sorted = rowModels;
            switch (sortBy)
            {
                case "name":
                    sorted = descending
                        ? rowModels.OrderByDescending(x => x.AssetName)
                        : rowModels.OrderBy(x => x.AssetName);
                    break;
                case "department":
                    sorted = descending
                        ? rowModels.OrderByDescending(x => x.Department).ThenBy(x => x.AssetTag)
                        : rowModels.OrderBy(x => x.Department).ThenBy(x => x.AssetTag);
                    break;
                case "period-dep":
                    sorted = descending
                        ? rowModels.OrderByDescending(x => x.PeriodDepreciation).ThenBy(x => x.AssetTag)
                        : rowModels.OrderBy(x => x.PeriodDepreciation).ThenBy(x => x.AssetTag);
                    break;
                case "closing-book":
                    sorted = descending
                        ? rowModels.OrderByDescending(x => x.ClosingBookValue).ThenBy(x => x.AssetTag)
                        : rowModels.OrderBy(x => x.ClosingBookValue).ThenBy(x => x.AssetTag);
                    break;
                case "cost":
                    sorted = descending
                        ? rowModels.OrderByDescending(x => x.AcquisitionCost).ThenBy(x => x.AssetTag)
                        : rowModels.OrderBy(x => x.AcquisitionCost).ThenBy(x => x.AssetTag);
                    break;
                default:
                    sorted = descending
                        ? rowModels.OrderByDescending(x => x.AssetTag)
                        : rowModels.OrderBy(x => x.AssetTag);
                    break;
            }

            foreach (var row in sorted)
            {
                totalPeriodDepreciation += row.PeriodDepreciation;
                totalClosingBook += row.ClosingBookValue;
                var csvValues = new[]
                {
                    row.AssetTag,
                    row.AssetName,
                    row.Department,
                    row.Category,
                    row.Method,
                    row.DepreciationStart,
                    CurrencyFormatter.Format(row.AcquisitionCost),
                    CurrencyFormatter.Format(row.OpeningBookValue),
                    CurrencyFormatter.Format(row.PeriodDepreciation),
                    CurrencyFormatter.Format(row.ClosingBookValue),
                    CurrencyFormatter.Format(row.AccumulatedDepreciation),
                    CurrencyFormatter.Format(row.SalvageValue)
                };
                csvRows.Add(csvValues);
                rowAssetIds.Add(row.AssetId > 0 ? row.AssetId : (int?)null);
                displayRows.Add(new[]
                {
                    row.AssetTag,
                    row.AssetName,
                    row.Department,
                    row.Method,
                    CurrencyFormatter.Format(row.AcquisitionCost),
                    CurrencyFormatter.Format(row.OpeningBookValue),
                    CurrencyFormatter.Format(row.PeriodDepreciation),
                    CurrencyFormatter.Format(row.ClosingBookValue),
                    CurrencyFormatter.Format(row.AccumulatedDepreciation)
                });
            }

            return new ReportBuildContext
            {
                Title = "Asset Depreciation",
                Subtitle = "Depreciation expense and book values for the selected period",
                ThemeColor = "#0dcaf0",
                ReportCode = "AM-RPT-DEP",
                FileStem = "asset-depreciation",
                PeriodLabel = period.Label,
                FilterSummary = BuildFilterSummary(request),
                FooterNote = "Opening values are as of the period start date; closing values as of the period end. CSV export includes category, depreciation start date, and salvage value.",
                Headers = new List<string>
                {
                    "Tag", "Asset", "Department", "Method", "Cost",
                    "Opening", "Period Dep.", "Closing", "Accumulated"
                },
                Rows = displayRows,
                RowAssetIds = rowAssetIds,
                CsvRows = csvRows,
                Stats = new List<ReportStatCard>
                {
                    new ReportStatCard { Label = "Assets", Value = displayRows.Count.ToString() },
                    new ReportStatCard { Label = "Period depreciation", Value = CurrencyFormatter.Format(totalPeriodDepreciation) },
                    new ReportStatCard { Label = "Closing book total", Value = CurrencyFormatter.Format(totalClosingBook) }
                }
            };
        }

        private sealed class DepreciationReportRow
        {
            public int AssetId { get; set; }

            public string AssetTag { get; set; }

            public string AssetName { get; set; }

            public string Department { get; set; }

            public string Category { get; set; }

            public string Method { get; set; }

            public string DepreciationStart { get; set; }

            public decimal AcquisitionCost { get; set; }

            public decimal OpeningBookValue { get; set; }

            public decimal PeriodDepreciation { get; set; }

            public decimal ClosingBookValue { get; set; }

            public decimal AccumulatedDepreciation { get; set; }

            public decimal SalvageValue { get; set; }
        }

        private static string ResolveExpiryBand(int daysRemaining)
        {
            if (daysRemaining < 0)
            {
                return "Expired";
            }

            if (daysRemaining <= 30)
            {
                return "Critical (0-30 days)";
            }

            if (daysRemaining <= 90)
            {
                return "Warning (31-90 days)";
            }

            return "Upcoming (90+ days)";
        }

        private static string[] BuildPendingApprovalRow(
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
            return new[]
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
            };
        }

        /// <summary>
        /// Narrows DepartmentIds to the departments in request.Section. An empty list means "all" to every builder, so a
        /// section with no matching department yields the sentinel id -1 (matches nothing) instead of widening to all.
        /// </summary>
        private void ApplySectionFilter(ReportExportRequestVm request)
        {
            // Migration 116: a section includes its sub-groups.
            var expanded = OrganizationSectionService.LoadCatalog(_unitOfWork).ExpandIds(request.Section.Value);
            var sectionIds = _unitOfWork.Repository<Department>().GetAll()
                .Where(x => x.SectionId.HasValue && expanded.Contains(x.SectionId.Value))
                .Select(x => x.Id)
                .Distinct()
                .ToList();
            var effective = DepartmentSectionHelper.IntersectForReport(sectionIds, request.DepartmentIds);

            request.DepartmentIds = effective;
            request.DepartmentId = effective.Count == 1 ? effective[0] : (int?)null;
        }

        private static ReportExportRequestVm CopyForSummary(ReportExportRequestVm request)
        {
            return new ReportExportRequestVm
            {
                ReportType = request.ReportType,
                PeriodPreset = request.PeriodPreset,
                FromDate = request.FromDate,
                ToDate = request.ToDate,
                DepartmentId = request.DepartmentId,
                Section = request.Section,
                CategoryId = request.CategoryId,
                DepartmentIds = request.DepartmentIds == null ? null : new List<int>(request.DepartmentIds),
                CategoryIds = request.CategoryIds == null ? null : new List<int>(request.CategoryIds),
                Status = request.Status,
                SortBy = request.SortBy,
                SortDirection = request.SortDirection,
                CombineLinked = request.CombineLinked,
                ApplicationBaseUrl = request.ApplicationBaseUrl
            };
        }

        private static bool InIds(List<int> ids, int? id)
        {
            return id.HasValue && ids.Contains(id.Value);
        }

        private string BuildFilterSummary(ReportExportRequestVm request)
        {
            var parts = new List<string>();
            if (request.Section.HasValue)
            {
                parts.Add("Section: " + (OrganizationSectionService.LoadCatalog(_unitOfWork).Label(request.Section) ?? "#" + request.Section.Value));
            }

            if (request.DepartmentIds != null && request.DepartmentIds.Count > 0)
            {
                parts.Add((request.DepartmentIds.Count == 1 ? "Department: " : "Departments: ")
                    + string.Join(", ", request.DepartmentIds.Select(id => GradeDisplay.ToYear(ResolveDepartmentName(id)))));
            }

            if (request.CategoryIds != null && request.CategoryIds.Count > 0)
            {
                var categoryRepo = _unitOfWork.Repository<AssetCategory>();
                parts.Add((request.CategoryIds.Count == 1 ? "Category: " : "Categories: ")
                    + string.Join(", ", request.CategoryIds.Select(id =>
                    {
                        var category = categoryRepo.GetById(id);
                        return category == null ? id.ToString() : category.Name;
                    })));
            }

            if (request.Status.HasValue)
            {
                parts.Add("Status: " + request.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(request.SortBy))
            {
                parts.Add("Sort: " + request.SortBy + " " + (request.SortDirection ?? "asc"));
            }

            if (string.Equals((request.ReportType ?? string.Empty).Trim(), LinkedItemsReportKey, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(AssetSubTypeLinkRules.ShouldCombine(request.CombineLinked) ? "Linked items combined" : "Linked items listed separately");
            }

            return parts.Count == 0 ? "All records in scope" : string.Join("; ", parts);
        }

        private static bool IsWithinPeriod(DateTime value, ReportPeriodHelper.DateRange period)
        {
            if (period.From == default(DateTime) && period.To == default(DateTime))
            {
                return true;
            }

            var date = value.Date;
            return date >= period.From && date <= period.To;
        }

        private static string ResolveDepartmentLabel(IDictionary<int, string> departments, int? departmentId)
        {
            if (!departmentId.HasValue)
            {
                return string.Empty;
            }

            string name;
            return departments.TryGetValue(departmentId.Value, out name) ? name : ("Dept #" + departmentId.Value);
        }

        private class ReportBuildContext
        {
            public string Title { get; set; }

            public string Subtitle { get; set; }

            public string ThemeColor { get; set; }

            public string ReportCode { get; set; }

            public string FileStem { get; set; }

            public string PeriodLabel { get; set; }

            public string FilterSummary { get; set; }

            public string FooterNote { get; set; }

            public IList<string> Headers { get; set; }

            public IList<IList<string>> Rows { get; set; }

            /// <summary>Optional, one entry per display row: the asset the row is about (null for a row with no asset). Drives the Photo column.</summary>
            public IList<int?> RowAssetIds { get; set; }

            public IList<string[]> CsvRows { get; set; }

            public IList<ReportStatCard> Stats { get; set; }
        }
    }

    internal static class ReportExportRequestExtensions
    {
        /// <summary>
        /// Folds the legacy single DepartmentId/CategoryId into the multi-select lists (deduped, positive ids only)
        /// so every report builder filters on DepartmentIds/CategoryIds. Empty list = no filter (all), as before.
        /// Department scope is still enforced separately by IDepartmentScope in each builder.
        /// </summary>
        public static void NormalizeMultiSelectFilters(this ReportExportRequestVm request)
        {
            var depts = new List<int>(request.DepartmentIds ?? new List<int>());
            if (request.DepartmentId.HasValue)
            {
                depts.Add(request.DepartmentId.Value);
            }

            var cats = new List<int>(request.CategoryIds ?? new List<int>());
            if (request.CategoryId.HasValue)
            {
                cats.Add(request.CategoryId.Value);
            }

            request.DepartmentIds = depts.Where(x => x > 0).Distinct().ToList();
            request.CategoryIds = cats.Where(x => x > 0).Distinct().ToList();
            request.DepartmentId = request.DepartmentIds.Count == 1 ? request.DepartmentIds[0] : (int?)null;
            request.CategoryId = request.CategoryIds.Count == 1 ? request.CategoryIds[0] : (int?)null;
        }

        public static bool SupportsDateRange(this ReportExportRequestVm request)
        {
            var reportType = (request.ReportType ?? string.Empty).Trim().ToLowerInvariant();
            return reportType != "department-summary" && reportType != ReportService.LinkedItemsReportKey;
        }
    }
}
