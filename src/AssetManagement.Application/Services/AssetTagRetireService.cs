using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public class AssetTagRetireService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAssetTagHistoryStore _store;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAuthorizationService _authorization;
        private readonly ICurrentUserContext _currentUser;
        private readonly IAuditWriter _auditWriter;
        private readonly IUserAccountQueryRepository _users;

        public AssetTagRetireService(
            IUnitOfWork unitOfWork,
            IAssetTagHistoryStore store,
            IDepartmentScopeService departmentScope,
            IOrganizationScopeService organizationScope,
            IAuthorizationService authorization,
            ICurrentUserContext currentUser,
            IAuditWriter auditWriter,
            IUserAccountQueryRepository users)
        {
            _unitOfWork = unitOfWork;
            _store = store;
            _departmentScope = departmentScope;
            _organizationScope = organizationScope;
            _authorization = authorization;
            _currentUser = currentUser;
            _auditWriter = auditWriter;
            _users = users;
        }

        public Asset GetAssetForRetire(int assetId)
        {
            EnsurePermission(AssetTagRetireRules.Permission);
            var organizationId = RequireOrganization();
            var asset = LoadTenantAsset(assetId, organizationId);
            _departmentScope.EnsureCanAccessAsset(asset);
            if (!asset.IsActive || asset.CurrentStatus == AssetStatus.Retired || asset.CurrentStatus == AssetStatus.Disposed)
            {
                throw new BusinessException("This asset is already retired or disposed.");
            }

            return asset;
        }

        public AssetTagRetireOutcome Retire(int assetId, string reason, string note, bool confirmed)
        {
            var asset = GetAssetForRetire(assetId);
            var error = AssetTagRetireRules.Validate(reason, note, confirmed);
            if (error != null)
            {
                throw new BusinessException(error);
            }

            var organizationId = RequireOrganization();
            var actorId = _currentUser == null ? null : _currentUser.UserId;
            var actorName = ResolveActorName(actorId, organizationId);
            var outcome = _store.Retire(
                organizationId,
                assetId,
                AssetTagRetireRules.NormalizeReason(reason),
                string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                actorId,
                actorName);
            if (!outcome.Success)
            {
                throw new BusinessException(outcome.Message ?? "The asset could not be retired.");
            }

            _auditWriter.Write(
                "Assets.RetireTag",
                "Asset",
                assetId.ToString(),
                outcome.OriginalTag,
                outcome.ParkedTag + " | " + AssetTagRetireRules.ReasonLabel(reason)
                    + (string.IsNullOrWhiteSpace(note) ? string.Empty : ": " + note.Trim()));
            return outcome;
        }

        public AssetTagRetiredListPage Search(string search, int skip, int take)
        {
            EnsurePermission("Assets.ViewAll");
            return _store.SearchRetired(RequireOrganization(), search, skip, take);
        }

        public AssetTagHistoryRow GetRetired(int assetId)
        {
            EnsurePermission("Assets.View");
            var organizationId = RequireOrganization();
            var row = _store.GetRetired(organizationId, assetId);
            if (row == null)
            {
                return null;
            }

            var asset = _unitOfWork.Repository<Asset>().GetById(assetId);
            if (asset == null || asset.OrganizationId != organizationId)
            {
                return null;
            }

            try
            {
                _departmentScope.EnsureCanAccessAsset(asset);
            }
            catch (BusinessException)
            {
                return null;
            }

            return row;
        }

        public IList<AuditLog> GetRetiredAudit(int assetId)
        {
            var row = GetRetired(assetId);
            if (row == null)
            {
                return new List<AuditLog>();
            }

            var organizationId = RequireOrganization();
            var entityId = assetId.ToString();
            return _unitOfWork.Repository<AuditLog>()
                .Find(x => x.OrganizationId == organizationId && x.EntityType == "Asset" && x.EntityId == entityId)
                .OrderByDescending(x => x.Timestamp)
                .ThenByDescending(x => x.Id)
                .ToList();
        }

        public string ActorDisplay(AuditLog log, int organizationId)
        {
            if (log == null)
            {
                return string.Empty;
            }

            var name = ResolveActorName(log.ActorUserId, organizationId);
            return string.IsNullOrWhiteSpace(name) ? (log.ActorUserId ?? string.Empty) : name;
        }

        private string ResolveActorName(string userId, int organizationId)
        {
            if (string.IsNullOrWhiteSpace(userId) || _users == null)
            {
                return userId;
            }

            var display = _users.GetDisplayById(userId, organizationId);
            if (display == null)
            {
                return userId;
            }

            if (!string.IsNullOrWhiteSpace(display.DisplayName))
            {
                return display.DisplayName;
            }

            return string.IsNullOrWhiteSpace(display.Email) ? userId : display.Email;
        }

        private void EnsurePermission(string code)
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId) || _authorization == null || !_authorization.HasPermission(userId, code))
            {
                throw new BusinessException("You do not have permission to do that.");
            }
        }

        private int RequireOrganization()
        {
            var organizationId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                throw new BusinessException("Organization context is required.");
            }

            return organizationId.Value;
        }

        private Asset LoadTenantAsset(int assetId, int organizationId)
        {
            var asset = _unitOfWork.Repository<Asset>().GetById(assetId);
            if (asset == null || asset.OrganizationId != organizationId)
            {
                throw new BusinessException("Asset not found.");
            }

            return asset;
        }
    }
}
