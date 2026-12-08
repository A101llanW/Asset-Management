using System.Collections.Generic;
using AssetManagement.Application.DTOs;

namespace AssetManagement.Application.Contracts
{
    /// <summary>2026-12-08 asset photo column: reads the list photo of many assets in one query.</summary>
    public interface IAssetPhotoRepository
    {
        /// <summary>
        /// The newest active "Asset photo..." image document per asset. Only assets and documents of
        /// <paramref name="organizationId"/> are read. Assets without a photo are not in the result.
        /// </summary>
        IDictionary<int, AssetPhotoRef> FindPrimaryPhotos(int organizationId, IList<int> assetIds);
    }
}
