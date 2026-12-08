using System.Collections.Generic;
using AssetManagement.Application.DTOs;

namespace AssetManagement.Application.Contracts
{
    /// <summary>2026-12-08 asset photo column: company-scoped access to the photos of assets.</summary>
    public interface IAssetPhotoService
    {
        /// <summary>Asset id to photo version (the primary document id) for the assets that have a photo. Current company only.</summary>
        IDictionary<int, int> GetPhotoVersions(IEnumerable<int> assetIds);

        /// <summary>Asset id to primary photo and photo count, for the assets that have a photo. Current company only.</summary>
        IDictionary<int, AssetPhotoSummary> GetPhotoSummaries(IEnumerable<int> assetIds);

        /// <summary>The list photo (the newest photo) of one asset in the current company, or null.</summary>
        AssetPhotoRef GetPrimaryPhoto(int assetId);

        /// <summary>All photos of one asset in the current company, newest first. Empty when there are none.</summary>
        IList<AssetPhotoRef> GetPhotos(int assetId);

        /// <summary>One photo of one asset in the current company, or null when the document is not a photo of that asset.</summary>
        AssetPhotoRef GetPhoto(int assetId, int documentId);
    }
}
