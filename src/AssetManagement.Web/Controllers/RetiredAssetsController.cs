using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services;
using AssetManagement.Web.Filters;
using AssetManagement.Web.ViewModels;

namespace AssetManagement.Web.Controllers
{
    [PermissionAuthorize("Assets.View")]
    public class RetiredAssetsController : BaseController
    {
        [PermissionAuthorize("Assets.ViewAll")]
        public ActionResult Index(string search = null, int skip = 0, int take = 10)
        {
            if (take <= 0)
            {
                take = 10;
            }

            if (skip < 0)
            {
                skip = 0;
            }

            var page = BuildRetireService().Search(search, skip, take);
            return View(new RetiredAssetListVm
            {
                Search = search,
                Page = page
            });
        }

        public ActionResult Details(int id)
        {
            var service = BuildRetireService();
            try
            {
                var row = service.GetRetired(id);
                if (row == null)
                {
                    return NotFoundPage("Retired asset not found.");
                }

                var organizationId = ResolveCurrentOrganizationId() ?? 0;
                return View(new RetiredAssetDetailsVm
                {
                    History = row,
                    Audit = service.GetRetiredAudit(id),
                    OrganizationId = organizationId
                });
            }
            catch (BusinessException)
            {
                return NotFoundPage("Retired asset not found.");
            }
        }

        [HttpGet]
        [PermissionAuthorize("Assets.RetireTag")]
        public ActionResult Retire(int id)
        {
            try
            {
                var asset = BuildRetireService().GetAssetForRetire(id);
                return View(new RetiredAssetRetireVm
                {
                    AssetId = asset.Id,
                    AssetName = asset.AssetName,
                    CurrentTag = asset.AssetTag
                });
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Details", "Assets", new { id = id });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize("Assets.RetireTag")]
        public ActionResult Retire(RetiredAssetRetireVm model)
        {
            try
            {
                var outcome = BuildRetireService().Retire(model.AssetId, model.Reason, model.Note, model.Confirmed);
                TempData["Message"] = outcome.Message;
                return RedirectToAction("Details", new { id = model.AssetId });
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
                model.Confirmed = false;
                return View(model);
            }
        }

        private AssetTagRetireService BuildRetireService()
        {
            return new AssetTagRetireService(
                UnitOfWork,
                DependencyResolver.Current.GetService<IAssetTagHistoryStore>(),
                DependencyResolver.Current.GetService<IDepartmentScopeService>(),
                DependencyResolver.Current.GetService<IOrganizationScopeService>(),
                BuildAuthorizationService(),
                CurrentUserContext,
                AuditWriter,
                DependencyResolver.Current.GetService<IUserAccountQueryRepository>());
        }
    }
}
