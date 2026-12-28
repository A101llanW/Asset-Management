using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public class ReturnService : IReturnService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuditWriter _auditWriter;
        private readonly ICurrentUserContext _currentUser;
        private readonly IUserService _userService;
        private readonly IAssetWorkflowGuard _workflowGuard;
        private readonly IAuthorizationService _authorizationService;
        private readonly IDepartmentScopeService _departmentScope;

        public ReturnService(
            IUnitOfWork unitOfWork,
            IAuditWriter auditWriter,
            IUserService userService,
            IAssetWorkflowGuard workflowGuard,
            ICurrentUserContext currentUser = null,
            IAuthorizationService authorizationService = null,
            IDepartmentScopeService departmentScope = null)
        {
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _auditWriter = auditWriter;
            _userService = userService;
            _workflowGuard = workflowGuard;
            _authorizationService = authorizationService;
            _departmentScope = departmentScope;
        }

        public void ReturnAsset(AssetReturnVm model)
        {
            if (model == null)
            {
                throw new BusinessException("Return request is required.");
            }

            var asset = _unitOfWork.Repository<Asset>().GetById(model.AssetId);
            if (asset == null || !asset.IsActive)
            {
                throw new BusinessException("Asset not found.");
            }

            EnsureReturnAuthorized(asset);

            if (asset.CurrentStatus == AssetStatus.Disposed || asset.CurrentStatus == AssetStatus.Retired)
            {
                throw new BusinessException("Disposed or retired assets cannot be returned.");
            }

            if (asset.CurrentStatus != AssetStatus.Assigned && asset.CurrentStatus != AssetStatus.UnderMaintenance)
            {
                throw new BusinessException("Only assigned or under-maintenance assets can be returned.");
            }

            _workflowGuard.EnsureNoBlockingWorkflow(model.AssetId);

            var returnedById = NormalizeId(model.ReturnedById) ?? NormalizeId(asset.CurrentCustodianId);
            var receivedById = NormalizeId(model.ReceivedById);
            // rel1009h: a room/pool-only assignment has no custodian, so "Returned By" is optional
            // there; when supplied it may be any active user in the organisation.
            if (string.IsNullOrWhiteSpace(asset.CurrentCustodianId) && !string.IsNullOrWhiteSpace(returnedById))
            {
                var returningUser = _userService.GetById(returnedById);
                if (returningUser == null || !returningUser.IsActive)
                {
                    throw new BusinessException("Selected returning user was not found or is inactive.");
                }
            }

            if (!string.IsNullOrWhiteSpace(asset.CurrentCustodianId)
                && !string.IsNullOrWhiteSpace(model.ReturnedById)
                && !string.Equals(returnedById, asset.CurrentCustodianId, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException("Returned by user does not match current custodian.");
            }

            if (!string.IsNullOrWhiteSpace(receivedById)
                && asset.DepartmentId.HasValue
                && asset.DepartmentId.Value > 0)
            {
                EnsureUserBelongsToDepartment(receivedById, asset.DepartmentId.Value);
            }

            ValidateReturnCondition(model.ReturnCondition);

            var returnDate = model.ReturnDate == default(DateTime)
                ? DateTime.UtcNow
                : KenyaTimeHelper.LocalDateInputToUtc(model.ReturnDate);
            var returnRecord = new AssetReturn
            {
                AssetId = model.AssetId,
                ReturnedById = returnedById,
                ReceivedById = receivedById,
                ReturnDate = returnDate,
                ReturnCondition = NormalizeText(model.ReturnCondition),
                MissingAccessories = model.MissingAccessories,
                DamageNotes = NormalizeText(model.DamageNotes),
                Notes = NormalizeText(model.Notes),
                CreatedAt = DateTime.UtcNow
            };

            _unitOfWork.Repository<AssetReturn>().Add(returnRecord);
            var returnEvent = new AssetCustodyEvent
            {
                AssetId = model.AssetId,
                ActionType = CustodyActionType.Returned,
                // Timeline time is when the return was recorded; the picked day stays on ReturnDate.
                ActionDate = DateTime.UtcNow,
                FromUserId = returnedById,
                FromDepartmentId = asset.DepartmentId,
                ToDepartmentId = asset.DepartmentId,
                ConditionAfter = NormalizeText(model.ReturnCondition),
                Notes = NormalizeText(model.Notes),
                CreatedAt = DateTime.UtcNow
            };
            _unitOfWork.Repository<AssetCustodyEvent>().Add(returnEvent);
            AssetMovementRecorder.FromCustodyEvent(_unitOfWork, asset, returnEvent, AssetMovementType.Return, _currentUser == null ? null : _currentUser.UserId);

            asset.CurrentCustodianId = null;
            asset.CurrentStatus = AssetStatus.Returned;
            asset.UpdatedAt = DateTime.UtcNow;
            _unitOfWork.Repository<Asset>().Update(asset);

            _unitOfWork.SaveChanges();
            _auditWriter.Write("Assets.Return", nameof(AssetReturn), returnRecord.Id.ToString(), null, returnRecord.AssetId.ToString());
        }

        private static void ValidateReturnCondition(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
            {
                throw new BusinessException("Return condition is required.");
            }

            AssetCondition parsed;
            if (!Enum.TryParse(condition, true, out parsed) || !Enum.IsDefined(typeof(AssetCondition), parsed))
            {
                throw new BusinessException("Select a valid return condition.");
            }
        }

        private void EnsureUserBelongsToDepartment(string userId, int departmentId)
        {
            var user = _userService.GetById(userId);
            if (user == null || !user.IsActive)
            {
                throw new BusinessException("Selected user was not found or is inactive.");
            }

            if (!user.DepartmentId.HasValue || user.DepartmentId.Value != departmentId)
            {
                throw new BusinessException("Receiving user must belong to the asset's department.");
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

        private void EnsureReturnAuthorized(Asset asset)
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (_authorizationService == null
                || string.IsNullOrWhiteSpace(userId)
                || !_authorizationService.HasPermission(userId, "Assets.Return"))
            {
                throw new BusinessException("You do not have permission to return assets.");
            }

            if (_departmentScope == null)
            {
                throw new BusinessException("Asset is outside your department scope.");
            }

            _departmentScope.EnsureCanAccessAsset(asset);
        }
    }
}
