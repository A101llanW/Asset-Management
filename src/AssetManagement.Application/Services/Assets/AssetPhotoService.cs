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
    /// 2026-12-08 several photos per asset: an asset can have many photos. The newest one is the list photo;
    /// all of them (newest first) show in the pop-up slideshow.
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
            return GetPhotoSummaries(assetIds).ToDictionary(x => x.Key, x => x.Value.PrimaryDocumentId);
        }

        public IDictionary<int, AssetPhotoSummary> GetPhotoSummaries(IEnumerable<int> assetIds)
        {
            var result = new Dictionary<int, AssetPhotoSummary>();
            foreach (var pair in Load(AssetPhotoRules.NormalizeAssetIds(assetIds)))
            {
                result[pair.Key] = new AssetPhotoSummary
                {
                    AssetId = pair.Key,
                    PrimaryDocumentId = pair.Value[0].DocumentId,
                    PhotoCount = pair.Value.Count
                };
            }

            return result;
        }

        public AssetPhotoRef GetPrimaryPhoto(int assetId)
        {
            return GetPhotos(assetId).FirstOrDefault();
        }

        public IList<AssetPhotoRef> GetPhotos(int assetId)
        {
            if (assetId <= 0)
            {
                return new List<AssetPhotoRef>();
            }

            IList<AssetPhotoRef> photos;
            return Load(new List<int> { assetId }).TryGetValue(assetId, out photos) ? photos : new List<AssetPhotoRef>();
        }

        public AssetPhotoRef GetPhoto(int assetId, int documentId)
        {
            if (documentId <= 0)
            {
                return null;
            }

            return GetPhotos(assetId).FirstOrDefault(x => x.DocumentId == documentId);
        }

        private IDictionary<int, IList<AssetPhotoRef>> Load(IList<int> assetIds)
        {
            var result = new Dictionary<int, IList<AssetPhotoRef>>();
            if (_repository == null || _organizationScope == null || assetIds == null || assetIds.Count == 0)
            {
                return result;
            }

            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue || organizationId.Value <= 0)
            {
                return result;
            }

            var found = _repository.FindPhotos(organizationId.Value, assetIds, AssetPhotoRules.MaxPhotosPerAsset);
            if (found == null)
            {
                return result;
            }

            var requested = new HashSet<int>(assetIds);
            foreach (var pair in found)
            {
                if (!requested.Contains(pair.Key) || pair.Value == null)
                {
                    continue;
                }

                var seen = new HashSet<int>();
                var photos = pair.Value
                    .Where(x => x != null && x.AssetId == pair.Key && AssetPhotoRules.IsServable(x) && seen.Add(x.DocumentId))
                    .Take(AssetPhotoRules.MaxPhotosPerAsset)
                    .ToList();
                if (photos.Count > 0)
                {
                    result[pair.Key] = photos;
                }
            }

            return result;
        }
    }
}
