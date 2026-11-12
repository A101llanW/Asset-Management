using System.Linq;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;

namespace AssetManagement.Web.Controllers
{
    [PermissionAuthorize("Assets.View")]
    public class SearchController : BaseController
    {
        /// <summary>Most hits the live header / lookup suggestions show.</summary>
        public const int SuggestTake = 8;

        /// <summary>Shortest term the live suggestions search for.</summary>
        public const int SuggestMinLength = 2;

        private readonly ISearchService _searchService;

        public SearchController()
            : this(DependencyResolver.Current.GetService<ISearchService>())
        {
        }

        public SearchController(ISearchService searchService)
        {
            _searchService = searchService;
        }

        public ActionResult Index(string q)
        {
            return RedirectToAction("Lookup", "AssetScan", new { q });
        }

        /// <summary>
        /// 2026-11-12 14:12 EAT (Allan): live suggestions for the header "Search assets" box and the Lookup page box
        /// (asset-search-suggest.js, 300 ms after the last key). Same search as the Lookup page (SearchQueryService:
        /// current company, the user's department scope, tag / serial / name / department / custodian; tags match with
        /// or without hyphens). GET only, read only; Assets.View required.
        /// </summary>
        [HttpGet]
        public JsonResult Suggest(string q)
        {
            var term = (q ?? string.Empty).Trim();
            if (term.Length < SuggestMinLength || _searchService == null)
            {
                return Json(new { query = term, total = 0, items = new object[0] }, JsonRequestBehavior.AllowGet);
            }

            var result = _searchService.Search(term, SuggestTake);
            var hits = (result == null || result.Assets == null ? Enumerable.Empty<AssetManagement.Application.ViewModels.GlobalSearchHitVm>() : result.Assets)
                .Take(SuggestTake)
                .Select(x => new
                {
                    id = x.AssetId,
                    tag = x.AssetTag,
                    name = x.AssetName,
                    department = GradeDisplay.ToYear(x.DepartmentName ?? string.Empty),
                    status = x.Status,
                    match = x.MatchReason,
                    url = Url == null ? null : TenantUrlHelper.TenantRouteUrl(Url, "Details", "Assets", new { id = x.AssetId })
                })
                .ToList();
            return Json(new { query = term, total = result == null ? 0 : result.TotalCount, items = hits }, JsonRequestBehavior.AllowGet);
        }
    }
}
