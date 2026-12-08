using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetManagement.Application.DTOs;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// 2026-12-08 asset photo column (Allan): every asset list shows a small photo of the asset, and the full
    /// photo opens in a pop-up. The photo is the newest "Asset photo..." document of the asset, so no schema
    /// change is needed. These rules are shared by the list endpoint, the image endpoints and the upload.
    /// </summary>
    public static class AssetPhotoRules
    {
        /// <summary>Document type given to photos uploaded from the asset create and edit forms.</summary>
        public const string AssetPhotoDocumentType = "Asset photo";

        /// <summary>Most asset ids one list request may ask about (a page shows far fewer).</summary>
        public const int MaxIdsPerRequest = 200;

        /// <summary>Most photos of one asset that the slideshow shows (the newest ones).</summary>
        public const int MaxPhotosPerAsset = 30;

        /// <summary>Most photos one create or edit form may upload at a time.</summary>
        public const int MaxPhotosPerUpload = 10;

        /// <summary>Largest photo accepted from the create and edit forms (5 MB).</summary>
        public const long MaxUploadBytes = 5L * 1024 * 1024;

        /// <summary>Longest edge, in pixels, of the list thumbnail (shown at 40 px, kept sharp on high-DPI screens).</summary>
        public const int ThumbnailEdge = 160;

        /// <summary>Longest edge, in pixels, of the pop-up image when the original is too large to send as is.</summary>
        public const int LargeEdge = 1600;

        /// <summary>Originals up to this size go to the pop-up unchanged; larger ones are scaled down first.</summary>
        public const long ServeOriginalMaxBytes = 1536L * 1024;

        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".gif" };

        public static bool IsAssetPhotoType(string documentType)
        {
            return AssetScanPhotoRules.IsPublicDocumentType(documentType);
        }

        /// <summary>True when the document is an image of the "Asset photo..." type with a stored file.</summary>
        public static bool IsServable(AssetPhotoRef photo)
        {
            return photo != null
                && photo.AssetId > 0
                && photo.DocumentId > 0
                && !string.IsNullOrWhiteSpace(photo.FilePath)
                && AssetScanPhotoRules.IsAllowedContentType(photo.ContentType)
                && IsAssetPhotoType(photo.DocumentType);
        }

        /// <summary>Positive, distinct ids in their first order, at most <see cref="MaxIdsPerRequest"/>.</summary>
        public static IList<int> NormalizeAssetIds(IEnumerable<int> assetIds)
        {
            if (assetIds == null)
            {
                return new List<int>();
            }

            var seen = new HashSet<int>();
            var result = new List<int>();
            foreach (var id in assetIds)
            {
                if (id <= 0 || !seen.Add(id))
                {
                    continue;
                }

                result.Add(id);
                if (result.Count >= MaxIdsPerRequest)
                {
                    break;
                }
            }

            return result;
        }

        /// <summary>Reads "12,15,15,x,-3" as [12, 15]. Bad parts are ignored.</summary>
        public static IList<int> ParseAssetIds(string idList)
        {
            if (string.IsNullOrWhiteSpace(idList))
            {
                return new List<int>();
            }

            var parsed = new List<int>();
            foreach (var part in idList.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int id;
                if (int.TryParse(part.Trim(), out id))
                {
                    parsed.Add(id);
                }
            }

            return NormalizeAssetIds(parsed);
        }

        /// <summary>Content type stored for an uploaded photo, from its file extension (null when not allowed).</summary>
        public static string ContentTypeForFileName(string fileName)
        {
            var extension = SafeExtension(fileName);
            switch (extension)
            {
                case ".jpg":
                case ".jpeg":
                    return "image/jpeg";
                case ".png":
                    return "image/png";
                case ".gif":
                    return "image/gif";
                default:
                    return null;
            }
        }

        /// <summary>
        /// Checks a photo from the create or edit form. Returns null when it is acceptable, or a message for the user.
        /// The document service also checks the file signature when it stores the file.
        /// </summary>
        public static string ValidateUpload(string fileName, string contentType, long lengthBytes)
        {
            if (lengthBytes <= 0)
            {
                return "The photo file is empty.";
            }

            var extension = SafeExtension(fileName);
            if (extension == null || !AllowedExtensions.Contains(extension))
            {
                return "The photo must be a JPG, PNG or GIF image.";
            }

            if (!string.IsNullOrWhiteSpace(contentType)
                && !contentType.Trim().StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return "The photo must be a JPG, PNG or GIF image.";
            }

            if (lengthBytes > MaxUploadBytes)
            {
                return "The photo is larger than 5 MB. Use a smaller photo.";
            }

            return null;
        }

        /// <summary>Null when the number of photos in one upload is acceptable; otherwise the message for the user.</summary>
        public static string ValidateUploadCount(int fileCount)
        {
            return fileCount > MaxPhotosPerUpload
                ? "Add at most " + MaxPhotosPerUpload + " photos at a time."
                : null;
        }

        /// <summary>
        /// The order in which to store photos picked together. The newest photo is the list photo, so the photos
        /// are stored last-picked first: the first photo the user picked becomes the list photo.
        /// </summary>
        public static IList<T> UploadOrder<T>(IList<T> picked)
        {
            if (picked == null)
            {
                return new List<T>();
            }

            var ordered = new List<T>(picked);
            ordered.Reverse();
            return ordered;
        }

        /// <summary>Scales width x height down (never up) so the longest edge is at most maxEdge; keeps the aspect ratio.</summary>
        public static void FitWithin(int width, int height, int maxEdge, out int fittedWidth, out int fittedHeight)
        {
            if (width <= 0 || height <= 0 || maxEdge <= 0)
            {
                fittedWidth = Math.Max(1, Math.Min(width, maxEdge));
                fittedHeight = Math.Max(1, Math.Min(height, maxEdge));
                return;
            }

            var longest = Math.Max(width, height);
            if (longest <= maxEdge)
            {
                fittedWidth = width;
                fittedHeight = height;
                return;
            }

            var scale = (double)maxEdge / longest;
            fittedWidth = Math.Max(1, (int)Math.Round(width * scale));
            fittedHeight = Math.Max(1, (int)Math.Round(height * scale));
        }

        private static string SafeExtension(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            try
            {
                var extension = Path.GetExtension(fileName.Trim());
                return string.IsNullOrWhiteSpace(extension) ? null : extension.ToLowerInvariant();
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
