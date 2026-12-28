using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public class AssignmentService : IAssignmentService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuditWriter _auditWriter;
        private readonly ICurrentUserContext _currentUser;
        private readonly IUserService _userService;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IAssetWorkflowGuard _workflowGuard;
        private readonly IOperationsQueryRepository _operationsQueryRepository;
        private readonly IOrganizationScopeService _organizationScope;

        public AssignmentService(
            IUnitOfWork unitOfWork,
            IAuditWriter auditWriter,
            IUserService userService,
            IDepartmentScopeService departmentScope,
            IAssetWorkflowGuard workflowGuard,
            IOperationsQueryRepository operationsQueryRepository,
            IOrganizationScopeService organizationScope,
            ICurrentUserContext currentUser = null)
        {
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _auditWriter = auditWriter;
            _userService = userService;
            _departmentScope = departmentScope;
            _workflowGuard = workflowGuard;
            _operationsQueryRepository = operationsQueryRepository;
            _organizationScope = organizationScope;
        }

        public AssignmentListPageVm GetAssignmentListPage(AssignmentFilterVm filter, string sort, string direction, int page, int pageSize)
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                return new AssignmentListPageVm
                {
                    Items = new List<AssignmentListVm>(),
                    TotalCount = 0,
                    Page = 1,
                    PageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 100)
                };
            }

            var bypassDepartmentScope = _departmentScope.BypassesDepartmentScope;
            int? departmentId = null;
            var denyDepartmentScope = false;
            if (!bypassDepartmentScope)
            {
                departmentId = _departmentScope.ScopedDepartmentId;
                denyDepartmentScope = !departmentId.HasValue;
            }

            return _operationsQueryRepository.GetAssignmentListPage(
                filter,
                sort,
                direction,
                page,
                pageSize,
                organizationId.Value,
                departmentId,
                bypassDepartmentScope,
                denyDepartmentScope);
        }

        public IEnumerable<AssetAssignmentVm> GetByAsset(int assetId)
        {
            var asset = _unitOfWork.Repository<Asset>().GetById(assetId);
            if (asset != null)
            {
                _departmentScope.EnsureCanAccessAsset(asset);
            }

            return _unitOfWork.Repository<AssetAssignment>().Find(x => x.AssetId == assetId)
                .OrderByDescending(x => x.AssignedDate)
                .Select(x => new AssetAssignmentVm
                {
                    AssetId = x.AssetId,
                    ToDepartmentId = x.ToDepartmentId,
                    ToUserId = x.ToUserId,
                    AssignmentType = x.AssignmentType.ToString(),
                    AssignedDate = x.AssignedDate,
                    ExpectedReturnDate = x.ExpectedReturnDate,
                    ConditionBeforeHandover = x.ConditionBeforeHandover,
                    AccessoriesHandedOver = x.AccessoriesHandedOver,
                    HandoverNotes = x.HandoverNotes,
                    HandedOverById = x.HandedOverById,
                    ReceivedById = x.ReceivedById
                })
                .ToList();
        }

        public void Assign(AssetAssignmentVm model)
        {
            AssetAssignment assignment = null;
            _unitOfWork.ExecuteInTransaction(() => { assignment = AssignWithoutSave(model); });
            RecordAssignmentAudit(assignment, model.AssetId);
        }

        public void RecordAssignmentAudit(AssetAssignment assignment, int assetId)
        {
            if (assignment == null || _auditWriter == null)
            {
                return;
            }

            _auditWriter.Write("Assets.Assign", nameof(AssetAssignment), assignment.Id.ToString(), null, assetId.ToString());
        }

        public AssetAssignment AssignWithoutSave(AssetAssignmentVm model)
        {
            if (model == null)
            {
                throw new BusinessException("Assignment request is required.");
            }

            _workflowGuard.EnsureNoBlockingWorkflow(model.AssetId);

            var asset = _unitOfWork.Repository<Asset>().GetById(model.AssetId);
            if (asset == null || !asset.IsActive)
            {
                throw new BusinessException("Asset not found.");
            }

            _departmentScope.EnsureCanAccessAsset(asset);

            if (!AssetCustodyRules.CanAssign(asset.CurrentStatus))
            {
                throw new BusinessException(AssetCustodyRules.GetAssignBlockedMessage(asset.CurrentStatus));
            }

            ValidateConditionBeforeHandover(model.ConditionBeforeHandover);

            var toUserId = NormalizeId(model.ToUserId);
            var handedOverById = NormalizeId(model.HandedOverById);
            var receivedById = NormalizeId(model.ReceivedById);
            var assignedDate = model.AssignedDate == default(DateTime)
                ? DateTime.UtcNow
                : KenyaTimeHelper.LocalDateInputToUtc(model.AssignedDate);
            var type = ParseAssignmentType(model.AssignmentType);
            if (string.IsNullOrWhiteSpace(toUserId) && !model.ToDepartmentId.HasValue)
            {
                throw new BusinessException("Assignment requires a target user or department.");
            }

            if (type == AssignmentType.Temporary && !model.ExpectedReturnDate.HasValue)
            {
                throw new BusinessException("Temporary assignments must have expected return date.");
            }

            if (type == AssignmentType.Temporary
                && model.ExpectedReturnDate.HasValue
                && model.ExpectedReturnDate.Value.Date <= KenyaTimeHelper.FromUtc(assignedDate).Date)
            {
                throw new BusinessException("Expected return date must be later than assignment date.");
            }

            if (type == AssignmentType.DepartmentPool && !model.ToDepartmentId.HasValue)
            {
                throw new BusinessException("Department pool assignment requires a target department.");
            }

            if (!string.IsNullOrWhiteSpace(toUserId)
                && string.Equals(asset.CurrentCustodianId, toUserId, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException("Asset is already assigned to the selected user.");
            }

            var disposition = CrossDepartmentDisposition.Normalize(model.DepartmentDisposition);
            var isCrossDeptPerson = CrossDepartmentDisposition.IsCrossDepartmentPerson(
                asset.DepartmentId,
                model.ToDepartmentId,
                toUserId);
            // Cross-department recipient with no explicit Move/Keep choice: keep the current department (see ResolveEffectiveDepartmentId).

            // Validate person against the selected/teacher department on the form.
            var allowOrgLevelCustodian = model.AllowOrgLevelCustodianForBatchAssign;
            EnsureUserBelongsToDepartment(toUserId, model.ToDepartmentId, allowOrgLevelCustodian);
            EnsureUserBelongsToDepartment(receivedById, model.ToDepartmentId, false);

            // rel1009h: a pool into a sub-department/department follows Move/Keep too (Keep = no silent move).
            var targetDepartment = model.ToDepartmentId.HasValue
                ? _unitOfWork.Repository<Department>().GetById(model.ToDepartmentId.Value)
                : null;
            var targetKind = targetDepartment == null ? (DepartmentKind?)null : targetDepartment.DepartmentKind;
            var isCrossDeptPool = CrossDepartmentDisposition.IsCrossDepartmentPool(
                asset.DepartmentId,
                model.ToDepartmentId,
                toUserId,
                targetKind);
            var effectiveDepartmentId = CrossDepartmentDisposition.ResolveEffectiveDepartmentId(
                asset.DepartmentId,
                model.ToDepartmentId,
                toUserId,
                disposition,
                targetKind);
            EnsureDepartmentMoveAllowed(asset.DepartmentId, effectiveDepartmentId);

            var assignment = new AssetAssignment
            {
                AssetId = model.AssetId,
                // A kept cross-department pool still records the department it is pooled for.
                ToDepartmentId = isCrossDeptPool ? model.ToDepartmentId : effectiveDepartmentId,
                ToUserId = toUserId,
                AssignmentType = type,
                AssignedDate = assignedDate,
                ExpectedReturnDate = type == AssignmentType.Temporary ? model.ExpectedReturnDate : null,
                ConditionBeforeHandover = NormalizeText(model.ConditionBeforeHandover),
                AccessoriesHandedOver = NormalizeText(model.AccessoriesHandedOver),
                HandoverNotes = NormalizeText(model.HandoverNotes),
                HandedOverById = handedOverById,
                ReceivedById = receivedById,
                RecipientAcknowledged = true,
                AcknowledgedAt = assignedDate,
                CreatedAt = DateTime.UtcNow
            };

            _unitOfWork.Repository<AssetAssignment>().Add(assignment);

            var custody = new AssetCustodyEvent
            {
                AssetId = model.AssetId,
                ActionType = CustodyActionType.Assigned,
                // Timeline time is when the handover was recorded; the picked day stays on AssignedDate.
                ActionDate = DateTime.UtcNow,
                FromUserId = asset.CurrentCustodianId,
                ToUserId = toUserId,
                FromDepartmentId = asset.DepartmentId,
                ToDepartmentId = effectiveDepartmentId,
                ConditionBefore = NormalizeText(model.ConditionBeforeHandover),
                ConditionAfter = NormalizeText(model.ConditionBeforeHandover),
                Notes = NormalizeText(model.HandoverNotes),
                CreatedAt = DateTime.UtcNow
            };
            _unitOfWork.Repository<AssetCustodyEvent>().Add(custody);
            AssetMovementRecorder.FromCustodyEvent(_unitOfWork, asset, custody, AssetMovementType.Assign, _currentUser == null ? null : _currentUser.UserId);

            // Department-only assign: leave CurrentCustodianId null intentionally (status Assigned = department pool).
            asset.CurrentCustodianId = toUserId;
            if (effectiveDepartmentId.HasValue
                && !(isCrossDeptPerson && disposition == CrossDepartmentDisposition.Keep))
            {
                asset.DepartmentId = effectiveDepartmentId.Value;
            }
            asset.CurrentStatus = AssetStatus.Assigned;
            asset.UpdatedAt = DateTime.UtcNow;
            _unitOfWork.Repository<Asset>().Update(asset);
            return assignment;
        }

        public BatchAssignResultVm BatchAssign(BatchAssignRequestVm request)
        {
            if (request == null)
            {
                throw new BusinessException("Batch assignment request is required.");
            }

            var items = request.Items ?? new List<BatchAssignItemVm>();
            if (items.Count == 0)
            {
                throw new BusinessException("Select at least one asset to assign.");
            }

            var rowResults = new List<BatchAssignRowResultVm>();
            var processed = 0;
            var skipped = 0;

            foreach (var item in items)
            {
                var assetTag = ResolveAssetTag(item?.AssetId ?? 0);
                if (item == null || item.AssetId <= 0)
                {
                    skipped++;
                    rowResults.Add(new BatchAssignRowResultVm
                    {
                        AssetId = item?.AssetId ?? 0,
                        AssetTag = assetTag,
                        Success = false,
                        Message = "Asset is required."
                    });
                    continue;
                }

                // rel1009h: like single Assign, a custodian is only required when no department/room is chosen;
                // otherwise a row without a custodian becomes a department pool assignment.
                var isPoolRow = string.IsNullOrWhiteSpace(item.ToUserId);
                if (isPoolRow && !request.ToDepartmentId.HasValue)
                {
                    skipped++;
                    rowResults.Add(new BatchAssignRowResultVm
                    {
                        AssetId = item.AssetId,
                        AssetTag = assetTag,
                        Success = false,
                        Message = "Select a custodian for this asset, or choose a department or room to assign it as a department pool."
                    });
                    continue;
                }

                try
                {
                    AssetAssignment assignment = null;
                    var asset = _unitOfWork.Repository<Asset>().GetById(item.AssetId);
                    if (asset == null || !asset.IsActive)
                    {
                        throw new BusinessException("Asset not found.");
                    }

                    assetTag = asset.AssetTag;
                    var recipient = isPoolRow ? null : _userService.GetById(item.ToUserId);
                    var model = new AssetAssignmentVm
                    {
                        AssetId = item.AssetId,
                        ToUserId = isPoolRow ? null : item.ToUserId,
                        ToDepartmentId = isPoolRow
                            ? (request.ToDepartmentId ?? asset.DepartmentId)
                            : ResolveBatchAssignToDepartmentId(request.ToDepartmentId, recipient, asset.DepartmentId),
                        DepartmentDisposition = request.DepartmentDisposition,
                        HandedOverById = request.HandedOverById,
                        AssignmentType = (isPoolRow ? AssignmentType.DepartmentPool : AssignmentType.Permanent).ToString(),
                        AssignedDate = DateTime.UtcNow,
                        ConditionBeforeHandover = asset.Condition.ToString(),
                        HandoverNotes = request.HandoverNotes,
                        AllowOrgLevelCustodianForBatchAssign = !isPoolRow
                    };

                    _unitOfWork.ExecuteInTransaction(() => { assignment = AssignWithoutSave(model); });
                    RecordAssignmentAudit(assignment, item.AssetId);
                    processed++;
                    rowResults.Add(new BatchAssignRowResultVm
                    {
                        AssetId = item.AssetId,
                        AssetTag = assetTag,
                        Success = true,
                        Message = isPoolRow ? "Assigned as a department pool (no custodian)." : "Assigned successfully."
                    });
                }
                catch (BusinessException ex)
                {
                    skipped++;
                    rowResults.Add(new BatchAssignRowResultVm
                    {
                        AssetId = item.AssetId,
                        AssetTag = assetTag,
                        Success = false,
                        Message = ex.Message
                    });
                }
            }

            return new BatchAssignResultVm
            {
                ProcessedCount = processed,
                SkippedCount = skipped,
                Rows = rowResults
            };
        }

        private string ResolveAssetTag(int assetId)
        {
            if (assetId <= 0)
            {
                return null;
            }

            var asset = _unitOfWork.Repository<Asset>().GetById(assetId);
            return asset?.AssetTag;
        }

        /// <summary>
        /// Batch assign: when the page department is blank, org-level custodians keep the asset's
        /// department (null selected department skips membership check; Keep is the default).
        /// </summary>
        private static int? ResolveBatchAssignToDepartmentId(int? requestDepartmentId, UserVm recipient, int? assetDepartmentId)
        {
            if (requestDepartmentId.HasValue)
            {
                return requestDepartmentId;
            }

            if (recipient != null && recipient.DepartmentId.HasValue)
            {
                return recipient.DepartmentId;
            }

            if (recipient != null && !recipient.DepartmentId.HasValue)
            {
                return null;
            }

            return assetDepartmentId;
        }

        private void EnsureUserBelongsToDepartment(string userId, int? departmentId)
        {
            EnsureUserBelongsToDepartment(userId, departmentId, false);
        }

        private void EnsureUserBelongsToDepartment(string userId, int? departmentId, bool allowOrgLevelCustodianForBatchAssign)
        {
            if (string.IsNullOrWhiteSpace(userId) || !departmentId.HasValue)
            {
                return;
            }

            var user = _userService.GetById(userId);
            if (user == null || !user.IsActive)
            {
                throw new BusinessException("Selected user was not found or is inactive.");
            }

            if (!user.DepartmentId.HasValue && allowOrgLevelCustodianForBatchAssign)
            {
                return;
            }

            if (!user.DepartmentId.HasValue || user.DepartmentId.Value != departmentId.Value)
            {
                // rel1009g: the Class teacher / Room custodian of the target is its person in charge even when their
                // profile department is elsewhere (custodians are only required to be in the organization).
                var target = _unitOfWork.Repository<Department>().GetById(departmentId.Value);
                var pic = target == null
                    ? null
                    : (target.DepartmentKind == DepartmentKind.Class ? target.ClassTeacherUserId
                        : target.DepartmentKind == DepartmentKind.Room ? target.RoomCustodianUserId : null);
                if (string.IsNullOrWhiteSpace(pic) || !string.Equals(pic.Trim(), userId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("Selected user does not belong to the target department.");
                }
            }
        }

        private static AssignmentType ParseAssignmentType(string assignmentType)
        {
            if (string.IsNullOrWhiteSpace(assignmentType))
            {
                return AssignmentType.Permanent;
            }

            AssignmentType parsed;
            if (!Enum.TryParse(assignmentType, true, out parsed))
            {
                throw new BusinessException("Invalid assignment type.");
            }

            return parsed;
        }

        private static void ValidateConditionBeforeHandover(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
            {
                return;
            }

            AssetCondition parsed;
            if (!Enum.TryParse(condition, true, out parsed) || !Enum.IsDefined(typeof(AssetCondition), parsed))
            {
                throw new BusinessException("Select a valid condition before handover.");
            }
        }

        private static string NormalizeId(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string NormalizeText(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        /// <summary>Move/Keep "Move" (or a department-pool target) must still be an allowed move under AssetMoveRules.</summary>
        private void EnsureDepartmentMoveAllowed(int? fromDepartmentId, int? toDepartmentId)
        {
            if (!fromDepartmentId.HasValue || fromDepartmentId.Value <= 0 || !toDepartmentId.HasValue || toDepartmentId.Value == fromDepartmentId.Value)
            {
                return;
            }

            var repo = _unitOfWork.Repository<Department>();
            var from = repo.GetById(fromDepartmentId.Value);
            var to = repo.GetById(toDepartmentId.Value);
            if (to == null)
            {
                throw new BusinessException("Target department not found.");
            }

            // rel1009h: assignment-target rule (top-level departments allowed); see AssetMoveRules.IsAllowedAssignmentTarget.
            AssetMoveRules.EnsureAssignmentTarget(
                from == null ? (DepartmentKind?)null : from.DepartmentKind,
                from != null && !from.ParentDepartmentId.HasValue,
                to.DepartmentKind,
                !to.ParentDepartmentId.HasValue);
        }
    }
}
