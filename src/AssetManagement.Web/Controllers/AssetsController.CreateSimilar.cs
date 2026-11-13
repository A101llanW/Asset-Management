using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Mvc;
using AssetManagement.Application;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;

namespace AssetManagement.Web.Controllers
{
    /// <summary>
    /// 2026-11-13 (Allan, approved 12:56 EAT): "Create similar" - from an asset (Details page or the Scan &amp; Search card)
    /// create 1-100 copies with their own room, purchase date, cost and optional serial, like Receive Assets.
    /// Needs Assets.Create; shown for retired assets too. No print button (Q18): labels are printed the usual way.
    /// </summary>
    public partial class AssetsController
    {
        public const string HideClassificationDepartmentKey = "AmHideClassificationDepartment";

        [PermissionAuthorize("Assets.Create")]
        public ActionResult CreateSimilar(int id)
        {
            CreateSimilarVm model;
            try
            {
                model = _assetService.GetCreateSimilarForm(id);
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Index");
            }

            model.Currency = GetDefaultCurrencyCode();
            model.CanManageDepreciationSettings = CanManageDepreciationSettings();
            PopulateCreateSimilarLookups(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize("Assets.Create")]
        public ActionResult CreateSimilar([Bind(Prefix = "")] CreateSimilarVm model)
        {
            model = model ?? new CreateSimilarVm();
            model.Rows = (model.Rows ?? new List<CreateSimilarRowVm>()).Where(x => x != null).ToList();
            model.Currency = GetDefaultCurrencyCode();
            model.CanManageDepreciationSettings = CanManageDepreciationSettings();
            model.ApprovalProcesses = AssetApprovalSettingsHelper.BuildDefaultProcesses(UnitOfWork, GetRolesForOrganization(), ResolveCurrentOrganizationId()).ToList();

            var errors = new List<CreateSimilarErrorVm>();
            if (!ModelState.IsValid)
            {
                foreach (var entry in ModelState.Where(x => x.Value != null && x.Value.Errors.Count > 0))
                {
                    errors.Add(new CreateSimilarErrorVm { Field = entry.Key, Message = DescribeBindingError(entry.Key) });
                }
            }
            else
            {
                errors.AddRange(_assetService.ValidateCreateSimilar(model));
            }

            if (errors.Count == 0)
            {
                try
                {
                    var result = _assetService.CreateSimilar(model);
                    ViewBag.Message = result.Created.Count == 1
                        ? "1 similar asset created."
                        : result.Created.Count + " similar assets created.";
                    return View("CreateSimilarResult", result);
                }
                catch (BusinessException ex)
                {
                    errors.Add(new CreateSimilarErrorVm { Message = ex.Message });
                }
            }

            ModelState.Clear();
            foreach (var error in errors.GroupBy(x => x.Message).Select(g => g.First()))
            {
                ModelState.AddModelError(string.Empty, error.Message);
            }

            ViewBag.CreateSimilarErrors = errors;
            if (!RefreshCreateSimilarDisplay(model))
            {
                TempData["Error"] = AssetManagement.Application.Services.AssetService.SourceNotFoundMessage;
                return RedirectToAction("Index");
            }

            PopulateCreateSimilarLookups(model);
            return View(model);
        }

        /// <summary>Next-tag preview per room (read-only, nothing reserved): ?departmentIds=251,247</summary>
        [HttpGet]
        [PermissionAuthorize("Assets.Create")]
        public ActionResult CreateSimilarTagPreview(string departmentIds)
        {
            var ids = (departmentIds ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x =>
                {
                    int value;
                    return int.TryParse(x.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
                })
                .Where(x => x > 0)
                .Distinct()
                .Take(CreateSimilarRules.MaxQuantity)
                .ToList();
            var previews = _assetService.GetCreateSimilarTagPreview(ids);
            return Json(new
            {
                ok = true,
                items = previews.Select(x => new { departmentId = x.DepartmentId, structured = x.Structured, prefix = x.Prefix, next = x.Next })
            }, JsonRequestBehavior.AllowGet);
        }

        private static string DescribeBindingError(string key)
        {
            var field = key ?? string.Empty;
            var row = string.Empty;
            if (field.StartsWith("Rows[", StringComparison.Ordinal))
            {
                var close = field.IndexOf(']');
                int index;
                if (close > 5 && int.TryParse(field.Substring(5, close - 5), out index))
                {
                    row = "Row " + (index + 1) + ": ";
                }

                field = close >= 0 && close + 2 <= field.Length ? field.Substring(close + 2) : field;
            }

            switch (field)
            {
                case "PurchaseDate":
                case "DefaultPurchaseDate":
                    return row + "enter a valid purchase date.";
                case "AcquisitionCost":
                case "DefaultAcquisitionCost":
                    return row + "enter a valid cost (numbers only).";
                case "Quantity":
                    return CreateSimilarRules.QuantityMessage;
                case "SalvageValue":
                    return "Enter a salvage value (0 if none).";
                case "DepreciationLifeMonths":
                    return "Enter the useful life as a whole number of months.";
                case "DepreciationRatePercent":
                    return "Enter the depreciation rate as a number.";
                case "WarrantyLength":
                    return row + "enter the warranty length as a whole number.";
                default:
                    return row + "check the value of " + field + ".";
            }
        }

        /// <summary>Re-reads the source's display fields after a failed save (the posted values stay). False = source gone.</summary>
        private bool RefreshCreateSimilarDisplay(CreateSimilarVm model)
        {
            CreateSimilarVm fresh;
            try
            {
                fresh = _assetService.GetCreateSimilarForm(model.SourceAssetId);
            }
            catch (BusinessException)
            {
                return false;
            }

            model.SourceAssetTag = fresh.SourceAssetTag;
            model.SourceAssetName = fresh.SourceAssetName;
            model.SourceIsRetired = fresh.SourceIsRetired;
            model.SourceDepartmentId = fresh.SourceDepartmentId;
            model.SourceDepartmentName = fresh.SourceDepartmentName;
            model.SourceAssetSubTypeId = fresh.SourceAssetSubTypeId;
            model.SourceWarrantyNote = fresh.SourceWarrantyNote;
            if (model.AssetSubTypeId.HasValue && model.AssetSubTypeId.Value > 0)
            {
                var subType = UnitOfWork.Repository<AssetSubType>().GetById(model.AssetSubTypeId.Value);
                model.AssetSubTypeName = subType == null ? null : AssetSubTypeNormalizer.NormalizeName(subType.Name);
            }

            if (string.IsNullOrWhiteSpace(model.BatchId))
            {
                model.BatchId = fresh.BatchId;
            }

            return true;
        }

        private void PopulateCreateSimilarLookups(CreateSimilarVm model)
        {
            ViewBag.Categories = BuildCategorySelectList(model.CategoryId, activeOnly: false);
            // Type change (Q12): only active types are offered; the sub-type is then re-picked from that type's active sub-types.
            ViewBag.AssetTypeOptions = BuildAssetTypeLookupList(activeOnly: true);
            ViewBag.DepartmentGroups = BuildGroupedDepartmentSelectGroups(null, activeOnly: true);
            ViewBag.Suppliers = BuildSupplierSelectList(model.SupplierId, activeOnly: true);
            ViewBag.OrganizationCurrency = GetDefaultCurrencyCode();
            ViewBag.SubTypeLookupUrl = TenantUrlHelper.TenantRouteUrl(Url, "Lookup", "AssetSubTypes");
            ViewBag.SubTypeByTypeUrl = TenantUrlHelper.TenantRouteUrl(Url, "ByType", "AssetSubTypes");
            // Create similar never creates types or sub-types (design 5.6): no inline-create URLs on this page.
            ViewBag.SubTypeCreateUrl = string.Empty;
            ViewBag.TypeCreateUrl = string.Empty;
            ViewBag.CanManageDepreciation = model.CanManageDepreciationSettings;
            ViewBag.TagPreviewUrl = TenantUrlHelper.TenantRouteUrl(Url, "CreateSimilarTagPreview", "Assets");
            ViewData[HideClassificationDepartmentKey] = true;
        }
    }
}
