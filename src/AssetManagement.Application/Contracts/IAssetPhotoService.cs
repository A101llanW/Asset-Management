using System.Collections.Generic;
using AssetManagement.Application.DTOs;

namespace AssetManagement.Application.Contracts
{
    /// <summary>2026-12-08 asset photo column: company-scoped access to the list photo of assets.</summary>
    public interface IAssetPhotoService
    {
        /// <summary>Asset id to photo version (the document id) for the assets that have a photo. Current company only.</summary>
        IDictionary<int, int> GetPhotoVersions(IEnumerable<int> assetIds);

        /// <summary>The list photo of one asset in the current company, or null.</summary>
        AssetPhotoRef GetPrimaryPhoto(int assetId);
    }
}
