using System.Linq;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Web.Filters;

namespace AssetManagement.Web.Controllers
{
    /// <summary>
    /// Settings &gt; Sections (migration 116, Allan 2026-11-16): every company creates, renames, orders and (de)activates
    /// its own sections and one level of sub-groups, sets each section's head / deputy / tag prefix, and assigns units
    /// to them. Settings.Manage only; every change is audited by the service. A company with no sections never sees any
    /// section control anywhere else.
    /// </summary>
    [PermissionAuthorize("Settings.Manage")]
    public class SectionsController : BaseController
    {
        private readonly IOrganizationSectionService _sections;

        public SectionsController()
        {
            _sections = DependencyResolver.Current.GetService<IOrganizationSectionService>();
        }

        public ActionResult Index()
        {
            return View(_sections.GetRows());
        }

        public ActionResult Create(int? parentSectionId = null)
        {
            var model = new OrganizationSectionEditVm { ParentSectionId = parentSectionId, IsActive = true };
            PopulateEditor(model);
            return View("Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(OrganizationSectionEditVm model)
        {
            return SaveAndRedirect(model ?? new OrganizationSectionEditVm(), "Section created.");
        }

        public ActionResult Edit(int id)
        {
            var model = _sections.GetForEdit(id);
            if (model == null)
            {
                return HttpNotFound();
            }

            PopulateEditor(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(OrganizationSectionEditVm model)
        {
            return SaveAndRedirect(model ?? new OrganizationSectionEditVm(), "Section saved.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SetActive(int id, bool active)
        {
            try
            {
                _sections.SetActive(id, active);
                TempData["Message"] = active ? "Section activated." : "Section deactivated.";
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction("Index");
        }

        public ActionResult Assign(int? sectionId = null)
        {
            ViewBag.Units = _sections.GetAssignableUnits();
            ViewBag.SectionOptions = BuildSectionSelectList(sectionId);
            return View(new SectionAssignVm { SectionId = sectionId, IncludeChildren = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Assign(SectionAssignVm model)
        {
            model = model ?? new SectionAssignVm();
            try
            {
                var changed = _sections.AssignUnits(model);
                TempData["Message"] = changed + " unit(s) moved to " + _sections.GetCatalog().LabelOrNone(model.SectionId)
                    + ". Existing asset tags are unchanged.";
                return RedirectToAction("Index");
            }
            catch (BusinessException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            ViewBag.Units = _sections.GetAssignableUnits();
            ViewBag.SectionOptions = BuildSectionSelectList(model.SectionId);
            return View(model);
        }

        private ActionResult SaveAndRedirect(OrganizationSectionEditVm model, string message)
        {
            try
            {
                _sections.Save(model);
                TempData["Message"] = message + " New assets use the tag prefix; existing tags are never changed.";
                return RedirectToAction("Index");
            }
            catch (BusinessException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            PopulateEditor(model);
            return View("Edit", model);
        }

        private void PopulateEditor(OrganizationSectionEditVm model)
        {
            var catalog = _sections.GetCatalog();
            // A sub-group's parent must be a top-level section other than itself (one level deep).
            var parents = catalog.Ordered(false)
                .Where(x => (!x.ParentSectionId.HasValue || catalog.Get(x.ParentSectionId) == null) && x.Id != model.Id)
                .Select(x => new { Value = x.Id.ToString(), Text = x.Name + (x.IsActive ? string.Empty : " (inactive)") })
                .ToList();
            ViewBag.ParentOptions = new SelectList(parents, "Value", "Text", model.ParentSectionId.HasValue ? model.ParentSectionId.Value.ToString() : null);
            ViewBag.HeadUsers = BuildActiveUserSelectList(model.HeadUserId);
            ViewBag.DeputyUsers = BuildActiveUserSelectList(model.DeputyHeadUserId);
            ViewBag.HasChildren = model.Id > 0 && catalog.Children(model.Id, false).Any();
        }
    }
}
