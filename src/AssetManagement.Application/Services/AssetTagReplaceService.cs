using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public class AssetTagReplaceService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAssetTagReplaceStore _store;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAuthorizationService _authorization;
        private readonly ICurrentUserContext _currentUser;
        private readonly IAuditWriter _auditWriter;

        public AssetTagReplaceService(
            IUnitOfWork unitOfWork,
            IAssetTagReplaceStore store,
            IDepartmentScopeService departmentScope,
            IOrganizationScopeService organizationScope,
            IAuthorizationService authorization,
            ICurrentUserContext currentUser,
            IAuditWriter auditWriter)
        {
            _unitOfWork = unitOfWork;
            _store = store;
            _departmentScope = departmentScope;
            _organizationScope = organizationScope;
            _authorization = authorization;
            _currentUser = currentUser;
            _auditWriter = auditWriter;
        }

        public Asset GetAssetForReplace(int assetId)
        {
            EnsureCanEdit();
            var organizationId = RequireOrganization();
            var asset = LoadTenantAsset(assetId, organizationId);
            _departmentScope.EnsureCanAccessAsset(asset);
            if (!asset.IsActive || asset.CurrentStatus == AssetStatus.Retired || asset.CurrentStatus == AssetStatus.Disposed)
            {
                throw new BusinessException("This asset cannot take a replacement tag.");
            }

            return asset;
        }

        public IList<AssetTagSpareCandidate> ListSpares(int assetId, string search)
        {
            GetAssetForReplace(assetId);
            var organizationId = RequireOrganization();
            ICollection<int> departmentIds = null;
            var bypass = _departmentScope.BypassesDepartmentScope;
            if (!bypass)
            {
                departmentIds = _departmentScope.ApplyDepartmentScope(_unitOfWork.Repository<Department>().Query())
                    .Where(x => x.OrganizationId == organizationId)
                    .Select(x => x.Id)
                    .ToList();
            }

            return _store.ListSpareTags(organizationId, search, departmentIds, bypass);
        }

        public AssetTagReplaceOutcome Apply(int assetId, int spareAssetId, string typedCurrentTag, string reason, string note)
        {
            var asset = GetAssetForReplace(assetId);
            var organizationId = RequireOrganization();
            if (!AssetTagReplaceRules.CurrentTagMatches(typedCurrentTag, asset.AssetTag))
            {
                throw new BusinessException("Type the current tag to confirm this is the right asset.");
            }

            var reasonError = AssetTagReplaceRules.ValidateReason(reason, note);
            if (reasonError != null)
            {
                throw new BusinessException(reasonError);
            }

            var spare = LoadTenantAsset(spareAssetId, organizationId);
            _departmentScope.EnsureCanAccessAsset(spare);
            var spareDept = spare.DepartmentId.HasValue
                ? _unitOfWork.Repository<Department>().GetById(spare.DepartmentId.Value)
                : null;
            if (spareDept == null || spareDept.OrganizationId != organizationId || !AssetTagReplaceRules.IsSpareRoomName(spareDept.Name))
            {
                throw new BusinessException("Pick a free tag from the Spare Tags room.");
            }

            var outcome = _store.Apply(organizationId, assetId, spareAssetId, typedCurrentTag, _currentUser == null ? null : _currentUser.UserId);
            if (!outcome.Success)
            {
                throw new BusinessException(outcome.Message ?? AssetTagReplaceRules.ConcurrentSpareMessage);
            }

            var reasonText = AssetTagReplaceRules.FormatReasonForAudit(reason, note);
            _auditWriter.Write(
                "Asset.TagReplaced",
                "Asset",
                assetId.ToString(),
                outcome.OldTag,
                outcome.NewTag + " | " + reasonText);
            _auditWriter.Write(
                "Asset.SpareTagUsed",
                "Asset",
                spareAssetId.ToString(),
                outcome.NewTag,
                "Used on asset " + assetId + " | " + reasonText);
            return outcome;
        }

        private void EnsureCanEdit()
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId) || _authorization == null || !_authorization.HasPermission(userId, "Assets.Edit"))
            {
                throw new BusinessException("You do not have permission to replace a tag.");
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
