using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;

namespace AssetManagement.Application.Services
{
    /// <summary>
    /// 2026-12-08 asset photo column. Every read is limited to the company of the signed-in user
    /// (IOrganizationScopeService); with no company (for example a platform page) nothing is returned.
    /// Only "Asset photo..." images are used: the same type the public scan card already shows.
    /// </summary>
    public class AssetPhotoService : IAssetPhotoService
    {
        private readonly IAssetPhotoRepository _repository;
        private readonly IOrganizationScopeService _organizationScope;

        public AssetPhotoService(IAssetPhotoRepository repository, IOrganizationScopeService organizationScope)
        {
            _repository = repository;
            _organizationScope = organizationScope;
        }

        public IDictionary<int, int> GetPhotoVersions(IEnumerable<int> assetIds)
        {
            var result = new Dictionary<int, int>();
            foreach (var photo in Load(AssetPhotoRules.NormalizeAssetIds(assetIds)).Values)
            {
                result[photo.AssetId] = photo.DocumentId;
            }

            return result;
        }

        public AssetPhotoRef GetPrimaryPhoto(int assetId)
        {
            if (assetId <= 0)
            {
                return null;
            }

            AssetPhotoRef photo;
            return Load(new List<int> { assetId }).TryGetValue(assetId, out photo) ? photo : null;
        }

        private IDictionary<int, AssetPhotoRef> Load(IList<int> assetIds)
        {
            var empty = new Dictionary<int, AssetPhotoRef>();
            if (_repository == null || _organizationScope == null || assetIds == null || assetIds.Count == 0)
            {
                return empty;
            }

            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue || organizationId.Value <= 0)
            {
                return empty;
            }

            var found = _repository.FindPrimaryPhotos(organizationId.Value, assetIds) ?? empty;
            var requested = new HashSet<int>(assetIds);
            return found
                .Where(x => requested.Contains(x.Key) && x.Value != null && x.Value.AssetId == x.Key && AssetPhotoRules.IsServable(x.Value))
                .ToDictionary(x => x.Key, x => x.Value);
        }
    }
}
