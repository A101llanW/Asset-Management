using System;
using System.Linq;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Web.Filters;
using AssetManagement.Web.ViewModels;

namespace AssetManagement.Web.Controllers
{
    public partial class AssetsController
    {
        [HttpGet]
        [PermissionAuthorize("Assets.Edit")]
        public ActionResult ReplaceTag(int id, string search = null)
        {
            var service = BuildReplaceService();
            try
            {
                var asset = service.GetAssetForReplace(id);
                var model = new AssetTagReplaceFormVm
                {
                    AssetId = asset.Id,
                    AssetName = asset.AssetName,
                    CurrentTag = asset.AssetTag,
                    Search = search,
                    Spares = service.ListSpares(id, search),
                    Reasons = AssetTagReplaceRules.Reasons
                };
                return View(model);
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Details", new { id = id });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize("Assets.Edit")]
        public ActionResult ReplaceTag(AssetTagReplaceFormVm model)
        {
            var service = BuildReplaceService();
            try
            {
                var asset = service.GetAssetForReplace(model.AssetId);
                if (!AssetTagReplaceRules.CurrentTagMatches(model.TypedCurrentTag, asset.AssetTag))
                {
                    ModelState.AddModelError("TypedCurrentTag", "Type the current tag to confirm this is the right asset.");
                }

                var reasonError = AssetTagReplaceRules.ValidateReason(model.Reason, model.Note);
                if (reasonError != null)
                {
                    ModelState.AddModelError("Reason", reasonError);
                }

                var spares = service.ListSpares(model.AssetId, model.Search);
                var spare = spares.FirstOrDefault(x => x.AssetId == model.SpareAssetId);
                if (spare == null)
                {
                    ModelState.AddModelError("SpareAssetId", "Pick a free tag from the Spare Tags room.");
                }

                if (!ModelState.IsValid)
                {
                    model.AssetName = asset.AssetName;
                    model.CurrentTag = asset.AssetTag;
                    model.Spares = spares;
                    model.Reasons = AssetTagReplaceRules.Reasons;
                    return View(model);
                }

                model.AssetName = asset.AssetName;
                model.CurrentTag = asset.AssetTag;
                model.SpareTag = spare.AssetTag;
                model.SpareName = spare.AssetName;
                return View("ReplaceTagConfirm", model);
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Details", new { id = model.AssetId });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize("Assets.Edit")]
        public ActionResult ReplaceTagConfirm(AssetTagReplaceFormVm model)
        {
            var service = BuildReplaceService();
            try
            {
                service.Apply(model.AssetId, model.SpareAssetId, model.TypedCurrentTag, model.Reason, model.Note);
                TempData["Message"] = "Tag replaced. The old tag still finds this asset.";
                return RedirectToAction("Details", new { id = model.AssetId });
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction("ReplaceTag", new { id = model.AssetId });
            }
        }

        private AssetTagReplaceService BuildReplaceService()
        {
            return new AssetTagReplaceService(
                UnitOfWork,
                DependencyResolver.Current.GetService<IAssetTagReplaceStore>(),
                DependencyResolver.Current.GetService<IDepartmentScopeService>(),
                DependencyResolver.Current.GetService<AssetManagement.Application.Contracts.Security.IOrganizationScopeService>(),
                BuildAuthorizationService(),
                CurrentUserContext,
                AuditWriter);
        }
    }
}
