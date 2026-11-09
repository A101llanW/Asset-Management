using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Web.Filters;

namespace AssetManagement.Web.Controllers
{
    /// <summary>
    /// Settings &gt; Linked items (migration 114, Allan 2026-11-09): sub-types of ONE asset type that are the same physical
    /// item under different names. Viewing needs Assets.View; creating, editing and deleting need Catalog.LinkItems
    /// (Roles screen; Company Admin by default). The sub-type picker only offers sub-types of the chosen type, and the
    /// service + database reject anything else.
    /// </summary>
    [PermissionAuthorize(AssetSubTypeLinkRules.ViewPermission)]
    public class AssetSubTypeLinksController : BaseController
    {
        private readonly IAssetSubTypeLinkService _linkService;

        public AssetSubTypeLinksController()
        {
            _linkService = DependencyResolver.Current.GetService<IAssetSubTypeLinkService>();
        }

        public ActionResult Index()
        {
            ViewBag.Available = _linkService.IsAvailable;
            ViewBag.CanManage = HasPermission(AssetSubTypeLinkRules.ManagePermission);
            return View(_linkService.GetGroups());
        }

        [PermissionAuthorize(AssetSubTypeLinkRules.ManagePermission)]
        public ActionResult Create(int? assetTypeId = null)
        {
            if (!_linkService.IsAvailable)
            {
                TempData["Error"] = AssetSubTypeLinkRules.NotAvailableMessage;
                return RedirectToAction("Index");
            }

            var model = new AssetSubTypeLinkEditVm
            {
                AssetTypeId = assetTypeId ?? 0,
                ReportNameSource = AssetSubTypeLinkRules.ReportNameFromMember
            };
            PopulateEditor(model, null);
            return View("Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize(AssetSubTypeLinkRules.ManagePermission)]
        public ActionResult Create(AssetSubTypeLinkEditVm model)
        {
            model = model ?? new AssetSubTypeLinkEditVm();
            try
            {
                var id = _linkService.Create(model);
                TempData["Message"] = "Linked item created. Reports and the grouped asset list now count its sub-types together.";
                return RedirectToAction("Index", new { highlight = id });
            }
            catch (BusinessException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            PopulateEditor(model, null);
            return View("Edit", model);
        }

        [PermissionAuthorize(AssetSubTypeLinkRules.ManagePermission)]
        public ActionResult Edit(int id)
        {
            var group = _linkService.GetGroup(id);
            if (group == null)
            {
                return HttpNotFound();
            }

            var model = new AssetSubTypeLinkEditVm
            {
                Id = group.Id,
                AssetTypeId = group.AssetTypeId,
                MemberSubTypeIds = group.Members.Select(x => x.AssetSubTypeId).ToList()
            };
            var named = group.Members.FirstOrDefault(x => AssetSubTypeLinkRules.ReportNamesEqual(x.Name, group.ReportName));
            if (named != null)
            {
                model.ReportNameSource = AssetSubTypeLinkRules.ReportNameFromMember;
                model.ReportNameSubTypeId = named.AssetSubTypeId;
            }
            else
            {
                model.ReportNameSource = AssetSubTypeLinkRules.ReportNameCustom;
                model.CustomReportName = group.ReportName;
            }

            PopulateEditor(model, group);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize(AssetSubTypeLinkRules.ManagePermission)]
        public ActionResult Edit(int id, AssetSubTypeLinkEditVm model)
        {
            model = model ?? new AssetSubTypeLinkEditVm();
            model.Id = id;
            var group = _linkService.GetGroup(id);
            if (group == null)
            {
                return HttpNotFound();
            }

            // The group's type never changes on edit (members must all share it).
            model.AssetTypeId = group.AssetTypeId;
            try
            {
                _linkService.Update(model);
                TempData["Message"] = "Linked item updated.";
                return RedirectToAction("Index");
            }
            catch (BusinessException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            PopulateEditor(model, group);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize(AssetSubTypeLinkRules.ManagePermission)]
        public ActionResult Delete(int id)
        {
            try
            {
                _linkService.Delete(id);
                TempData["Message"] = "Linked item removed. Its sub-types are counted separately again; no asset was changed.";
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction("Index");
        }

        /// <summary>Picker data: active sub-types of ONE asset type (never another type's).</summary>
        [PermissionAuthorize(AssetSubTypeLinkRules.ManagePermission)]
        public JsonResult Candidates(int assetTypeId, int? groupId = null)
        {
            var items = _linkService.GetCandidates(assetTypeId, groupId)
                .Select(x => new { id = x.Id, name = x.Name, assetTypeId = x.AssetTypeId, linkedGroupId = x.LinkedGroupId, linkedGroupName = x.LinkedGroupName })
                .ToList();
            return Json(new { items = items }, JsonRequestBehavior.AllowGet);
        }

        private void PopulateEditor(AssetSubTypeLinkEditVm model, AssetSubTypeLinkGroupVm group)
        {
            var types = UnitOfWork.Repository<AssetType>().Find(x => x.IsActive).ToList();
            var categories = UnitOfWork.Repository<AssetCategory>().Find(x => x.Id > 0)
                .GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().Name);
            var typeOptions = types
                .Select(x =>
                {
                    string categoryName;
                    categories.TryGetValue(x.AssetCategoryId, out categoryName);
                    return new SelectListItem
                    {
                        Value = x.Id.ToString(),
                        Text = string.IsNullOrWhiteSpace(categoryName) ? x.Name : categoryName + " / " + x.Name,
                        Selected = x.Id == model.AssetTypeId
                    };
                })
                .OrderBy(x => x.Text, StringComparer.OrdinalIgnoreCase)
                .ToList();

            ViewBag.AssetTypes = typeOptions;
            ViewBag.Group = group;
            ViewBag.Candidates = model.AssetTypeId > 0
                ? _linkService.GetCandidates(model.AssetTypeId, model.Id > 0 ? model.Id : (int?)null)
                : new List<AssetSubTypeLinkCandidateVm>();
            var selectedType = types.FirstOrDefault(x => x.Id == model.AssetTypeId);
            ViewBag.AssetTypeName = selectedType == null ? (group == null ? null : group.AssetTypeName) : selectedType.Name;
        }
    }
}
