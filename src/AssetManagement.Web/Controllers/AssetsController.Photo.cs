using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Web.Security;

namespace AssetManagement.Web.Controllers
{
    /// <summary>
    /// 2026-12-08 asset photo column: the optional Photos field on the asset create and edit forms. Each photo is
    /// stored as an "Asset photo" document (same storage, checks and audit as the Documents tab). The newest one is
    /// the photo shown in every asset list; all of them show in the pop-up slideshow.
    /// 2026-12-08 several photos per asset: the field takes up to AssetPhotoRules.MaxPhotosPerUpload photos at a time.
    /// </summary>
    public partial class AssetsController
    {
        /// <summary>The files the user really picked (the browser also sends an empty part when none is picked).</summary>
        private static List<HttpPostedFileBase> PickedPhotos(IEnumerable<HttpPostedFileBase> assetPhotos)
        {
            if (assetPhotos == null)
            {
                return new List<HttpPostedFileBase>();
            }

            return assetPhotos
                .Where(x => x != null && x.ContentLength > 0 && !string.IsNullOrWhiteSpace(x.FileName))
                .ToList();
        }

        /// <summary>Null when there are no photos or all are acceptable; otherwise the message for the form.</summary>
        private static string ValidateAssetPhotos(IEnumerable<HttpPostedFileBase> assetPhotos)
        {
            var picked = PickedPhotos(assetPhotos);
            var countProblem = AssetPhotoRules.ValidateUploadCount(picked.Count);
            if (countProblem != null)
            {
                return countProblem;
            }

            foreach (var photo in picked)
            {
                var problem = AssetPhotoRules.ValidateUpload(photo.FileName, photo.ContentType, photo.ContentLength);
                if (problem != null)
                {
                    return picked.Count > 1 ? Path.GetFileName(photo.FileName) + ": " + problem : problem;
                }
            }

            return null;
        }

        /// <summary>Stores the photos after the asset is saved. Returns null on success or when there are no photos.</summary>
        private string SaveAssetPhotos(int assetId, IEnumerable<HttpPostedFileBase> assetPhotos)
        {
            var picked = PickedPhotos(assetPhotos);
            if (assetId <= 0 || picked.Count == 0)
            {
                return null;
            }

            var problem = ValidateAssetPhotos(picked);
            if (problem != null)
            {
                return "The asset was saved, but the photos were not: " + problem;
            }

            var documentService = BuildAssetDocumentService();
            if (documentService == null)
            {
                return "The asset was saved, but the photos were not. Add them from the Documents tab.";
            }

            var failed = new List<string>();
            foreach (var photo in AssetPhotoRules.UploadOrder(picked))
            {
                var fileName = Path.GetFileName(photo.FileName);
                try
                {
                    using (var stream = photo.InputStream)
                    {
                        documentService.Upload(
                            assetId,
                            AssetPhotoRules.AssetPhotoDocumentType,
                            fileName,
                            AssetPhotoRules.ContentTypeForFileName(photo.FileName),
                            stream,
                            User.GetUserId());
                    }
                }
                catch (BusinessException ex)
                {
                    failed.Add(fileName + " (" + ex.Message + ")");
                }
            }

            if (failed.Count == 0)
            {
                return null;
            }

            return failed.Count == picked.Count
                ? "The asset was saved, but the photos were not: " + string.Join("; ", failed)
                : "The asset was saved, but these photos were not: " + string.Join("; ", failed);
        }
    }
}
