using System;

namespace AssetManagement.Application.DTOs
{
    /// <summary>
    /// 2026-12-08 asset photo column: the photo shown for an asset in lists. It is the newest active
    /// "Asset photo..." document (an image) of the asset, in the same company as the asset.
    /// </summary>
    public class AssetPhotoRef
    {
        public int AssetId { get; set; }

        /// <summary>AssetDocument.Id. Also the cache version of the photo URLs (a new upload gives a new id).</summary>
        public int DocumentId { get; set; }

        public string FilePath { get; set; }

        public string ContentType { get; set; }

        public string DocumentType { get; set; }

        public DateTime UploadedAt { get; set; }
    }

    /// <summary>
    /// 2026-12-08 several photos per asset: what an asset list needs for one asset. The primary photo is the
    /// newest one; the count drives the badge on the thumbnail and the slideshow counter.
    /// </summary>
    public class AssetPhotoSummary
    {
        public int AssetId { get; set; }

        /// <summary>Document id of the photo shown in lists (the newest). Also the cache version of its URL.</summary>
        public int PrimaryDocumentId { get; set; }

        /// <summary>Number of photos of the asset (at most AssetPhotoRules.MaxPhotosPerAsset).</summary>
        public int PhotoCount { get; set; }
    }
}
