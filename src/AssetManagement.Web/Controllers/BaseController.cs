using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Application;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Services;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Infrastructure.Repositories;
using AssetManagement.Infrastructure.Services;
using AssetManagement.Infrastructure.Identity;
using AssetManagement.Web.ViewModels;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;
using AssetManagement.Web.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Mvc;

namespace AssetManagement.Web.Controllers
{
    [TenantAuthorize]
    public abstract partial class BaseController : Controller
    {
        protected readonly IUnitOfWork UnitOfWork;
        protected readonly ICurrentUserContext CurrentUserContext;
        protected readonly IAuditWriter AuditWriter;

        protected BaseController()
        {
            UnitOfWork = DependencyResolver.Current.GetService<IUnitOfWork>();
            CurrentUserContext = DependencyResolver.Current.GetService<ICurrentUserContext>();
            AuditWriter = DependencyResolver.Current.GetService<IAuditWriter>();
        }

        protected string GetDefaultCurrencyCode()
        {
            var orgId = ResolveCurrentOrganizationId();
            if (!orgId.HasValue)
            {
                return ApprovalWorkflowSettingsHelper.GetDefaultCurrencyCode(UnitOfWork.Repository<SystemSetting>().GetAll());
            }

            var settings = BuildReferenceDataCache().GetSettings(orgId.Value);
            string currency;
            if (!settings.TryGetValue(FinanceDefaults.DefaultCurrencySettingKey, out currency) || string.IsNullOrWhiteSpace(currency))
            {
                return FinanceDefaults.DefaultCurrencyCode;
            }

            return currency.Trim().ToUpperInvariant();
        }

        protected string ResolveApplicationBaseUrl()
        {
            // rel1009g: same rule as every absolute URL (ExternalBaseUrl + app path, request when config is localhost).
            return Request != null && Request.Url != null
                ? ExternalUrlHelper.GetBaseUri(Request).ToString().TrimEnd('/')
                : null;
        }

        public ActionResult Landing()
        {
            var tenant = TenantUrlHelper.GetTenantToken(RouteData);
            var controllerName = ControllerContext != null && ControllerContext.RouteData != null
                ? Convert.ToString(ControllerContext.RouteData.Values["controller"])
                : null;
            if (string.IsNullOrWhiteSpace(controllerName))
            {
                controllerName = "Dashboard";
            }

            if (TenantUrlHelper.IsValidTenantSlug(tenant))
            {
                // QA S1.8: /{tenant}/Assets?Section=... keeps its filters on the way to Index.
                return TenantUrlHelper.CreateTenantRedirect(tenant, controllerName, "Index", null, TenantUrlHelper.QueryToCarry(Request));
            }

            return RedirectToAction("Index");
        }

        protected IAssetService BuildAssetService() => DependencyResolver.Current.GetService<IAssetService>();

        protected IAssetRequestService BuildAssetRequestService() => DependencyResolver.Current.GetService<IAssetRequestService>();

        protected IRoleService BuildRoleService() => DependencyResolver.Current.GetService<IRoleService>();

        protected IRoleTemplateService BuildRoleTemplateService() => DependencyResolver.Current.GetService<IRoleTemplateService>();

        protected IPermissionService BuildPermissionService() => DependencyResolver.Current.GetService<IPermissionService>();

        /// <summary>
        /// Security: AssetFilterVm.OrganizationWide is a server-only switch that makes the asset queries skip the
        /// department scope (used by pickers such as PR/Suppliers and by My Assets for the custodian filter). It is
        /// a public settable property, so the default model binder accepted ?OrganizationWide=true on Assets/Index,
        /// exports and the grouped endpoints and returned every asset in the organization to a scoped user.
        /// Reset it on every bound action argument; actions that need it still set it in code after binding.
        /// </summary>
        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (filterContext != null && filterContext.ActionParameters != null)
            {
                foreach (var value in filterContext.ActionParameters.Values)
                {
                    var assetFilter = value as AssetFilterVm;
                    if (assetFilter != null)
                    {
                        assetFilter.OrganizationWide = false;
                    }
                }
            }

            base.OnActionExecuting(filterContext);
        }

        /// <summary>
        /// Actions that return a bare 403 (HttpStatusCodeResult) get the in-app Forbidden page with the layout and
        /// HTTP 403 instead of the IIS detailed error page; AJAX/JSON callers keep a plain 403 (ForbiddenResults).
        /// </summary>
        protected override void OnActionExecuted(ActionExecutedContext filterContext)
        {
            if (filterContext != null && (filterContext.Exception == null || filterContext.ExceptionHandled))
            {
                var status = filterContext.Result as HttpStatusCodeResult;
                if (status != null && status.StatusCode == 403)
                {
                    filterContext.Result = ForbiddenResults.Create(filterContext, status.StatusDescription);
                }
            }

            base.OnActionExecuted(filterContext);
        }

        protected IDepartmentService BuildDepartmentService() => DependencyResolver.Current.GetService<IDepartmentService>();

        protected ISupplierService BuildSupplierService() => DependencyResolver.Current.GetService<ISupplierService>();

        protected IAssignmentService BuildAssignmentService() => DependencyResolver.Current.GetService<IAssignmentService>();

        protected ITransferService BuildTransferService() => DependencyResolver.Current.GetService<ITransferService>();

        protected IReturnService BuildReturnService() => DependencyResolver.Current.GetService<IReturnService>();

        protected IMaintenanceService BuildMaintenanceService() => DependencyResolver.Current.GetService<IMaintenanceService>();

        protected IIncidentService BuildIncidentService() => DependencyResolver.Current.GetService<IIncidentService>();

        protected IClaimService BuildClaimService() => DependencyResolver.Current.GetService<IClaimService>();

        protected IPurchaseService BuildPurchaseService() => DependencyResolver.Current.GetService<IPurchaseService>();

        protected IReceivingService BuildReceivingService() => DependencyResolver.Current.GetService<IReceivingService>();

        protected IPurchaseRequestService BuildPurchaseRequestService() => DependencyResolver.Current.GetService<IPurchaseRequestService>();

        protected ISupplierCatalogService BuildSupplierCatalogService() => DependencyResolver.Current.GetService<ISupplierCatalogService>();

        protected IAuditLogService BuildAuditLogService() => DependencyResolver.Current.GetService<IAuditLogService>();

        protected IReportService BuildReportService() => DependencyResolver.Current.GetService<IReportService>();

        protected IMetricsService BuildMetricsService() => DependencyResolver.Current.GetService<IMetricsService>();

        protected IPendingApprovalQueryService BuildPendingApprovalQueryService() => DependencyResolver.Current.GetService<IPendingApprovalQueryService>();

        protected INotificationService BuildNotificationService() => DependencyResolver.Current.GetService<INotificationService>();

        protected IUserService BuildUserService() => DependencyResolver.Current.GetService<IUserService>();

        protected IAuthorizationService BuildAuthorizationService() => DependencyResolver.Current.GetService<IAuthorizationService>();

        protected IApprovalWorkflowService BuildApprovalWorkflowService() => DependencyResolver.Current.GetService<IApprovalWorkflowService>();

        protected IAssetDocumentService BuildAssetDocumentService() => DependencyResolver.Current.GetService<IAssetDocumentService>();

        protected IAssetDocumentRequirementService BuildAssetDocumentRequirementService() => DependencyResolver.Current.GetService<IAssetDocumentRequirementService>();

        protected IAssetSubTypeService BuildAssetSubTypeService() => DependencyResolver.Current.GetService<IAssetSubTypeService>();

        protected IAssetStockService BuildAssetStockService() => DependencyResolver.Current.GetService<IAssetStockService>();

        protected IReferenceDataCache BuildReferenceDataCache() => DependencyResolver.Current.GetService<IReferenceDataCache>();

        protected IEnumerable<UserVm> GetActiveUsers()
        {
            var orgId = ResolveCurrentOrganizationId();
            if (!orgId.HasValue)
            {
                return BuildUserService().GetAll()
                    .Where(x => x.IsActive)
                    .OrderBy(x => BuildUserLabel(x))
                    .ToList();
            }

            return BuildReferenceDataCache()
                .GetUsersForDropdown(orgId.Value)
                .OrderBy(x => BuildUserLabel(x))
                .ToList();
        }

        protected IList<DepartmentVm> GetActiveDepartments()
        {
            var orgId = ResolveCurrentOrganizationId();
            if (orgId.HasValue)
            {
                return BuildReferenceDataCache().GetDepartments(orgId.Value, true);
            }

            return BuildDepartmentService().GetAll().Where(x => x.IsActive).ToList();
        }

        protected IEnumerable<UserVm> GetActiveUsersForDepartment(int? departmentId)
        {
            if (!departmentId.HasValue)
            {
                return GetActiveUsers();
            }

            var orgId = ResolveCurrentOrganizationId();
            if (orgId.HasValue)
            {
                return BuildReferenceDataCache()
                    .GetUsersForDropdown(orgId.Value, departmentId)
                    .OrderBy(x => BuildUserLabel(x))
                    .ToList();
            }

            return GetActiveUsers().Where(x => x.DepartmentId == departmentId.Value).ToList();
        }

        protected UserVm GetCurrentUserProfile()
        {
            var userId = User.GetUserId();
            return string.IsNullOrWhiteSpace(userId) ? null : BuildUserService().GetById(userId);
        }

        protected int? GetCurrentUserDepartmentId()
        {
            return GetCurrentUserProfile()?.DepartmentId;
        }

        /// <summary>
        /// The signed-in user is a member of the current organization and has no department, so they get
        /// organization-wide scope (DepartmentScopeRules, same rule as DepartmentScopeService). False when there is
        /// no profile in this organization (anonymous or another tenant), so it never widens across tenants.
        /// </summary>
        protected bool IsCurrentUserUnassignedMember()
        {
            return AssetManagement.Application.Security.DepartmentScopeRules.IsUnassignedMember(GetCurrentUserProfile());
        }

        protected SelectList BuildActiveUserSelectList(string selectedUserId = null, int? departmentId = null)
        {
            var users = (departmentId.HasValue ? GetActiveUsersForDepartment(departmentId) : GetActiveUsers())
                .Select(x => new
                {
                    x.Id,
                    Name = BuildUserLabel(x)
                })
                .ToList();
            return new SelectList(users, "Id", "Name", selectedUserId);
        }

        protected void SetWorkflowFormConfig(WorkflowFormConfigVm config)
        {
            ViewBag.WorkflowFormConfig = config;
        }

        protected WorkflowFormConfigVm BuildWorkflowFormConfig(
            IEnumerable<UserVm> users,
            IEnumerable<WorkflowDepartmentUserPairVm> pairs,
            IEnumerable<WorkflowLockedFieldVm> lockedFields = null)
        {
            return new WorkflowFormConfigVm
            {
                UsersByDepartmentJson = DepartmentUserWorkflowHelper.BuildUsersByDepartmentJson(users),
                DepartmentUserPairs = pairs == null ? new List<WorkflowDepartmentUserPairVm>() : pairs.ToList(),
                LockedFields = lockedFields == null ? new List<WorkflowLockedFieldVm>() : lockedFields.ToList()
            };
        }

        /// <summary>
        /// rel1009h: client config for the up-front Move/Keep prompt (_DepartmentDispositionPrompt +
        /// Scripts/app/department-disposition.js). Per department: whether a pool there needs Move/Keep and,
        /// when Move would break AssetMoveRules.IsAllowedAssignmentTarget, the reason Move is disabled.
        /// </summary>
        protected void SetDepartmentDispositionConfig(Asset asset, bool poolPrompt)
        {
            if (asset == null)
            {
                return;
            }

            var departments = GetActiveDepartments();
            var assetDepartmentId = asset.DepartmentId.HasValue && asset.DepartmentId.Value > 0 ? asset.DepartmentId : null;
            var from = assetDepartmentId.HasValue ? departments.FirstOrDefault(d => d.Id == assetDepartmentId.Value) : null;
            var map = new Dictionary<string, object>();
            foreach (var d in departments)
            {
                var moveAllowed = !assetDepartmentId.HasValue || d.Id == assetDepartmentId.Value
                    || AssetMoveRules.IsAllowedAssignmentTarget(
                        from == null ? (DepartmentKind?)null : from.DepartmentKind,
                        from != null && !from.ParentDepartmentId.HasValue,
                        d.DepartmentKind,
                        !d.ParentDepartmentId.HasValue);
                map[d.Id.ToString()] = new Dictionary<string, object>
                {
                    { "name", d.Name },
                    { "pool", CrossDepartmentDisposition.IsCrossDepartmentPool(assetDepartmentId, d.Id, null, d.DepartmentKind) },
                    { "moveBlocked", moveAllowed ? null : AssetMoveRules.AssignmentRefusedMessage }
                };
            }

            var config = new Dictionary<string, object>
            {
                { "assetDepartmentId", assetDepartmentId },
                { "assetDepartmentName", from == null ? null : from.Name },
                { "departments", map }
            };
            ViewBag.DepartmentDispositionConfigJson = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(config);
            ViewBag.DepartmentDispositionPoolPrompt = poolPrompt;
        }

        protected bool ValidateUserBelongsToDepartment(string userId, int? departmentId)
        {
            return DepartmentUserWorkflowHelper.UserBelongsToDepartment(userId, departmentId, GetActiveUsers());
        }

        protected bool CanRequestForOthers(string permissionCode)
        {
            // Allan 2026-11-02 (answer 6): Assets.ViewAll is read scope only; it no longer grants an action. The Company
            // Admin keeps its bypass; everyone else needs the permission.
            if (IsCurrentUserCompanyAdmin())
            {
                return true;
            }

            if (!BuildAuthorizationService().HasPermission(User.GetUserId(), permissionCode))
            {
                return false;
            }

            return GetCurrentUserDepartmentId().HasValue;
        }

        protected bool HasPermission(string permissionCode)
        {
            var userId = User.GetUserId();
            return !string.IsNullOrWhiteSpace(userId)
                && BuildAuthorizationService().HasPermission(userId, permissionCode);
        }

        /// <summary>
        /// Requisition form / receiving: whether to render "Add new..." for a missing category / type / sub-type, and
        /// where it posts (the screen's own CreateClassification action). The rule lives in
        /// ClassificationInlineCreatePolicy (one place; the actions authorise with PermissionFor(origin)).
        /// </summary>
        protected void PopulateClassificationInlineCreate(string origin, string controllerName)
        {
            ViewBag.CanCreateClassification = ClassificationInlineCreatePolicy.CanCreate(origin, HasPermission, IsCurrentUserCompanyAdmin()); // answer 6: not Assets.ViewAll
            ViewBag.ClassificationInlineCreateUrl = TenantUrlHelper.TenantRouteUrl(Url, "CreateClassification", controllerName);
        }

        /// <summary>
        /// Shared body of the screens' CreateClassification actions. The organisation is never taken from the post: the
        /// service forces the signed-in user's own organisation. Who / where are stored on the new rows and audited.
        /// </summary>
        protected JsonResult CreateClassificationInlineJson(string origin, int? categoryId, string categoryName, int? assetTypeId, string typeName, string subTypeName)
        {
            var service = DependencyResolver.Current.GetService<IAssetClassificationCreateService>();
            if (service == null)
            {
                return Json(new { success = false, message = "Adding categories, types and sub-types is not available." });
            }

            try
            {
                var created = service.CreateChain(new ClassificationChainCreateVm
                {
                    CategoryId = categoryId,
                    CategoryName = categoryName,
                    AssetTypeId = assetTypeId,
                    TypeName = typeName,
                    SubTypeName = subTypeName
                }, User.GetUserId(), origin);

                // Cached category / type lists (ReferenceDataCache) must show the new items on the next page load.
                var orgId = ResolveCurrentOrganizationId();
                var cache = BuildReferenceDataCache();
                if (orgId.HasValue && cache != null)
                {
                    cache.InvalidateCategories(orgId.Value);
                }

                return Json(new
                {
                    success = true,
                    categoryId = created.CategoryId,
                    categoryName = created.CategoryName,
                    categoryCreated = created.CategoryCreated,
                    assetTypeId = created.AssetTypeId,
                    assetTypeName = created.AssetTypeName,
                    typeCreated = created.TypeCreated,
                    subTypeId = created.AssetSubTypeId,
                    subTypeName = created.AssetSubTypeName
                });
            }
            catch (AssetManagement.Application.DTOs.BusinessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (System.Data.SqlClient.SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                return Json(new { success = false, message = "That category, type or sub-type was just created by someone else. Reload the page and select it." });
            }
        }

        protected void ApplyLockedUserDepartment(int? lockedDepartmentId, Action<int?> applyDepartment)
        {
            if (!lockedDepartmentId.HasValue || applyDepartment == null || IsCurrentUserSuperAdmin())
            {
                return;
            }

            applyDepartment(lockedDepartmentId);
        }

        /// <summary>
        /// Same visibility rule as Assets/Details: the asset is in the current organization (tenant-filtered
        /// repository) and passes DepartmentScopeService.EnsureCanAccessAsset (Company Admin bypasses; others
        /// limited to their department scope). Fails closed. Use it on GET forms that render asset context
        /// so an out-of-scope asset returns 404 instead of leaking its name, custodian and department.
        /// </summary>
        protected bool CanViewAssetInScope(Asset asset, bool allowCurrentCustodian = false)
        {
            if (asset == null)
            {
                return false;
            }

            if (allowCurrentCustodian
                && !string.IsNullOrWhiteSpace(asset.CurrentCustodianId)
                && string.Equals(asset.CurrentCustodianId, User.GetUserId(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var departmentScope = DependencyResolver.Current.GetService<IDepartmentScopeService>();
            if (departmentScope == null)
            {
                return false;
            }

            try
            {
                departmentScope.EnsureCanAccessAsset(asset);
                return true;
            }
            catch (AssetManagement.Application.DTOs.BusinessException)
            {
                return false;
            }
        }

        protected bool EnsureAssetInCurrentUserDepartment(Asset asset, out string errorMessage)
        {
            errorMessage = null;
            if (asset == null || IsCurrentUserSuperAdmin())
            {
                return true;
            }

            var userDepartmentId = GetCurrentUserDepartmentId();
            if (!userDepartmentId.HasValue)
            {
                return true;
            }

            if (asset.DepartmentId != userDepartmentId.Value)
            {
                errorMessage = "This asset belongs to another department. Only administrators can act on it.";
                return false;
            }

            return true;
        }

        protected SelectList BuildDepartmentSelectList(int? selectedDepartmentId = null, bool activeOnly = true)
        {
            var orgId = ResolveCurrentOrganizationId();
            if (!orgId.HasValue)
            {
                // Allan t550s2044: every row is loaded so a child of an inactive parent is recognised too;
                // BuildFlatDepartmentItems drops inactive rows unless selected (whatever activeOnly says).
                var departments = BuildDepartmentService().GetAll();
                return new SelectList(BuildFlatDepartmentItems(departments, selectedDepartmentId), "Value", "Text", selectedDepartmentId);
            }

            var cachedDepartments = BuildReferenceDataCache().GetDepartments(orgId.Value, false);
            return new SelectList(BuildFlatDepartmentItems(cachedDepartments, selectedDepartmentId), "Value", "Text", selectedDepartmentId);
        }

        /// <summary>
        /// Flat department options (asset filter and forms). pt547u, display only: a room under "Grade 7 homerooms"
        /// reads "Year 7 &gt; 7A" and the homerooms group itself is hidden (unless it is the selected value); order is
        /// number-aware so Year 2 comes before Year 10.
        /// </summary>
        private static List<SelectListItem> BuildFlatDepartmentItems(IEnumerable<DepartmentVm> departments, int? selectedDepartmentId)
        {
            var list = (departments ?? Enumerable.Empty<DepartmentVm>()).Where(x => x != null).ToList();
            var aliasMap = HomeroomYearAlias.BuildMap(list);
            var byId = list.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
            // Allan t550s2044: inactive departments and children of an inactive parent (e.g. 17C under Grade 17) are
            // hidden unless selected; a selected hidden value reads "(inactive)".
            var hidden = DepartmentPickerVisibility.HiddenIds(list);
            return list
                .Where(x => (!aliasMap.ContainsKey(x.Id) && !hidden.Contains(x.Id))
                    || (selectedDepartmentId.HasValue && x.Id == selectedDepartmentId.Value))
                .Select(x =>
                {
                    int yearId;
                    var text = x.ParentDepartmentId.HasValue
                        && aliasMap.TryGetValue(x.ParentDepartmentId.Value, out yearId)
                        && byId.ContainsKey(yearId)
                            ? HomeroomYearAlias.FormatRoomUnderYear(byId[yearId].Name, x.Name)
                            : GradeDisplay.ToYear(x.Name);
                    if (hidden.Contains(x.Id))
                    {
                        text += " (inactive)";
                    }

                    return new SelectListItem { Value = x.Id.ToString(), Text = text };
                })
                .OrderBy(x => x.Text, NaturalStringComparer.Instance)
                .ThenBy(x => x.Value, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>rel1009g: every active department in tree order with "Parent > Child" labels (Asset Requests).</summary>
        protected SelectList BuildDepartmentTreeSelectList(int? selectedDepartmentId = null)
        {
            var orgId = ResolveCurrentOrganizationId();
            var departments = orgId.HasValue
                ? BuildReferenceDataCache().GetDepartments(orgId.Value, false)
                : BuildDepartmentService().GetAll().ToList();
            // BuildTreeOptions drops inactive rows and children of inactive parents (Allan t550s2044).
            var items = AssetManagement.Application.Helpers.DepartmentTreeHelper
                .BuildTreeOptions(departments, false)
                .Select(x => new SelectListItem { Value = x.Key.ToString(), Text = GradeDisplay.ToYear(x.Value) })
                .ToList();
            return new SelectList(items, "Value", "Text", selectedDepartmentId);
        }

        protected SelectList BuildRequisitionDepartmentSelectList(int? selectedDepartmentId = null)
        {
            // rel1009g: full-depth tree (Grade > Class, Admin > Sub > Room, ...) with "Parent > Child" labels; the
            // two-level version dropped every requisition target below the second level (also the Browse-assets modal).
            var items = AssetManagement.Application.Helpers.DepartmentTreeHelper
                .BuildRequisitionOptions(BuildDepartmentService().GetAll())
                .Select(x => new SelectListItem
                {
                    Value = x.Key.ToString(),
                    Text = GradeDisplay.ToYear(x.Value),
                    Selected = selectedDepartmentId.HasValue && x.Key == selectedDepartmentId.Value
                })
                .ToList();

            return new SelectList(items, "Value", "Text", selectedDepartmentId);
        }

        /// <summary>
        /// Requisition "A room" list as optgroups (QA A3 on 65d06e1; rooms only, Allan 2026-10-29 07:48 EAT): only valid
        /// rooms / classrooms are options; departments and sub-departments are optgroup headings ("Department &gt;
        /// Sub-department"); valid rooms with no department last ("No department"); empty groups dropped. See
        /// <see cref="AssetManagement.Application.Helpers.RequisitionTargetRules.GroupRoomTargets"/>.
        /// </summary>
        protected IList<DepartmentSelectGroupVm> BuildRequisitionDepartmentGroups(int? selectedDepartmentId = null)
        {
            return BuildRequisitionDepartmentGroups(selectedDepartmentId, BuildDepartmentService().GetAll().ToList());
        }

        /// <summary>Same grouping over a given department set (e.g. the active departments of the organisation).</summary>
        protected IList<DepartmentSelectGroupVm> BuildRequisitionDepartmentGroups(int? selectedDepartmentId, IEnumerable<DepartmentVm> departments)
        {
            var groups = new List<DepartmentSelectGroupVm>();
            // Allan t550s2044: rooms under an inactive parent are not listed (callers often pass active rows only).
            var pickerHidden = DepartmentPickerVisibility.HiddenIds(BuildDepartmentService().GetAll());
            var pickerDepartments = (departments ?? Enumerable.Empty<DepartmentVm>())
                .Where(x => x != null && !pickerHidden.Contains(x.Id))
                .ToList();
            foreach (var group in AssetManagement.Application.Helpers.RequisitionTargetRules.GroupRoomTargets(pickerDepartments))
            {
                var groupVm = new DepartmentSelectGroupVm
                {
                    // Display only: "Year 7" heading for the rooms of "Grade 7 homerooms" (pt547u).
                    Label = GradeDisplay.ToYear(group.Label ?? string.Empty),
                    CssClass = "am-req-target-g am-req-target-g-" + (groups.Count % 5)
                };
                foreach (var option in group.Options)
                {
                    // Display only: Year wording on the name (codes are never in this text).
                    groupVm.Items.Add(new DepartmentSelectOptionVm
                    {
                        Value = option.DepartmentId.ToString(),
                        Text = GradeDisplay.ToYear(option.Name ?? string.Empty),
                        Selected = selectedDepartmentId.HasValue && option.DepartmentId == selectedDepartmentId.Value
                    });
                }

                groups.Add(groupVm);
            }

            return groups;
        }

        protected SelectList BuildClassDepartmentSelectList(int? selectedDepartmentId = null)
        {
            var items = new List<SelectListItem>();
            var departmentScope = DependencyResolver.Current.GetService<IDepartmentScopeService>();
            if (departmentScope != null
                && !departmentScope.BypassesDepartmentScope
                && departmentScope.IncludesClassDepartmentAssets)
            {
                // R-DEADMOVE: scoped Assets.Transfer holders may relocate class assets across the org, but their
                // department scope hides the Grade parents, so GetTreeSections() yields no classes and the unit
                // "Move" button opened an empty/unrendered modal. Build the same "Grade -> Class" list from the
                // org-scoped repository (active classes under an active grade only, as the tree does).
                var units = UnitOfWork.Repository<Department>().Query()
                    .Where(x => x.IsActive
                        && (x.DepartmentKind == DepartmentKind.Class || x.DepartmentKind == DepartmentKind.Grade))
                    .ToList();
                var grades = units.Where(x => x.DepartmentKind == DepartmentKind.Grade).ToDictionary(x => x.Id);
                foreach (var child in units
                    .Where(x => x.DepartmentKind == DepartmentKind.Class
                        && x.ParentDepartmentId.HasValue
                        && grades.ContainsKey(x.ParentDepartmentId.Value))
                    .OrderBy(x => grades[x.ParentDepartmentId.Value].Code, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    items.Add(new SelectListItem
                    {
                        Value = child.Id.ToString(),
                        Text = GradeDisplay.ToYear(grades[child.ParentDepartmentId.Value].Name + " \u2192 " + child.Name),
                        Selected = selectedDepartmentId.HasValue && child.Id == selectedDepartmentId.Value
                    });
                }

                return new SelectList(items, "Value", "Text", selectedDepartmentId);
            }

            // Allan t550s2044: classes under an inactive Grade are hidden unless selected.
            var classPickerHidden = DepartmentPickerVisibility.HiddenIds(BuildDepartmentService().GetAll());
            foreach (var section in BuildDepartmentService().GetTreeSections())
            {
                foreach (var parent in section.Items)
                {
                    foreach (var child in parent.Children.Where(x => x.IsActive
                        && x.DepartmentKind == DepartmentKind.Class
                        && (!classPickerHidden.Contains(x.Id) || (selectedDepartmentId.HasValue && x.Id == selectedDepartmentId.Value))))
                    {
                        items.Add(new SelectListItem
                        {
                            Value = child.Id.ToString(),
                            Text = GradeDisplay.ToYear(section.Title + " \u2192 " + child.Name),
                            Selected = selectedDepartmentId.HasValue && child.Id == selectedDepartmentId.Value
                        });
                    }
                }
            }

            return new SelectList(items, "Value", "Text", selectedDepartmentId);
        }

        /// <summary>
        /// Migration 116: the company's own ACTIVE sections in display order (sub-groups as "Section / Sub-group"), values
        /// are section ids. Null when the company has no active sections, so every screen hides the Section control.
        /// </summary>
        protected SelectList BuildSectionSelectList(int? selected)
        {
            var catalog = LoadSectionCatalog();
            if (!catalog.HasActiveSections)
            {
                return null;
            }

            // A unit already in a now-inactive section keeps it listed (marked), so saving the form never drops it.
            var items = catalog.Ordered(false)
                .Where(x => x.IsActive || (selected.HasValue && x.Id == selected.Value))
                .Select(x => new { Value = x.Id.ToString(), Text = catalog.Label(x.Id) + (x.IsActive ? string.Empty : " (inactive)") })
                .ToList();
            return new SelectList(items, "Value", "Text", selected.HasValue ? selected.Value.ToString() : null);
        }

        /// <summary>Migration 116: the current company's sections (empty before migration 116 or for a company without any).</summary>
        protected AssetManagement.Application.Helpers.SectionCatalog LoadSectionCatalog()
        {
            return AssetManagement.Application.Services.OrganizationSectionService.LoadCatalog(UnitOfWork);
        }

        /// <summary>
        /// Migration 116: old links such as ?Section=Prep (a name or code instead of an id) still work: the token is
        /// matched against the company's section codes / names. Unknown tokens are ignored (no filter).
        /// </summary>
        protected int? ResolveSectionQueryToken(int? bound, string rawQueryValue)
        {
            if (bound.HasValue || string.IsNullOrWhiteSpace(rawQueryValue))
            {
                return bound;
            }

            int parsed;
            if (int.TryParse(rawQueryValue.Trim(), out parsed))
            {
                return parsed;
            }

            if (ModelState != null && ModelState.ContainsKey("Section"))
            {
                ModelState["Section"].Errors.Clear();
            }

            return LoadSectionCatalog().ResolveToken(rawQueryValue);
        }

        protected SelectList BuildAssetFilterDepartmentSelectList(int? selectedDepartmentId = null)
        {
            var sections = BuildDepartmentService().GetTreeSections().ToList();
            var hasClassDepartments = sections
                .SelectMany(x => x.Items)
                .SelectMany(x => x.Children)
                .Any(x => x.IsActive && x.DepartmentKind == DepartmentKind.Class);

            if (!hasClassDepartments)
            {
                return BuildDepartmentSelectList(selectedDepartmentId, activeOnly: false);
            }

            var items = new List<SelectListItem>();
            // Allan t550s2044: the asset filter hides inactive rows and children of inactive parents unless selected.
            var filterHidden = DepartmentPickerVisibility.HiddenIds(BuildDepartmentService().GetAll());
            foreach (var section in sections)
            {
                foreach (var parent in section.Items)
                {
                    foreach (var child in parent.Children.Where(x => x.IsActive
                        && x.DepartmentKind == DepartmentKind.Class
                        && (!filterHidden.Contains(x.Id) || (selectedDepartmentId.HasValue && x.Id == selectedDepartmentId.Value))))
                    {
                        items.Add(new SelectListItem
                        {
                            Value = child.Id.ToString(),
                            Text = GradeDisplay.ToYear(section.Title + " \u2192 " + child.Name),
                            Selected = selectedDepartmentId.HasValue && child.Id == selectedDepartmentId.Value
                        });
                    }

                    if (parent.DepartmentKind != DepartmentKind.Grade
                        && parent.IsActive
                        && !filterHidden.Contains(parent.Id)
                        && !parent.Children.Any(x => x.IsActive && x.DepartmentKind == DepartmentKind.Class))
                    {
                        items.Add(new SelectListItem
                        {
                            Value = parent.Id.ToString(),
                            Text = GradeDisplay.ToYear(parent.Name),
                            Selected = selectedDepartmentId.HasValue && parent.Id == selectedDepartmentId.Value
                        });
                    }
                }
            }

            return new SelectList(items, "Value", "Text", selectedDepartmentId);
        }

        protected SelectList BuildCategorySelectList(int? selectedCategoryId = null, bool activeOnly = true)
        {
            var orgId = ResolveCurrentOrganizationId();
            if (!orgId.HasValue)
            {
                var categories = UnitOfWork.Repository<AssetManagement.Domain.Entities.AssetCategory>().GetAll();
                if (activeOnly)
                {
                    categories = categories.Where(x => x.IsActive);
                }

                return new SelectList(categories.OrderBy(x => x.Name).ToList(), "Id", "Name", selectedCategoryId);
            }

            var cachedCategories = BuildReferenceDataCache().GetCategories(orgId.Value, activeOnly);
            return new SelectList(cachedCategories.OrderBy(x => x.Name).ToList(), "Id", "Name", selectedCategoryId);
        }

        protected SelectList BuildRoleSelectList(int? selectedRoleId = null)
        {
            var orgId = ResolveCurrentOrganizationId();
            if (!orgId.HasValue)
            {
                return new SelectList(BuildRoleService().GetRoles().OrderBy(x => x.Name).ToList(), "Id", "Name", selectedRoleId);
            }

            return new SelectList(BuildReferenceDataCache().GetRoles(orgId.Value).OrderBy(x => x.Name).ToList(), "Id", "Name", selectedRoleId);
        }

        protected IList<SelectListItem> BuildRoleOptionList()
        {
            var orgId = ResolveCurrentOrganizationId();
            var roles = orgId.HasValue
                ? BuildReferenceDataCache().GetRoles(orgId.Value)
                : BuildRoleService().GetRoles();

            return roles
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id.ToString(),
                    Text = x.Name
                })
                .ToList();
        }

        protected SelectList BuildSupplierSelectList(int? selectedSupplierId = null, bool activeOnly = true)
        {
            var suppliers = BuildSupplierService().GetAll();
            if (activeOnly)
            {
                suppliers = suppliers.Where(x => x.IsActive);
            }

            return new SelectList(suppliers.OrderBy(x => x.SupplierName).ToList(), "Id", "SupplierName", selectedSupplierId);
        }

        protected SelectList BuildAssetConditionSelectList(string selectedCondition = null)
        {
            var items = Enum.GetNames(typeof(AssetCondition))
                .Select(name => new SelectListItem
                {
                    Value = name,
                    Text = FormatEnumLabel(name)
                })
                .ToList();

            return new SelectList(items, "Value", "Text", selectedCondition);
        }

        protected static string FormatEnumLabel(string enumName)
        {
            if (string.IsNullOrWhiteSpace(enumName))
            {
                return enumName;
            }

            return Regex.Replace(enumName, "([a-z])([A-Z])", "$1 $2");
        }

        protected static string BuildUserLabel(UserVm user)
        {
            return DepartmentUserWorkflowHelper.BuildUserLabel(user);
        }

        protected string ResolveReturnUrl(string returnUrl, string fallbackAction, string fallbackController = null, object routeValues = null)
        {
            var safeReturnUrl = FormatSafeReturnPath(returnUrl);
            if (!string.IsNullOrWhiteSpace(safeReturnUrl))
            {
                return safeReturnUrl;
            }

            return string.IsNullOrWhiteSpace(fallbackController)
                ? Url.Action(fallbackAction, routeValues)
                : Url.Action(fallbackAction, fallbackController, routeValues);
        }

        protected ActionResult RedirectToReturnUrl(string returnUrl, string fallbackAction, string fallbackController = null, object routeValues = null)
        {
            var safeReturnUrl = FormatSafeReturnPath(returnUrl);
            if (!string.IsNullOrWhiteSpace(safeReturnUrl))
            {
                return Redirect(safeReturnUrl);
            }

            return string.IsNullOrWhiteSpace(fallbackController)
                ? RedirectToAction(fallbackAction, routeValues)
                : RedirectToAction(fallbackAction, fallbackController, routeValues);
        }

        protected string FormatSafeReturnPath(string returnUrl)
        {
            Uri parsedUri;
            if (!LocalReturnUrlHelper.TryParseLocalReturnUri(returnUrl, Url, out parsedUri))
            {
                return null;
            }

            var path = LocalReturnUrlHelper.FormatReturnPathAndQuery(parsedUri);
            if (LocalReturnUrlHelper.IsDefaultTenantLandingPath(path))
            {
                return null;
            }

            return path;
        }

        protected ListPageViewModel<T> BuildListPage<T>(IEnumerable<T> source, string search, string sort, string direction, int page, int pageSize)
        {
            var safePageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 100);
            var totalCount = source.Count();
            var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalCount / safePageSize));
            var safePage = Math.Min(Math.Max(page, 1), totalPages);

            return new ListPageViewModel<T>
            {
                Items = source.Skip((safePage - 1) * safePageSize).Take(safePageSize).ToList(),
                Search = search,
                Sort = sort,
                Direction = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc",
                Page = safePage,
                PageSize = safePageSize,
                TotalCount = totalCount
            };
        }

        protected ListPageViewModel<AssetListVm> ToAssetListPage(AssetListPageVm source)
        {
            return new ListPageViewModel<AssetListVm>
            {
                Items = source.Items.ToList(),
                Search = source.Search,
                Sort = source.Sort,
                Direction = source.Direction,
                Page = source.Page,
                PageSize = source.PageSize,
                TotalCount = source.TotalCount
            };
        }

        protected ListPageViewModel<T> ToListPage<T>(PagedListVm<T> source)
        {
            if (source == null)
            {
                return new ListPageViewModel<T>();
            }

            return new ListPageViewModel<T>
            {
                Items = source.Items == null ? new List<T>() : source.Items.ToList(),
                Search = source.Search,
                Sort = source.Sort,
                Direction = source.Direction,
                Page = source.Page,
                PageSize = source.PageSize,
                TotalCount = source.TotalCount
            };
        }

        protected ICatalogQueryRepository BuildCatalogQueryRepository()
            => DependencyResolver.Current.GetService<ICatalogQueryRepository>();

        protected AssetWorkflowContextViewModel BuildAssetWorkflowContext(int assetId)
        {
            var asset = UnitOfWork.Repository<Asset>().GetById(assetId);
            if (asset == null)
            {
                return null;
            }

            var departmentName = asset.DepartmentId > 0
                ? UnitOfWork.Repository<Department>().GetById(asset.DepartmentId)?.Name
                : null;
            var userQuery = DependencyResolver.Current.GetService<IUserAccountQueryRepository>();
            var orgId = ResolveCurrentOrganizationId();
            var custodian = !string.IsNullOrWhiteSpace(asset.CurrentCustodianId) && userQuery != null && orgId.HasValue
                ? userQuery.GetDisplayById(asset.CurrentCustodianId, orgId.Value)
                : null;
            var custodianName = custodian == null ? null : custodian.DisplayName;

            return new AssetWorkflowContextViewModel
            {
                AssetId = asset.Id,
                AssetName = asset.AssetName,
                AssetTag = asset.AssetTag,
                Status = asset.CurrentStatus.ToString(),
                DepartmentName = departmentName,
                CustodianName = string.IsNullOrWhiteSpace(custodianName) ? custodian?.Email : custodianName
            };
        }

        protected int? GetCurrentUserRoleId()
        {
            var userId = User.GetUserId();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            var userQuery = DependencyResolver.Current.GetService<IUserAccountQueryRepository>();
            return userQuery == null ? null : userQuery.GetRoleIdByUserId(userId);
        }

        protected bool IsCurrentUserCompanyAdmin()
        {
            var orgScope = DependencyResolver.Current.GetService<AssetManagement.Application.Contracts.Security.IOrganizationScopeService>();
            if (orgScope != null && orgScope.IsCompanyAdmin())
            {
                return true;
            }

            var roleId = GetCurrentUserRoleId();
            if (!roleId.HasValue)
            {
                return false;
            }

            var role = UnitOfWork.Repository<Role>().GetById(roleId.Value);
            return role != null && AssetManagement.Application.Security.OrgCapabilities.IsTenantAdministratorRole(role.Name, role.IsSystemRole);
        }

        /// <summary>
        /// Organization-wide scope (capability Assets.ViewAll). Replaces the old "is Company Admin" test for
        /// department locks, list defaults and cross-department access. Company Admin and support
        /// impersonation keep it (they pass every tenant permission check).
        /// </summary>
        protected bool HasOrgWideScope()
        {
            var orgScope = DependencyResolver.Current.GetService<AssetManagement.Application.Contracts.Security.IOrganizationScopeService>();
            if (orgScope != null && orgScope.IsCompanyAdmin())
            {
                return true;
            }

            var userId = User.GetUserId();
            return !string.IsNullOrWhiteSpace(userId)
                && AssetManagement.Application.Security.OrgCapabilities.HasOrgWideScope(BuildAuthorizationService(), userId);
        }

        protected bool IsActualPlatformAdmin()
        {
            var orgScope = DependencyResolver.Current.GetService<AssetManagement.Application.Contracts.Security.IOrganizationScopeService>();
            return orgScope != null && orgScope.IsActualPlatformAdmin();
        }

        protected bool IsCurrentUserSuperAdmin()
        {
            return HasOrgWideScope();
        }

        /// <summary>
        /// Approve-any-stage / break-glass for approval workflows: only the tenant administrator (system Company Admin
        /// role, or support impersonation). Holding Assets.ViewAll ("see every asset") no longer lets a custom role act
        /// on any approval stage (2026-10-29). Use IsCurrentUserSuperAdmin only for list visibility defaults.
        /// </summary>
        protected bool CanBypassApprovalStages()
        {
            return IsCurrentUserCompanyAdmin();
        }

        protected int? ResolveCurrentOrganizationId()
        {
            var orgScope = DependencyResolver.Current.GetService<AssetManagement.Application.Contracts.Security.IOrganizationScopeService>();
            return orgScope == null ? null : orgScope.GetCurrentOrganizationId();
        }

        protected ApprovalProcessConfiguration GetApprovalProcessConfiguration(string processCode)
        {
            return BuildApprovalWorkflowService().GetProcessConfiguration(processCode);
        }

        protected static IEnumerable<T> FilterBySearch<T>(IEnumerable<T> items, string search, Func<T, string, bool> matches)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return items;
            }

            var term = search.Trim().ToLowerInvariant();
            return items.Where(x => matches(x, term));
        }

        protected void SetListSortViewBag(string sort, string direction)
        {
            ViewBag.Sort = sort;
            ViewBag.Direction = direction;
        }

        /// <summary>
        /// Friendly 404 page (skips IIS custom errors) so out-of-scope / missing records look the same for every role.
        /// </summary>
        protected ActionResult NotFoundPage(string message = null)
        {
            Response.StatusCode = 404;
            Response.TrySkipIisCustomErrors = true;
            ViewBag.NotFoundMessage = string.IsNullOrWhiteSpace(message)
                ? "The page or record you requested was not found."
                : message;
            return View("~/Views/Shared/NotFound.cshtml");
        }

        protected ActionResult RedirectToAssetDetails(int assetId)
        {
            return RedirectToTenantAware("Assets", "Details", new { id = assetId });
        }

        protected ActionResult RedirectToAssetsIndex()
        {
            return RedirectToTenantAware("Assets", "Index");
        }

        protected ActionResult RedirectToTenantAware(string controller, string action, object routeValues = null)
        {
            var tenant = TenantUrlHelper.GetTenantToken(Request.RequestContext.RouteData);
            object id = null;
            if (routeValues != null)
            {
                var extra = new System.Web.Routing.RouteValueDictionary(routeValues);
                if (extra.ContainsKey("id"))
                {
                    id = extra["id"];
                }
            }

            if (TenantUrlHelper.IsValidTenantSlug(tenant))
            {
                return TenantUrlHelper.CreateTenantRedirect(tenant, controller, action, id);
            }

            return RedirectToAction(action, controller, routeValues);
        }

        protected string BuildApprovalProcessSummary(string processCode)
        {
            return BuildApprovalConfigurationSummary(GetApprovalProcessConfiguration(processCode));
        }

        /// <summary>
        /// The approval path a submitted requisition actually follows. This is its stage snapshot (the roles and
        /// persons that approval enforces). Legacy rows without a snapshot fall back to the unit / inherit / custom flow
        /// of the requisition's department, the same fallback approval uses. Never the org default on its own.
        /// </summary>
        protected string BuildPurchaseRequestApprovalSummary(Domain.Entities.PurchaseRequest request)
        {
            if (request == null)
            {
                return BuildApprovalProcessSummary(ApprovalProcessCodes.Purchase);
            }

            var roleIds = ApprovalWorkflowSettingsHelper.ParseStageRoleIds(request.ApprovalStageRoleIds);
            if (roleIds.Count == 0)
            {
                return BuildDepartmentRequisitionApprovalSummary(request.DepartmentId);
            }

            var userIds = ApprovalWorkflowSettingsHelper.ParseStageUserIds(request.ApprovalStageUserIds);
            var orgId = request.OrganizationId ?? ResolveCurrentOrganizationId();
            IDictionary<string, string> userLookup = null;
            if (userIds.Any(x => !string.IsNullOrWhiteSpace(x)))
            {
                var users = orgId.HasValue
                    ? BuildReferenceDataCache().GetUsersForDropdown(orgId.Value)
                    : GetActiveUsers();
                userLookup = ApproverPickerHelper.BuildUserNameLookup(users);
            }

            return ApprovalWorkflowSettingsHelper.BuildAssetStageSummary(
                roleIds.Select(x => (int?)x),
                userIds,
                BuildRoleNameLookup(orgId),
                userLookup);
        }

        protected string BuildDepartmentRequisitionApprovalSummary(int? departmentId)
        {
            Domain.Entities.Department department = null;
            if (departmentId.HasValue && departmentId.Value > 0)
            {
                department = UnitOfWork.Repository<Domain.Entities.Department>().GetById(departmentId.Value);
            }

            var config = ApprovalWorkflowHelper.GetDepartmentRequisitionConfiguration(UnitOfWork, department);
            return BuildApprovalConfigurationSummary(config);
        }

        protected string BuildApprovalConfigurationSummary(ApprovalProcessConfiguration config)
        {
            var roleLookup = BuildRoleNameLookup();
            if (config == null || !config.UsesApproval)
            {
                return "This process completes immediately without a separate approval step.";
            }

            if (config.StageUserIds != null && config.StageUserIds.Any(x => !string.IsNullOrWhiteSpace(x)))
            {
                var orgId = ResolveCurrentOrganizationId();
                var users = orgId.HasValue
                    ? BuildReferenceDataCache().GetUsersForDropdown(orgId.Value)
                    : GetActiveUsers();
                var userLookup = ApproverPickerHelper.BuildUserNameLookup(users);
                return ApprovalWorkflowSettingsHelper.BuildAssetStageSummary(
                    config.StageRoleIds.Select(x => (int?)x),
                    config.StageUserIds,
                    roleLookup,
                    userLookup);
            }

            return ApprovalWorkflowSettingsHelper.BuildStageSummary(config.StageRoleIds, roleLookup);
        }

        protected string BuildAssetApprovalProcessSummary(Asset asset, string processCode)
        {
            var config = ApprovalWorkflowHelper.GetAssetProcessConfiguration(UnitOfWork, asset, processCode);
            var roleLookup = BuildRoleNameLookup(asset == null ? null : asset.OrganizationId);
            if (!config.UsesApproval)
            {
                return "This process completes immediately without a separate approval step.";
            }

            var orgId = asset == null ? ResolveCurrentOrganizationId() : asset.OrganizationId;
            var users = orgId.HasValue
                ? BuildReferenceDataCache().GetUsersForDropdown(orgId.Value)
                : GetActiveUsers();
            var userLookup = ApproverPickerHelper.BuildUserNameLookup(users);
            return ApprovalWorkflowSettingsHelper.BuildAssetStageSummary(
                config.StageRoleIds.Select(x => (int?)x),
                config.StageUserIds,
                roleLookup,
                userLookup);
        }

        /// <summary>
        /// Live, org-scoped (tenant-filtered) active users per role for the optional requisition stage
        /// "Approver (person)" and "Purchase order raised by" person pickers.
        /// </summary>
        protected void PopulateStagePersonOptions()
        {
            var orgId = ResolveCurrentOrganizationId();
            if (!orgId.HasValue)
            {
                ViewBag.StagePersonOptions = null;
                ViewBag.StagePersonOptionsJson = null;
                return;
            }

            var options = ApproverPickerHelper.BuildStagePersonOptions(GetRolesForOrganization(orgId), BuildUserService().GetAll());
            ViewBag.StagePersonOptions = options;
            ViewBag.StagePersonOptionsJson = ApproverPickerHelper.SerializeStagePersonOptions(options);
        }

        /// <summary>Server-side lookup over the current org's users only (posted ids from other orgs resolve to null).</summary>
        protected Func<string, ApproverUserRecord> BuildOrgApproverUserFinder(int organizationId)
        {
            var users = BuildUserService().GetAll()
                .Where(x => x != null && !string.IsNullOrWhiteSpace(x.Id))
                .GroupBy(x => x.Id.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => PurchaseOrderRaiserRules.ToRecord(g.First(), organizationId), StringComparer.OrdinalIgnoreCase);
            return id =>
            {
                ApproverUserRecord record;
                return !string.IsNullOrWhiteSpace(id) && users.TryGetValue(id.Trim(), out record) ? record : null;
            };
        }

        protected ISet<int> GetOrganizationRoleIdSet(int organizationId)
        {
            return new HashSet<int>(GetRolesForOrganization(organizationId).Where(x => x != null && x.Id > 0).Select(x => x.Id));
        }

        protected void PopulateAssetApproverPickerOptions(int? organizationId = null)
        {
            ViewBag.UseApproverUserPicker = true;
            var orgId = organizationId ?? ResolveCurrentOrganizationId();
            var users = orgId.HasValue
                ? BuildReferenceDataCache().GetUsersForDropdown(orgId.Value)
                : GetActiveUsers();
            ViewBag.ApproverRoleUsersJson = ApproverPickerHelper.BuildRoleUsersJson(GetRolesForOrganization(orgId), users);
        }

        protected IEnumerable<RoleVm> GetRolesForOrganization(int? organizationId = null)
        {
            var orgId = organizationId ?? ResolveCurrentOrganizationId();
            return orgId.HasValue
                ? BuildReferenceDataCache().GetRoles(orgId.Value)
                : BuildRoleService().GetRoles();
        }

        protected IDictionary<int, string> BuildRoleNameLookup(int? organizationId = null)
        {
            var lookup = new Dictionary<int, string>();
            foreach (var role in GetRolesForOrganization(organizationId))
            {
                if (role == null || role.Id <= 0 || lookup.ContainsKey(role.Id))
                {
                    continue;
                }

                lookup[role.Id] = role.Name;
            }

            return lookup;
        }

        protected void EnrichAssetListCustodianNames(IList<AssetListVm> items)
        {
            if (items == null || items.Count == 0)
            {
                return;
            }

            var userIds = items.Where(x => !string.IsNullOrWhiteSpace(x.CurrentCustodianId))
                .Select(x => x.CurrentCustodianId)
                .Distinct()
                .ToList();
            if (userIds.Count == 0)
            {
                return;
            }

            var orgId = ResolveCurrentOrganizationId();
            Dictionary<string, string> users;
            if (orgId.HasValue)
            {
                users = BuildReferenceDataCache()
                    .GetUsersByIds(orgId.Value, userIds)
                    .ToDictionary(x => x.Id, BuildUserLabel);
            }
            else
            {
                users = BuildUserService().GetAll()
                    .Where(x => userIds.Contains(x.Id))
                    .ToDictionary(x => x.Id, BuildUserLabel);
            }
            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.CurrentCustodianId) && users.ContainsKey(item.CurrentCustodianId))
                {
                    item.CurrentCustodianName = users[item.CurrentCustodianId];
                }
            }
        }

        protected void EnrichAssetDetails(AssetDetailsVm model)
        {
            if (model == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(model.CurrentCustodianId))
            {
                var custodian = BuildUserService().GetById(model.CurrentCustodianId);
                model.CurrentCustodianName = custodian == null ? model.CurrentCustodianId : BuildUserLabel(custodian);
            }

            if (model.PendingDisposal != null && !string.IsNullOrWhiteSpace(model.PendingDisposal.RequestedByName))
            {
                var requester = BuildUserService().GetById(model.PendingDisposal.RequestedByName);
                if (requester != null)
                {
                    model.PendingDisposal.RequestedByName = BuildUserLabel(requester);
                }
            }
        }
        /// <summary>
        /// Move targets grouped by parent (optgroup = parent path, e.g. "Administration \u2192 Facilities").
        /// Only active departments (soft-deleted units are IsActive = 0) and never Grades, which are containers.
        /// <paramref name="kindFilter"/> narrows to one kind (e.g. Room for Move to room); null = every movable kind
        /// (Administrative, Sub-department, Class and Room at any depth).
        /// </summary>
        protected IList<DepartmentSelectGroupVm> BuildMoveTargetDepartmentGroups(DepartmentKind? kindFilter = null, int? selectedDepartmentId = null)
        {
            var all = BuildDepartmentService().GetAll().ToList();
            var byId = all.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
            // pt547u (display only): "Grade N homerooms" is hidden; its rooms are grouped under "Year N".
            var aliasMap = HomeroomYearAlias.BuildMap(all);
            // Allan t550s2044: a target under an inactive parent is not offered.
            var moveHidden = DepartmentPickerVisibility.HiddenIds(all);
            Func<int?, string> pathOf = null;
            pathOf = id =>
            {
                var parts = new List<string>();
                var guard = 0;
                while (id.HasValue && byId.ContainsKey(id.Value) && guard++ < 10)
                {
                    int yearId;
                    if (aliasMap.TryGetValue(id.Value, out yearId) && byId.ContainsKey(yearId))
                    {
                        id = yearId;
                        continue;
                    }

                    parts.Insert(0, GradeDisplay.ToYear(byId[id.Value].Name));
                    id = byId[id.Value].ParentDepartmentId;
                }

                return string.Join(" \u2192 ", parts);
            };

            var targets = all
                .Where(x => x.IsActive
                    && !moveHidden.Contains(x.Id)
                    && x.DepartmentKind != DepartmentKind.Grade
                    && !aliasMap.ContainsKey(x.Id)
                    && (!kindFilter.HasValue || x.DepartmentKind == kindFilter.Value))
                .Select(x => new { Department = x, Group = x.ParentDepartmentId.HasValue ? pathOf(x.ParentDepartmentId) : string.Empty })
                .ToList();

            var groups = new List<DepartmentSelectGroupVm>();
            foreach (var group in targets
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Group) ? "Top level" : x.Group)
                .OrderBy(x => x.Key == "Top level" ? 0 : 1)
                .ThenBy(x => x.Key, NaturalStringComparer.Instance))
            {
                var vm = new DepartmentSelectGroupVm { Label = group.Key };
                foreach (var item in group.OrderBy(x => x.Department.Name, NaturalStringComparer.Instance))
                {
                    vm.Items.Add(new DepartmentSelectOptionVm
                    {
                        Value = item.Department.Id.ToString(),
                        Text = GradeDisplay.ToYear(item.Department.Name) + (kindFilter.HasValue ? string.Empty : " (" + DescribeDepartmentKind(item.Department.DepartmentKind) + ")"),
                        Selected = selectedDepartmentId.HasValue && item.Department.Id == selectedDepartmentId.Value
                    });
                }

                groups.Add(vm);
            }

            return groups;
        }

        private static string DescribeDepartmentKind(DepartmentKind kind)
        {
            switch (kind)
            {
                case DepartmentKind.SubDepartment:
                    return "sub-department";
                case DepartmentKind.Class:
                    return "class";
                case DepartmentKind.Room:
                    return "room";
                default:
                    return "department";
            }
        }

        protected IList<DepartmentSelectGroupVm> BuildGroupedDepartmentSelectGroups(
            int? selectedDepartmentId = null,
            bool activeOnly = true,
            int? includeInactiveDepartmentId = null)
        {
            var everyDepartment = BuildDepartmentService().GetAll().ToList();
            // Allan t550s2044: children of an inactive parent are hidden too; the selected value stays.
            var groupedHidden = DepartmentPickerVisibility.HiddenIds(everyDepartment);
            IEnumerable<DepartmentVm> departments = everyDepartment;
            if (activeOnly)
            {
                // Inactive = deactivated or soft-deleted. The asset's own current department stays visible
                // (labelled "(inactive)") so an Edit save doesn't silently clear it.
                departments = departments.Where(x => !groupedHidden.Contains(x.Id)
                    || (includeInactiveDepartmentId.HasValue && x.Id == includeInactiveDepartmentId.Value)
                    || (selectedDepartmentId.HasValue && x.Id == selectedDepartmentId.Value));
            }

            // pt547u (display only): number-aware order (Year 2 before Year 10); "Grade N homerooms" hidden unless selected,
            // and its rooms read "Year N > NA".
            var allDepartments = departments.ToList();
            var aliasMap = HomeroomYearAlias.BuildMap(allDepartments);
            var departmentById = allDepartments.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
            Func<DepartmentVm, string> displayName = x =>
            {
                int yearId;
                return x.ParentDepartmentId.HasValue
                    && aliasMap.TryGetValue(x.ParentDepartmentId.Value, out yearId)
                    && departmentById.ContainsKey(yearId)
                        ? HomeroomYearAlias.FormatRoomUnderYear(departmentById[yearId].Name, x.Name)
                        : GradeDisplay.ToYear(x.Name);
            };
            var list = allDepartments
                .Where(x => !aliasMap.ContainsKey(x.Id) || (selectedDepartmentId.HasValue && x.Id == selectedDepartmentId.Value))
                .OrderBy(x => x.DepartmentKind)
                .ThenBy(x => displayName(x), NaturalStringComparer.Instance)
                .ToList();

            var orgGroup = new DepartmentSelectGroupVm { Label = "Organizational" };
            var classGroup = new DepartmentSelectGroupVm { Label = "Streams" };

            foreach (var dept in list)
            {
                var option = new DepartmentSelectOptionVm
                {
                    Value = dept.Id.ToString(),
                    // QA W5.6: Year wording on the name only; the code keeps its stored value (ACADEMIC-GRADE2HR).
                    Text = string.IsNullOrWhiteSpace(dept.Code)
                        ? displayName(dept)
                        : dept.Code + " — " + displayName(dept),
                    Selected = selectedDepartmentId.HasValue && dept.Id == selectedDepartmentId.Value
                };
                if (!dept.IsActive || groupedHidden.Contains(dept.Id))
                {
                    option.Text += " (inactive)";
                }

                if (DepartmentHierarchyRules.IsAcademic(dept.DepartmentKind))
                {
                    if (dept.DepartmentKind == DepartmentKind.Grade)
                    {
                        continue;
                    }

                    classGroup.Items.Add(option);
                }
                else if (DepartmentHierarchyRules.IsOrganizational(dept.DepartmentKind))
                {
                    orgGroup.Items.Add(option);
                }
            }

            var groups = new List<DepartmentSelectGroupVm>();
            if (orgGroup.Items.Any())
            {
                groups.Add(orgGroup);
            }

            if (classGroup.Items.Any())
            {
                groups.Add(classGroup);
            }

            return groups;
        }

        protected IList<AssetManagement.Web.ViewModels.AssetTypeLookupVm> BuildAssetTypeLookupList(bool activeOnly = true)
        {
            var orgId = ResolveCurrentOrganizationId();
            if (orgId.HasValue)
            {
                return BuildReferenceDataCache()
                    .GetAssetTypes(orgId.Value, activeOnly)
                    .OrderBy(x => x.Name)
                    .Select(x => new AssetManagement.Web.ViewModels.AssetTypeLookupVm
                    {
                        Id = x.Id,
                        Name = x.Name,
                        AssetCategoryId = x.AssetCategoryId,
                        IsActive = x.IsActive
                    })
                    .ToList();
            }

            var types = UnitOfWork.Repository<AssetManagement.Domain.Entities.AssetType>().GetAll();
            if (activeOnly)
            {
                types = types.Where(x => x.IsActive);
            }

            return types
                .OrderBy(x => x.Name)
                .Select(x => new AssetManagement.Web.ViewModels.AssetTypeLookupVm
                {
                    Id = x.Id,
                    Name = x.Name,
                    AssetCategoryId = x.AssetCategoryId,
                    IsActive = x.IsActive
                })
                .ToList();
        }
    }
}