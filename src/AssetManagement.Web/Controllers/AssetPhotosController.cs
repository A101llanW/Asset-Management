using System;
using System.Collections.Generic;
using System.IO;
using System.Web;
using System.Web.Caching;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;

namespace AssetManagement.Web.Controllers
{
    /// <summary>
    /// 2026-12-08 asset photo column (Allan): the small photo in every asset list and the full photo in the
    /// hover / tap pop-up. Signed-in users of the company only ([TenantAuthorize] on BaseController), and
    /// IAssetPhotoService limits every read to that company. Only "Asset photo..." images are served.
    /// </summary>
    [TenantAuthorize]
    public class AssetPhotosController : BaseController
    {
        private const string ThumbnailCachePrefix = "am-asset-photo-thumb:";
        private const long MaxReadBytes = 25L * 1024 * 1024;

        private readonly IAssetPhotoService _photoService;
        private readonly IFileStorageProvider _storage;

        public AssetPhotosController()
        {
            _photoService = DependencyResolver.Current.GetService<IAssetPhotoService>();
            _storage = DependencyResolver.Current.GetService<IFileStorageProvider>();
        }

        /// <summary>
        /// GET ?ids=1,2,3 -> { photos: { "1": 77 }, counts: { "1": 3 } }: asset id to list photo version and to
        /// the number of photos, for the assets that have a photo.
        /// </summary>
        [HttpGet]
        public ActionResult Index(string ids)
        {
            var photos = new Dictionary<string, int>();
            var counts = new Dictionary<string, int>();
            if (_photoService != null)
            {
                foreach (var pair in _photoService.GetPhotoSummaries(AssetPhotoRules.ParseAssetIds(ids)))
                {
                    var key = pair.Key.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    photos[key] = pair.Value.PrimaryDocumentId;
                    counts[key] = pair.Value.PhotoCount;
                }
            }

            SetNoCache();
            return Json(new { photos = photos, counts = counts }, JsonRequestBehavior.AllowGet);
        }

        /// <summary>GET ?id=5 -> { id: 5, photos: [77, 76, 70] }: the photo document ids of one asset, newest first (slideshow).</summary>
        [HttpGet]
        public ActionResult List(int? id)
        {
            var documentIds = new List<int>();
            if (id.HasValue && id.Value > 0 && _photoService != null)
            {
                foreach (var photo in _photoService.GetPhotos(id.Value))
                {
                    if (AssetPhotoRules.IsServable(photo))
                    {
                        documentIds.Add(photo.DocumentId);
                    }
                }
            }

            SetNoCache();
            return Json(new { id = id ?? 0, photos = documentIds }, JsonRequestBehavior.AllowGet);
        }

        /// <summary>
        /// GET ?id=5&amp;doc=76&amp;v=76: the thumbnail (JPEG, longest edge 160 px) of a photo of the asset; without doc,
        /// the list photo. 404 when the asset has no such photo.
        /// </summary>
        [HttpGet]
        public ActionResult Thumb(int? id, int? doc, int? v)
        {
            var photo = FindPhoto(id, doc);
            if (photo == null)
            {
                return HttpNotFound();
            }

            var cacheKey = ThumbnailCachePrefix + photo.DocumentId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var thumbnail = HttpRuntime.Cache[cacheKey] as byte[];
            if (thumbnail == null)
            {
                var original = ReadOriginal(photo);
                if (original == null)
                {
                    return HttpNotFound();
                }

                thumbnail = AssetPhotoImageResizer.TryResizeToJpeg(original, AssetPhotoRules.ThumbnailEdge);
                if (thumbnail == null)
                {
                    return HttpNotFound();
                }

                HttpRuntime.Cache.Insert(cacheKey, thumbnail, null, Cache.NoAbsoluteExpiration, TimeSpan.FromMinutes(30));
            }

            SetImageCacheHeaders(v.HasValue && v.Value == photo.DocumentId);
            return File(thumbnail, "image/jpeg");
        }

        /// <summary>
        /// GET ?id=5&amp;doc=76&amp;v=76: one whole photo of the asset for the pop-up slideshow (large originals are
        /// scaled to 1600 px); without doc, the list photo. The document must be a photo of that asset in this company.
        /// </summary>
        [HttpGet]
        public ActionResult Full(int? id, int? doc, int? v)
        {
            var photo = FindPhoto(id, doc);
            if (photo == null)
            {
                return HttpNotFound();
            }

            var original = ReadOriginal(photo);
            if (original == null)
            {
                return HttpNotFound();
            }

            SetImageCacheHeaders(v.HasValue && v.Value == photo.DocumentId);
            if (original.LongLength > AssetPhotoRules.ServeOriginalMaxBytes)
            {
                var large = AssetPhotoImageResizer.TryResizeToJpeg(original, AssetPhotoRules.LargeEdge);
                if (large != null)
                {
                    return File(large, "image/jpeg");
                }
            }

            return File(original, photo.ContentType.Trim().ToLowerInvariant());
        }

        private AssetPhotoRef FindPhoto(int? assetId, int? documentId)
        {
            if (!assetId.HasValue || assetId.Value <= 0 || _photoService == null)
            {
                return null;
            }

            var photo = documentId.HasValue
                ? (documentId.Value > 0 ? _photoService.GetPhoto(assetId.Value, documentId.Value) : null)
                : _photoService.GetPrimaryPhoto(assetId.Value);
            return AssetPhotoRules.IsServable(photo) ? photo : null;
        }

        private byte[] ReadOriginal(AssetPhotoRef photo)
        {
            if (_storage == null)
            {
                return null;
            }

            try
            {
                using (var source = _storage.OpenRead(photo.FilePath))
                {
                    if (source == null)
                    {
                        return null;
                    }

                    using (var buffer = new MemoryStream())
                    {
                        var chunk = new byte[81920];
                        int read;
                        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
                        {
                            buffer.Write(chunk, 0, read);
                            if (buffer.Length > MaxReadBytes)
                            {
                                return null;
                            }
                        }

                        return buffer.Length == 0 ? null : buffer.ToArray();
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void SetNoCache()
        {
            Response.Cache.SetCacheability(HttpCacheability.Private);
            Response.Cache.SetMaxAge(TimeSpan.Zero);
        }

        private void SetImageCacheHeaders(bool versionMatches)
        {
            // The URL carries the photo version (document id), so a new upload gets a new URL.
            Response.Cache.SetCacheability(HttpCacheability.Private);
            Response.Cache.SetMaxAge(versionMatches ? TimeSpan.FromDays(7) : TimeSpan.FromMinutes(1));
            Response.AddHeader("X-Content-Type-Options", "nosniff");
        }
    }
}
