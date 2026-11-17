using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public static class ApprovalWorkflowHelper
    {
        public const string AllowAdminSelfApprovalSettingKey = "Settings.AllowAdminSelfApproval";

        public static ApprovalProcessConfiguration GetProcessConfiguration(IUnitOfWork unitOfWork, string processCode)
        {
            var settings = ApprovalWorkflowSettingsHelper.ToDictionary(unitOfWork.Repository<SystemSetting>().GetAll());
            var requiresApproval = ApprovalWorkflowSettingsHelper.GetBool(
                settings,
                ApprovalProcessCodes.GetEnabledSettingKey(processCode),
                ApprovalWorkflowSettingsHelper.GetBool(settings, ApprovalProcessCodes.GetLegacyRequireSettingKey(processCode), false));

            return new ApprovalProcessConfiguration
            {
                ProcessCode = processCode,
                DisplayName = ApprovalProcessCodes.GetDisplayName(processCode),
                RequiresApproval = requiresApproval,
                StageRoleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(
                    ApprovalWorkflowSettingsHelper.GetString(settings, ApprovalProcessCodes.GetStageRoleIdsSettingKey(processCode))),
                StageUserIds = ApprovalWorkflowSettingsHelper.ParseStageUserIds(
                    ApprovalWorkflowSettingsHelper.GetString(settings, ApprovalProcessCodes.GetStageUserIdsSettingKey(processCode)))
            };
        }

        public static ApprovalProcessConfiguration GetDepartmentRequisitionConfiguration(
            IUnitOfWork unitOfWork,
            Department department)
        {
            var orgDefault = GetProcessConfiguration(unitOfWork, ApprovalProcessCodes.Purchase);
            if (department == null)
            {
                return orgDefault;
            }

            return DepartmentRequisitionFlowResolver.Resolve(
                department,
                id => unitOfWork.Repository<Department>().GetById(id),
                orgDefault);
        }

        public static ApprovalProcessConfiguration GetAssetProcessConfiguration(IUnitOfWork unitOfWork, Asset asset, string processCode)
        {
            if (asset == null
                || (!string.Equals(processCode, ApprovalProcessCodes.Transfer, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(processCode, ApprovalProcessCodes.Disposal, StringComparison.OrdinalIgnoreCase)))
            {
                return GetProcessConfiguration(unitOfWork, processCode);
            }

            var systemConfig = GetProcessConfiguration(unitOfWork, processCode);
            var requiresApproval = string.Equals(processCode, ApprovalProcessCodes.Transfer, StringComparison.OrdinalIgnoreCase)
                ? asset.RequireTransferApproval
                : asset.RequireDisposalApproval;
            var configuredStages = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(
                string.Equals(processCode, ApprovalProcessCodes.Transfer, StringComparison.OrdinalIgnoreCase)
                    ? asset.TransferApprovalStageRoleIds
                    : asset.DisposalApprovalStageRoleIds);
            var configuredUsers = ApprovalWorkflowSettingsHelper.ParseStageUserIds(
                string.Equals(processCode, ApprovalProcessCodes.Transfer, StringComparison.OrdinalIgnoreCase)
                    ? asset.TransferApprovalStageUserIds
                    : asset.DisposalApprovalStageUserIds);
            var stageRoleIds = configuredStages.Count > 0 ? configuredStages : systemConfig.StageRoleIds;
            var stageUserIds = configuredStages.Count > 0 ? configuredUsers : systemConfig.StageUserIds;

            return new ApprovalProcessConfiguration
            {
                ProcessCode = processCode,
                DisplayName = ApprovalProcessCodes.GetDisplayName(processCode),
                RequiresApproval = requiresApproval,
                StageRoleIds = stageRoleIds,
                StageUserIds = stageUserIds
            };
        }

        public static void EnsureUserCanApprove(
            IUnitOfWork unitOfWork,
            IAuditWriter auditWriter,
            int? approverRoleId,
            bool bypassesApprovalRoleCheck,
            int expectedRoleId,
            string expectedUserId,
            string requesterUserId,
            string actingUserId,
            string processCode,
            StageApproverScope approverScope = null)
        {
            var requester = NormalizeUserId(requesterUserId);
            var actor = NormalizeUserId(actingUserId);
            var isSelfApproval = !string.IsNullOrWhiteSpace(requester)
                && !string.IsNullOrWhiteSpace(actor)
                && string.Equals(requester, actor, StringComparison.OrdinalIgnoreCase);

            // Migration 116: a Section Head stage is approved by the section head (or the permitted deputy) ONLY:
            // no admin bypass, no break-glass, no self-approval, no role holders.
            if (approverScope != null && approverScope.IsSectionStage)
            {
                if (isSelfApproval)
                {
                    throw new BusinessException(GetSelfApprovalMessage(processCode));
                }

                if (!approverScope.Contains(actor))
                {
                    throw new BusinessException(approverScope.BlockedReason
                        ?? "Only the section head (or the deputy, when the section allows it) may approve this stage.");
                }

                return;
            }

            if (isSelfApproval)
            {
                if (!bypassesApprovalRoleCheck || !IsAdminSelfApprovalAllowed(unitOfWork))
                {
                    throw new BusinessException(GetSelfApprovalMessage(processCode));
                }

                WriteBreakGlassAudit(auditWriter, "Approval.SelfApprove", processCode, actor, requester);
                return;
            }

            if (bypassesApprovalRoleCheck)
            {
                if (!string.IsNullOrWhiteSpace(expectedUserId)
                    && !string.Equals(NormalizeUserId(actor), NormalizeUserId(expectedUserId), StringComparison.OrdinalIgnoreCase))
                {
                    WriteBreakGlassAudit(
                        auditWriter,
                        "Approval.UserBypass",
                        processCode,
                        actor,
                        "ExpectedUser:" + expectedUserId);
                }
                else if (!approverRoleId.HasValue || approverRoleId.Value != expectedRoleId)
                {
                    WriteBreakGlassAudit(
                        auditWriter,
                        "Approval.RoleBypass",
                        processCode,
                        actor,
                        "ExpectedRole:" + expectedRoleId);
                }

                return;
            }

            if (!string.IsNullOrWhiteSpace(expectedUserId))
            {
                if (string.IsNullOrWhiteSpace(actor)
                    || !string.Equals(NormalizeUserId(actor), NormalizeUserId(expectedUserId), StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("You are not configured to approve this stage.");
                }

                return;
            }

            // Migration 116: section head / deputy (handled above); kept for any other role-free scope.
            if (approverScope != null && approverScope.BypassesRoleCheck)
            {
                if (!approverScope.Contains(actor))
                {
                    throw new BusinessException(
                        "You are not configured to approve this stage. It is routed to the section head of the request's department.");
                }

                return;
            }

            if (!approverRoleId.HasValue || approverRoleId.Value != expectedRoleId)
            {
                throw new BusinessException("You are not configured to approve this stage.");
            }

            // rel1009e: holding the stage role is not enough; the actor must be in the resolved approver set
            // for this request (its department's holders, else nearest ancestor, else no-department holders,
            // else org-wide). Same resolver as the pending-approval notification.
            if (!IsInApproverScope(approverScope, actor))
            {
                throw new BusinessException(
                    "You are not configured to approve this stage. It is routed to the approvers of the request's department.");
            }
        }

        /// <summary>
        /// True when no scope was supplied (legacy callers), the scope is a named person (checked elsewhere), or
        /// the user is one of the resolved approvers.
        /// </summary>
        public static bool IsInApproverScope(StageApproverScope approverScope, string userId)
        {
            return approverScope == null
                || approverScope.Kind == StageApproverScopeKind.NamedPerson
                || approverScope.Contains(userId);
        }

        /// <summary>Department a transfer is approved under: where the asset is moving FROM (its owner at request time).</summary>
        public static int? ResolveTransferDepartmentId(AssetTransfer transfer, Asset asset)
        {
            if (transfer != null && transfer.FromDepartmentId.HasValue)
            {
                return transfer.FromDepartmentId;
            }

            return asset == null ? null : asset.DepartmentId;
        }

        public static void EnsureUserCanApprove(
            int? approverRoleId,
            bool bypassesApprovalRoleCheck,
            int expectedRoleId,
            string expectedUserId,
            string requesterUserId,
            string actingUserId,
            string processCode)
        {
            EnsureUserCanApprove(
                null,
                null,
                approverRoleId,
                bypassesApprovalRoleCheck,
                expectedRoleId,
                expectedUserId,
                requesterUserId,
                actingUserId,
                processCode);
        }

        public static int GetStageRoleId(IList<int> stageRoleIds, int stageNumber, string processCode)
        {
            if (stageRoleIds == null || stageNumber <= 0 || stageNumber > stageRoleIds.Count)
            {
                throw new BusinessException(GetMisconfiguredWorkflowMessage(processCode));
            }

            return stageRoleIds[stageNumber - 1];
        }

        public static string GetStageUserId(IList<string> stageUserIds, int stageNumber)
        {
            if (stageUserIds == null || stageNumber <= 0 || stageNumber > stageUserIds.Count)
            {
                return null;
            }

            var userId = stageUserIds[stageNumber - 1];
            return string.IsNullOrWhiteSpace(userId) ? null : userId.Trim();
        }

        public static IList<ApprovalDecisionHistoryVm> MapDecisionHistory(
            IEnumerable<ApprovalActionSnapshot> actions,
            IDictionary<int, string> roleLookup)
        {
            return (actions ?? Enumerable.Empty<ApprovalActionSnapshot>())
                .Select(x => new ApprovalDecisionHistoryVm
                {
                    StageNumber = x.StageNumber,
                    RoleName = ApprovalWorkflowSettingsHelper.ResolveRoleName(roleLookup, x.RoleId),
                    ApproverName = x.ApproverUserId,
                    Decision = x.Decision.ToString(),
                    Notes = x.Notes,
                    DecisionDateText = KenyaTimeHelper.FormatUtc(x.DecisionDate, KenyaTimeHelper.ShortTimestampFormat)
                })
                .ToList();
        }

        public static ApprovalActionSnapshot ToSnapshot(
            int stageNumber,
            int roleId,
            string approverUserId,
            ApprovalStatus decision,
            string notes,
            DateTime decisionDate)
        {
            return new ApprovalActionSnapshot
            {
                StageNumber = stageNumber,
                RoleId = roleId,
                ApproverUserId = approverUserId,
                Decision = decision,
                Notes = notes,
                DecisionDate = decisionDate
            };
        }

        public static bool CanUserActOnStage(
            IUnitOfWork unitOfWork,
            string requesterUserId,
            string currentUserId,
            bool bypassesApprovalRoleCheck,
            int? currentRoleId,
            int? stageRoleId,
            string stageUserId = null,
            StageApproverScope approverScope = null)
        {
            var isMine = !string.IsNullOrWhiteSpace(requesterUserId)
                && !string.IsNullOrWhiteSpace(currentUserId)
                && string.Equals(NormalizeUserId(requesterUserId), NormalizeUserId(currentUserId), StringComparison.OrdinalIgnoreCase);

            // Migration 116: Section Head stage = the head / permitted deputy only (never the requester, admins or role holders).
            if (approverScope != null && approverScope.IsSectionStage)
            {
                return !isMine && approverScope.Contains(currentUserId);
            }

            if (isMine)
            {
                return bypassesApprovalRoleCheck && IsAdminSelfApprovalAllowed(unitOfWork);
            }

            if (!string.IsNullOrWhiteSpace(stageUserId))
            {
                return bypassesApprovalRoleCheck
                    || (!string.IsNullOrWhiteSpace(currentUserId)
                        && string.Equals(NormalizeUserId(currentUserId), NormalizeUserId(stageUserId), StringComparison.OrdinalIgnoreCase));
            }

            if (bypassesApprovalRoleCheck)
            {
                return true;
            }

            // A role-free scope (section head) acts regardless of role.
            if (approverScope != null && approverScope.BypassesRoleCheck)
            {
                return approverScope.Contains(currentUserId);
            }

            return stageRoleId.HasValue && currentRoleId.HasValue && stageRoleId.Value == currentRoleId.Value
                && IsInApproverScope(approverScope, currentUserId);
        }

        public static bool CanUserActOnStage(
            string requesterUserId,
            string currentUserId,
            bool bypassesApprovalRoleCheck,
            int? currentRoleId,
            int? stageRoleId,
            string stageUserId = null)
        {
            return CanUserActOnStage(null, requesterUserId, currentUserId, bypassesApprovalRoleCheck, currentRoleId, stageRoleId, stageUserId);
        }

        public static bool ShouldIncludePendingItem(bool bypassesApprovalRoleCheck, bool canAct, bool isMine)
        {
            return bypassesApprovalRoleCheck || canAct || isMine;
        }

        public static bool IsAdminSelfApprovalAllowed(IUnitOfWork unitOfWork)
        {
            if (unitOfWork == null)
            {
                return false;
            }

            var settings = ApprovalWorkflowSettingsHelper.ToDictionary(unitOfWork.Repository<SystemSetting>().GetAll());
            return ApprovalWorkflowSettingsHelper.GetBool(settings, AllowAdminSelfApprovalSettingKey, false);
        }

        private static void WriteBreakGlassAudit(
            IAuditWriter auditWriter,
            string action,
            string processCode,
            string actorUserId,
            string detail)
        {
            if (auditWriter == null)
            {
                return;
            }

            auditWriter.Write(action, "ApprovalWorkflow", processCode, actorUserId, detail);
        }

        private static string NormalizeUserId(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string GetSelfApprovalMessage(string processCode)
        {
            switch (processCode)
            {
                case ApprovalProcessCodes.Transfer:
                    return "The requester cannot approve their own transfer request.";
                case ApprovalProcessCodes.Disposal:
                    return "The requester cannot approve their own disposal request.";
                case ApprovalProcessCodes.Purchase:
                    return "The requester cannot approve their own requisition.";
                default:
                    return "The requester cannot approve their own request.";
            }
        }

        private static string GetMisconfiguredWorkflowMessage(string processCode)
        {
            switch (processCode)
            {
                case ApprovalProcessCodes.Transfer:
                    return "The approval workflow is not configured correctly for this transfer.";
                case ApprovalProcessCodes.Disposal:
                    return "The approval workflow is not configured correctly for this disposal request.";
                case ApprovalProcessCodes.Purchase:
                    return "The approval workflow is not configured correctly for this requisition.";
                default:
                    return "The approval workflow is not configured correctly for this request.";
            }
        }

        /// <summary>
        /// 2026-10-29 (#7): a requisition approver may open (read-only) an asset tagged on the requisition (header target
        /// asset or a line's TargetAssetId) when they have recorded a decision on it, or it is pending and they can act
        /// on its current stage (same resolver as PurchaseRequestService.IsCurrentStageApprover). No break-glass bypass.
        /// </summary>
        public static bool CanViewAssetTaggedOnRequisitionApproval(
            IUnitOfWork unitOfWork,
            IUserService userService,
            string userId,
            Asset asset)
        {
            if (unitOfWork == null || userService == null || asset == null || string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            var assetId = asset.Id;
            var requestIds = unitOfWork.Repository<PurchaseRequestLine>()
                .Find(x => x.TargetAssetId == assetId && x.IsActive)
                .Select(x => x.PurchaseRequestId)
                .ToList();
            requestIds.AddRange(unitOfWork.Repository<PurchaseRequest>()
                .Find(x => x.TargetAssetId == assetId && x.IsActive)
                .Select(x => x.Id)
                .ToList());
            requestIds = requestIds.Distinct().ToList();
            if (requestIds.Count == 0)
            {
                return false;
            }

            var normalizedUserId = NormalizeUserId(userId);
            var hasActed = unitOfWork.Repository<PurchaseApprovalAction>()
                .Find(x => requestIds.Contains(x.PurchaseRequestId) && x.IsActive)
                .ToList()
                .Any(x => string.Equals(NormalizeUserId(x.ApproverUserId), normalizedUserId, StringComparison.OrdinalIgnoreCase));
            if (hasActed)
            {
                return true;
            }

            var user = userService.GetById(userId);
            if (user == null || !user.IsActive)
            {
                return false;
            }

            foreach (var requestId in requestIds)
            {
                var request = unitOfWork.Repository<PurchaseRequest>().GetById(requestId);
                if (request == null || !request.IsActive || request.ApprovalStatus != ApprovalStatus.Pending)
                {
                    continue;
                }

                var stageNumber = request.CurrentApprovalStage <= 0 ? 1 : request.CurrentApprovalStage;
                var stageRoleId = ApprovalWorkflowSettingsHelper.TryGetCurrentStageRoleId(request.ApprovalStageRoleIds, stageNumber);
                var stageUserId = ApprovalWorkflowSettingsHelper.TryGetCurrentStageUserId(request.ApprovalStageUserIds, stageNumber);
                if (!stageRoleId.HasValue && string.IsNullOrWhiteSpace(stageUserId))
                {
                    continue;
                }

                if (CanUserActOnStage(
                        null,
                        request.RequestedById,
                        userId,
                        false,
                        user.RoleId,
                        stageRoleId,
                        stageUserId,
                        StageApproverScopeResolver.ResolveFor(
                            unitOfWork,
                            userService,
                            stageRoleId,
                            stageUserId,
                            request.DepartmentId,
                            CatalogRequisitionFlowResolver.IsCatalogSource(request.ApprovalFlowSource))))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool CanAccessAssetForPendingApproval(
            IUnitOfWork unitOfWork,
            IUserService userService,
            string userId,
            Asset asset,
            bool bypassesApprovalRoleCheck = false)
        {
            if (unitOfWork == null || userService == null || asset == null || string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            var user = userService.GetById(userId);
            if (user == null || !user.RoleId.HasValue)
            {
                return false;
            }

            var pendingTransfer = unitOfWork.Repository<AssetTransfer>()
                .Find(x => x.AssetId == asset.Id && x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .FirstOrDefault();
            var resolver = StageApproverScopeResolver.Create(unitOfWork, userService);
            if (pendingTransfer != null)
            {
                return CanUserActOnPendingTransfer(
                    pendingTransfer,
                    userId,
                    user.RoleId,
                    bypassesApprovalRoleCheck,
                    resolver,
                    ResolveTransferDepartmentId(pendingTransfer, asset));
            }

            var pendingDisposal = unitOfWork.Repository<DisposalRecord>()
                .Find(x => x.AssetId == asset.Id && x.ApprovalStatus == ApprovalStatus.Pending && x.IsActive)
                .FirstOrDefault();
            if (pendingDisposal != null)
            {
                return CanUserActOnPendingDisposal(
                    pendingDisposal,
                    userId,
                    user.RoleId,
                    bypassesApprovalRoleCheck,
                    resolver,
                    asset.DepartmentId);
            }

            return false;
        }

        public static bool CanAccessAssetForReceiving(IUnitOfWork unitOfWork, string userId, Asset asset)
        {
            if (unitOfWork == null || asset == null || string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            return unitOfWork.Repository<AssetReceiving>()
                .Find(x => x.AssetId == asset.Id && x.IsActive && x.ReceivedById == userId)
                .Any();
        }

        private static bool CanUserActOnPendingTransfer(
            AssetTransfer pending,
            string userId,
            int? roleId,
            bool bypassesApprovalRoleCheck,
            StageApproverScopeResolver resolver,
            int? requestDepartmentId)
        {
            var stageRoleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(pending.ApprovalStageRoleIds);
            if (stageRoleIds == null || stageRoleIds.Count == 0)
            {
                return false;
            }

            var stageUserIds = ApprovalWorkflowSettingsHelper.ParseStageUserIds(pending.ApprovalStageUserIds);
            var stageNumber = pending.CurrentApprovalStage <= 0 ? 1 : pending.CurrentApprovalStage;
            if (stageNumber <= 0 || stageNumber > stageRoleIds.Count)
            {
                return false;
            }

            var stageRoleId = stageRoleIds[stageNumber - 1];
            var stageUserId = GetStageUserId(stageUserIds, stageNumber);
            return CanUserActOnStage(
                null,
                pending.RequestedById,
                userId,
                bypassesApprovalRoleCheck,
                roleId,
                stageRoleId,
                stageUserId,
                resolver == null ? null : resolver.Resolve(stageRoleId, stageUserId, requestDepartmentId));
        }

        private static bool CanUserActOnPendingDisposal(
            DisposalRecord pending,
            string userId,
            int? roleId,
            bool bypassesApprovalRoleCheck,
            StageApproverScopeResolver resolver,
            int? requestDepartmentId)
        {
            var stageRoleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(pending.ApprovalStageRoleIds);
            if (stageRoleIds == null || stageRoleIds.Count == 0)
            {
                return false;
            }

            var stageUserIds = ApprovalWorkflowSettingsHelper.ParseStageUserIds(pending.ApprovalStageUserIds);
            var stageNumber = pending.CurrentApprovalStage <= 0 ? 1 : pending.CurrentApprovalStage;
            if (stageNumber <= 0 || stageNumber > stageRoleIds.Count)
            {
                return false;
            }

            var stageRoleId = stageRoleIds[stageNumber - 1];
            var stageUserId = GetStageUserId(stageUserIds, stageNumber);
            return CanUserActOnStage(
                null,
                pending.RequestedById,
                userId,
                bypassesApprovalRoleCheck,
                roleId,
                stageRoleId,
                stageUserId,
                resolver == null ? null : resolver.Resolve(stageRoleId, stageUserId, requestDepartmentId));
        }
    }

    public struct ApprovalActionSnapshot
    {
        public int StageNumber { get; set; }

        public int RoleId { get; set; }

        public string ApproverUserId { get; set; }

        public ApprovalStatus Decision { get; set; }

        public string Notes { get; set; }

        public DateTime DecisionDate { get; set; }
    }
}
