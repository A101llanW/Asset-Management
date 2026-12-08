using System;
using System.IO;
using System.Web;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Web.Security;

namespace AssetManagement.Web.Controllers
{
    /// <summary>
    /// 2026-12-08 asset photo column: the optional Photo field on the asset create and edit forms. The photo is
    /// stored as an "Asset photo" document (same storage, checks and audit as the Documents tab), and the newest
    /// one is the photo shown in every asset list.
    /// </summary>
    public partial class AssetsController
    {
        /// <summary>Null when there is no photo or it is acceptable; otherwise the message for the form.</summary>
        private static string ValidateAssetPhoto(HttpPostedFileBase assetPhoto)
        {
            if (assetPhoto == null || assetPhoto.ContentLength == 0 || string.IsNullOrWhiteSpace(assetPhoto.FileName))
            {
                return null;
            }

            return AssetPhotoRules.ValidateUpload(assetPhoto.FileName, assetPhoto.ContentType, assetPhoto.ContentLength);
        }

        /// <summary>Stores the photo after the asset is saved. Returns null on success or when there is no photo.</summary>
        private string SaveAssetPhoto(int assetId, HttpPostedFileBase assetPhoto)
        {
            if (assetId <= 0 || assetPhoto == null || assetPhoto.ContentLength == 0 || string.IsNullOrWhiteSpace(assetPhoto.FileName))
            {
                return null;
            }

            var problem = ValidateAssetPhoto(assetPhoto);
            if (problem != null)
            {
                return "The asset was saved, but the photo was not: " + problem;
            }

            var documentService = BuildAssetDocumentService();
            if (documentService == null)
            {
                return "The asset was saved, but the photo was not. Add it from the Documents tab.";
            }

            try
            {
                using (var stream = assetPhoto.InputStream)
                {
                    documentService.Upload(
                        assetId,
                        AssetPhotoRules.AssetPhotoDocumentType,
                        Path.GetFileName(assetPhoto.FileName),
                        AssetPhotoRules.ContentTypeForFileName(assetPhoto.FileName),
                        stream,
                        User.GetUserId());
                }

                return null;
            }
            catch (BusinessException ex)
            {
                return "The asset was saved, but the photo was not: " + ex.Message;
            }
        }
    }
}
