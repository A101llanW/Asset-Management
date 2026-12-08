using System.Collections.Generic;
using AssetManagement.Application.DTOs;

namespace AssetManagement.Application.Contracts
{
    /// <summary>2026-12-08 asset photo column: reads the photos of many assets in one query.</summary>
    public interface IAssetPhotoRepository
    {
        /// <summary>
        /// The active "Asset photo..." image documents per asset, newest first, at most
        /// <paramref name="maxPerAsset"/> per asset. Only assets and documents of <paramref name="organizationId"/>
        /// are read. Assets without a photo are not in the result.
        /// </summary>
        IDictionary<int, IList<AssetPhotoRef>> FindPhotos(int organizationId, IList<int> assetIds, int maxPerAsset);
    }
}
