using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;
using AssetManagement.Web.Security;
using AssetManagement.Web.ViewModels;
using AssetManagement.Application.Helpers;

namespace AssetManagement.Web.Controllers
{
    public class AssignmentsController : BaseController
    {
        private const int BatchAssignMaxRows = 100;

        private readonly IAssignmentService _assignmentService;
        private readonly IAssetService _assetService;

        public AssignmentsController()
        {
            _assignmentService = BuildAssignmentService();
            _assetService = BuildAssetService();
        }

        [PermissionAuthorize("Assets.View")]
        public ActionResult List(AssignmentFilterVm filter, string sort = "date", string direction = "desc", int page = 1, int pageSize = 10)
        {
            filter = ListRoleDefaultsHelper.ApplyAssignmentListDefaults(
                filter,
                GetCurrentUserProfile(),
                BuildAuthorizationService().HasPermission(User.GetUserId(), "Assets.Assign"),
                IsCurrentUserSuperAdmin());
            var pageModel = _assignmentService.GetAssignmentListPage(filter, sort, direction, page, pageSize);
            ViewBag.Departments = BuildDepartmentSelectList(filter?.DepartmentId);
            SetListSortViewBag(sort, direction);
            return View("List", ToAssignmentListPage(pageModel));
        }

        [PermissionAuthorize("Assets.View")]
        public ActionResult Index(int? assetId)
        {
            if (!assetId.HasValue)
            {
                return RedirectToAction("List");
            }

            // Assignment history for one asset: same visibility as Details (the current custodian may see it too).
            if (!CanViewAssetInScope(UnitOfWork.Repository<Asset>().GetById(assetId.Value), allowCurrentCustodian: true))
            {
                return HttpNotFound();
            }

            ViewBag.AssetId = assetId.Value;
            var users = BuildUserService().GetAll()
                .ToDictionary(x => x.Id, x => BuildUserLabel(x));
            var departments = BuildDepartmentService().GetAll()
                .ToDictionary(x => x.Id, x => x.Name);

            var assignments = _assignmentService.GetByAsset(assetId.Value)
                .Select(x =>
                {
                    x.ToUserName = !string.IsNullOrWhiteSpace(x.ToUserId) && users.ContainsKey(x.ToUserId)
                        ? users[x.ToUserId]
                        : x.ToUserName;
                    x.ToDepartmentName = x.ToDepartmentId.HasValue && departments.ContainsKey(x.ToDepartmentId.Value)
                        ? departments[x.ToDepartmentId.Value]
                        : x.ToDepartmentName;
                    return x;
                })
                .ToList();

            return View(assignments);
        }

        [PermissionAuthorize("Assets.Assign")]
        public ActionResult Create(int? assetId)
        {
            if (!assetId.HasValue)
            {
                TempData["Error"] = "Select an asset to assign.";
                return RedirectToAction("Index", "Assets");
            }

            var asset = UnitOfWork.Repository<Asset>().GetById(assetId.Value);
            if (asset == null || !CanViewAssetInScope(asset))
            {
                // Same rule as Assets/Details: an asset the user cannot see is "not found" (QA2 R-scope-leak-assign).
                return HttpNotFound();
            }

            string scopeError;
            if (!EnsureAssetInCurrentUserDepartment(asset, out scopeError))
            {
                TempData["Error"] = scopeError;
                return RedirectToAssetDetails(assetId.Value);
            }

            if (!AssetCustodyRules.CanAssign(asset.CurrentStatus))
            {
                TempData["Error"] = AssetCustodyRules.GetAssignBlockedMessage(asset.CurrentStatus);
                return RedirectToAssetDetails(assetId.Value);
            }

            var model = new AssetAssignmentVm
            {
                AssetId = assetId.Value,
                AssignedDate = DateTime.UtcNow,
                AssignmentType = AssignmentType.Permanent.ToString(),
                HandedOverById = CurrentUserContext.UserId,
                ConditionBeforeHandover = asset.Condition.ToString()
            };

            ApplyLockedUserDepartment(GetCurrentUserDepartmentId(), deptId => model.ToDepartmentId = deptId);
            // Do not prefill ToUserId from PIC — empty To + PIC must show Pic vs Pool prompt (never silent pool/PIC).
            // PrefillToUserFromDepartmentPic(model);
            PopulateLookups(model);
            ViewBag.AssetContext = BuildAssetWorkflowContext(assetId.Value);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize("Assets.Assign")]
        public ActionResult Create([Bind(Prefix = "")] AssetAssignmentVm viewModel)
        {
            if (viewModel == null)
            {
                return RedirectToAction("Index", "Assets");
            }

            var asset = UnitOfWork.Repository<Asset>().GetById(viewModel.AssetId);
            if (asset == null)
            {
                return HttpNotFound();
            }

            ApplyLockedUserDepartment(GetCurrentUserDepartmentId(), deptId => viewModel.ToDepartmentId = deptId);
            viewModel.HandedOverById = CurrentUserContext.UserId;

            string scopeError;
            if (!EnsureAssetInCurrentUserDepartment(asset, out scopeError))
            {
                ModelState.AddModelError("", scopeError);
            }

            // ClassTeacher/RoomCustodian: if target has PIC and To user empty, require Pic vs Pool (never silent pool).
            ApplyPicPlacementChoice(viewModel);

            if (!string.IsNullOrWhiteSpace(viewModel.ToUserId)
                && !ValidateUserBelongsToDepartment(viewModel.ToUserId, viewModel.ToDepartmentId)
                && !string.Equals(viewModel.ToUserId.Trim(), ResolveDepartmentPicUserId(viewModel.ToDepartmentId), StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("ToUserId", "Selected user does not belong to the target department.");
            }

            var disposition = CrossDepartmentDisposition.Normalize(viewModel.DepartmentDisposition);
            viewModel.DepartmentDisposition = disposition;
            // rel1009h: a cross-department person or a pool into a sub-department/department needs Move/Keep.
            var needsDisposition = CrossDepartmentDisposition.NeedsChoice(
                asset.DepartmentId,
                viewModel.ToDepartmentId,
                viewModel.ToUserId,
                ResolveDepartmentKind(viewModel.ToDepartmentId));
            if (needsDisposition && disposition == null)
            {
                ModelState.AddModelError(
                    "DepartmentDisposition",
                    "Choose whether to move the asset to the selected department or keep it in its current department.");
            }

            PopulateLookups(viewModel);
            ViewBag.AssetContext = BuildAssetWorkflowContext(viewModel.AssetId);
            ApplyDepartmentDispositionViewBag(asset, viewModel.ToDepartmentId, disposition, needsDisposition);
            if (!ModelState.IsValid)
            {
                return View(viewModel);
            }

            try
            {
                _assignmentService.Assign(viewModel);
                TempData["Message"] = "Asset assigned successfully.";
                return RedirectToAssetDetails(viewModel.AssetId);
            }
            catch (BusinessException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(viewModel);
            }
        }

        [PermissionAuthorize("Assets.Assign")]
        public ActionResult BatchCreate(string assetIds, AssetFilterVm filter, bool fromFilter = false, string returnUrl = null)
        {
            var rows = LoadBatchAssignRows(assetIds, filter, fromFilter);
            if (rows.Count == 0)
            {
                TempData["Error"] = "No assignable assets were found for batch assignment.";
                return RedirectToAction("Index", "Assets");
            }

            var model = new BatchAssignPageVm
            {
                Rows = rows,
                ReturnUrl = ResolveBatchAssignReturnUrl(returnUrl, filter, fromFilter)
            };

            ApplyLockedUserDepartment(GetCurrentUserDepartmentId(), deptId => model.ToDepartmentId = deptId);
            PopulateBatchLookups(model);
            return View("BatchCreate", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermissionAuthorize("Assets.Assign")]
        public ActionResult BatchCreate(BatchAssignPageVm model)
        {
            if (model == null)
            {
                return RedirectToAction("Index", "Assets");
            }

            model.Rows = model.Rows ?? new List<BatchAssignRowVm>();
            ApplyLockedUserDepartment(GetCurrentUserDepartmentId(), deptId => model.ToDepartmentId = deptId);

            var assignableRows = model.Rows.Where(x => x != null && x.CanAssign).ToList();
            if (assignableRows.Count == 0)
            {
                ModelState.AddModelError("", "No assignable assets remain on this page.");
            }

            foreach (var row in assignableRows)
            {
                if (string.IsNullOrWhiteSpace(row.ToUserId))
                {
                    continue;
                }

                if (!ValidateBatchAssignCustodianBelongsToDepartment(row.ToUserId, model.ToDepartmentId))
                {
                    ModelState.AddModelError("", "Selected user does not belong to the target department for asset " + (row.AssetTag ?? row.AssetId.ToString()) + ".");
                }
            }

            PopulateBatchLookups(model);
            if (!ModelState.IsValid)
            {
                return View("BatchCreate", model);
            }

            try
            {
                var request = new BatchAssignRequestVm
                {
                    ToDepartmentId = model.ToDepartmentId,
                    DepartmentDisposition = CrossDepartmentDisposition.Normalize(model.DepartmentDisposition) ?? CrossDepartmentDisposition.Keep,
                    HandedOverById = CurrentUserContext.UserId,
                    HandoverNotes = model.HandoverNotes,
                    // rel1009h item 2: with a department/room chosen, rows without a custodian become pool assignments.
                    Items = assignableRows
                        .Where(x => model.ToDepartmentId.HasValue || !string.IsNullOrWhiteSpace(x.ToUserId))
                        .Select(x => new BatchAssignItemVm
                        {
                            AssetId = x.AssetId,
                            ToUserId = string.IsNullOrWhiteSpace(x.ToUserId) ? null : x.ToUserId
                        })
                        .ToList()
                };

                if (request.Items.Count == 0)
                {
                    ModelState.AddModelError("", "Select at least one custodian, or choose a department or room to assign the assets as a department pool.");
                    return View("BatchCreate", model);
                }

                model.LastResult = _assignmentService.BatchAssign(request);
                RefreshBatchRowState(model);
                TempData["Message"] = "Batch assignment completed: "
                    + model.LastResult.ProcessedCount + " assigned, "
                    + model.LastResult.SkippedCount + " skipped.";
                return View("BatchCreate", model);
            }
            catch (BusinessException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View("BatchCreate", model);
            }
        }

        private IList<BatchAssignRowVm> LoadBatchAssignRows(string assetIds, AssetFilterVm filter, bool fromFilter)
        {
            if (!string.IsNullOrWhiteSpace(assetIds))
            {
                return BuildBatchRowsFromIds(ParseAssetIds(assetIds));
            }

            if (fromFilter)
            {
                filter = ListRoleDefaultsHelper.ApplyAssetListDefaults(
                    filter ?? new AssetFilterVm(),
                    GetCurrentUserProfile(),
                    BuildAuthorizationService().HasPermission(User.GetUserId(), "Assets.Assign"),
                    IsCurrentUserSuperAdmin());
                filter.UnassignedOnly = true;
                if (!filter.Status.HasValue)
                {
                    filter.Status = AssetStatus.InStore;
                }

                var page = _assetService.GetAssetListPage(filter, "tag", "asc", 1, BatchAssignMaxRows);
                return page.Items
                    .Select(x => BuildBatchRowFromAsset(UnitOfWork.Repository<Asset>().GetById(x.Id)))
                    .Where(x => x != null)
                    .ToList();
            }

            return new List<BatchAssignRowVm>();
        }

        private static IList<int> ParseAssetIds(string assetIds)
        {
            return (assetIds ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x =>
                {
                    int id;
                    return int.TryParse(x.Trim(), out id) ? id : 0;
                })
                .Where(x => x > 0)
                .Distinct()
                .Take(BatchAssignMaxRows)
                .ToList();
        }

        private IList<BatchAssignRowVm> BuildBatchRowsFromIds(IEnumerable<int> ids)
        {
            var rows = new List<BatchAssignRowVm>();
            foreach (var id in ids)
            {
                var row = BuildBatchRowFromAsset(UnitOfWork.Repository<Asset>().GetById(id));
                if (row != null)
                {
                    rows.Add(row);
                }
            }

            return rows;
        }

        private BatchAssignRowVm BuildBatchRowFromAsset(Asset asset)
        {
            if (asset == null)
            {
                return null;
            }

            string scopeError;
            if (!EnsureAssetInCurrentUserDepartment(asset, out scopeError))
            {
                return new BatchAssignRowVm
                {
                    AssetId = asset.Id,
                    AssetTag = asset.AssetTag,
                    SerialNumber = asset.SerialNumber,
                    AssetName = asset.AssetName,
                    CanAssign = false,
                    BlockReason = scopeError
                };
            }

            var canAssign = AssetCustodyRules.CanAssign(asset.CurrentStatus);
            var blockReason = canAssign
                ? null
                : AssetCustodyRules.GetAssignBlockedMessage(asset.CurrentStatus);

            if (canAssign && !string.IsNullOrWhiteSpace(asset.CurrentCustodianId))
            {
                canAssign = false;
                blockReason = "Asset already has a custodian. Use Transfer instead.";
            }

            return new BatchAssignRowVm
            {
                AssetId = asset.Id,
                AssetTag = asset.AssetTag,
                SerialNumber = asset.SerialNumber,
                AssetName = asset.AssetName,
                CanAssign = canAssign,
                BlockReason = blockReason
            };
        }

        private void RefreshBatchRowState(BatchAssignPageVm model)
        {
            if (model?.Rows == null)
            {
                return;
            }

            for (var i = 0; i < model.Rows.Count; i++)
            {
                var current = model.Rows[i];
                var refreshed = BuildBatchRowFromAsset(UnitOfWork.Repository<Asset>().GetById(current.AssetId));
                if (refreshed == null)
                {
                    continue;
                }

                refreshed.ToUserId = current.ToUserId;
                model.Rows[i] = refreshed;
            }
        }

        private string ResolveBatchAssignReturnUrl(string returnUrl, AssetFilterVm filter, bool fromFilter)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return returnUrl;
            }

            if (fromFilter && filter != null)
            {
                return Url.Action("Index", "Assets", new
                {
                    Status = filter.Status,
                    DepartmentId = filter.DepartmentId,
                    Section = filter.Section,
                    UnassignedOnly = filter.UnassignedOnly,
                    Search = filter.Search
                });
            }

            return Url.Action("Index", "Assets");
        }

        /// <summary>
        /// Batch assign only: org-level custodians (no home department) may be selected when a
        /// page department is set. Other workflows keep using <see cref="ValidateUserBelongsToDepartment"/>.
        /// </summary>
        private bool ValidateBatchAssignCustodianBelongsToDepartment(string userId, int? departmentId)
        {
            if (string.IsNullOrWhiteSpace(userId) || !departmentId.HasValue)
            {
                return true;
            }

            var users = GetActiveUsers();
            var user = users == null
                ? null
                : users.FirstOrDefault(x => string.Equals(x.Id, userId, StringComparison.OrdinalIgnoreCase));
            if (user == null || !user.IsActive)
            {
                return false;
            }

            if (!user.DepartmentId.HasValue)
            {
                return true;
            }

            return DepartmentUserWorkflowHelper.UserBelongsToDepartment(userId, departmentId, users);
        }

        private void PopulateBatchLookups(BatchAssignPageVm model)
        {
            var activeUsers = GetActiveUsers().ToList();
            var lockToDepartment = !IsCurrentUserSuperAdmin() && GetCurrentUserDepartmentId().HasValue;
            var toDepartmentId = model?.ToDepartmentId ?? (lockToDepartment ? GetCurrentUserDepartmentId() : null);
            if (lockToDepartment && model != null && !model.ToDepartmentId.HasValue)
            {
                model.ToDepartmentId = GetCurrentUserDepartmentId();
                toDepartmentId = model.ToDepartmentId;
            }

            ViewBag.Users = BuildActiveUserSelectList(null, toDepartmentId);
            ViewBag.Departments = BuildDepartmentSelectList(toDepartmentId);
            ViewBag.AllDepartments = BuildDepartmentSelectList(model?.ToDepartmentId);
            ViewBag.LockToDepartment = lockToDepartment;
            ViewBag.ToDepartmentName = DepartmentUserWorkflowHelper.ResolveDepartmentDisplayName(
                toDepartmentId,
                GetActiveDepartments());

            var lockedFields = new List<WorkflowLockedFieldVm>();
            if (lockToDepartment)
            {
                lockedFields.Add(new WorkflowLockedFieldVm { FieldId = "ToDepartmentId" });
            }

            SetWorkflowFormConfig(BuildWorkflowFormConfig(
                activeUsers,
                new[]
                {
                    new WorkflowDepartmentUserPairVm
                    {
                        DepartmentFieldId = "ToDepartmentId",
                        UserFieldId = "batch-user-select",
                        RequireDepartmentForUsers = true
                    }
                },
                lockedFields));
        }

        private static ListPageViewModel<AssignmentListVm> ToAssignmentListPage(AssignmentListPageVm source)
        {
            return new ListPageViewModel<AssignmentListVm>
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

        private void PopulateLookups(AssetAssignmentVm model)
        {
            var activeUsers = GetActiveUsers().ToList();
            var lockToDepartment = !IsCurrentUserSuperAdmin() && GetCurrentUserDepartmentId().HasValue;
            var toDepartmentId = model?.ToDepartmentId ?? (lockToDepartment ? GetCurrentUserDepartmentId() : null);
            if (lockToDepartment && model != null && !model.ToDepartmentId.HasValue)
            {
                model.ToDepartmentId = GetCurrentUserDepartmentId();
                toDepartmentId = model.ToDepartmentId;
            }

            ViewBag.Users = BuildActiveUserSelectList(model?.ToUserId, toDepartmentId);
            ViewBag.Departments = BuildDepartmentSelectList(toDepartmentId);
            ViewBag.AllDepartments = BuildDepartmentSelectList(model?.ToDepartmentId);
            ViewBag.DepartmentGroups = BuildGroupedDepartmentSelectGroups(model?.ToDepartmentId ?? toDepartmentId);
            ViewBag.LockToDepartment = lockToDepartment;
            ViewBag.ToDepartmentName = DepartmentUserWorkflowHelper.ResolveDepartmentDisplayName(
                toDepartmentId,
                GetActiveDepartments());

            var selectedType = string.IsNullOrWhiteSpace(model?.AssignmentType)
                ? AssignmentType.Permanent.ToString()
                : model.AssignmentType;
            var assignmentTypes = Enum.GetNames(typeof(AssignmentType))
                .Select(x => new { Value = x, Text = x })
                .ToList();
            ViewBag.AssignmentTypes = new SelectList(assignmentTypes, "Value", "Text", selectedType);
            ViewBag.ConditionOptions = BuildAssetConditionSelectList(model?.ConditionBeforeHandover);
            if (model != null && model.AssetId > 0)
            {
                // rel1009h item 3: Move/Keep is asked up front, before submit.
                SetDepartmentDispositionConfig(UnitOfWork.Repository<Asset>().GetById(model.AssetId), true);
            }

            var lockedFields = new List<WorkflowLockedFieldVm>
            {
                new WorkflowLockedFieldVm { FieldId = "HandedOverById" }
            };
            if (lockToDepartment)
            {
                lockedFields.Add(new WorkflowLockedFieldVm { FieldId = "ToDepartmentId" });
            }

            SetWorkflowFormConfig(BuildWorkflowFormConfig(
                activeUsers,
                new[]
                {
                    new WorkflowDepartmentUserPairVm
                    {
                        DepartmentFieldId = "ToDepartmentId",
                        UserFieldId = "ToUserId",
                        RequireDepartmentForUsers = true
                    }
                },
                lockedFields));
        }

        private string ResolveDepartmentPicUserId(int? departmentId)
        {
            if (!departmentId.HasValue || departmentId.Value <= 0)
            {
                return null;
            }

            var dept = BuildDepartmentService().GetById(departmentId.Value);
            if (dept == null || !dept.IsActive)
            {
                return null;
            }

            if (dept.DepartmentKind == AssetManagement.Domain.Enums.DepartmentKind.Class
                && !string.IsNullOrWhiteSpace(dept.ClassTeacherUserId))
            {
                return dept.ClassTeacherUserId.Trim();
            }

            if (dept.DepartmentKind == AssetManagement.Domain.Enums.DepartmentKind.Room
                && !string.IsNullOrWhiteSpace(dept.RoomCustodianUserId))
            {
                return dept.RoomCustodianUserId.Trim();
            }

            return null;
        }

        private void PrefillToUserFromDepartmentPic(AssetAssignmentVm model)
        {
            if (model == null || !string.IsNullOrWhiteSpace(model.ToUserId))
            {
                return;
            }

            var pic = ResolveDepartmentPicUserId(model.ToDepartmentId);
            if (!string.IsNullOrWhiteSpace(pic))
            {
                model.ToUserId = pic;
            }
        }

        private bool ApplyPicPlacementChoice(AssetAssignmentVm model)
        {
            if (model == null)
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(model.ToUserId))
            {
                ViewBag.RequirePicPlacement = false;
                return true;
            }

            var pic = ResolveDepartmentPicUserId(model.ToDepartmentId);
            if (string.IsNullOrWhiteSpace(pic))
            {
                ViewBag.RequirePicPlacement = false;
                return true;
            }

            var choice = (model.PicPlacementChoice ?? string.Empty).Trim();
            if (string.Equals(choice, "Pic", StringComparison.OrdinalIgnoreCase))
            {
                model.ToUserId = pic;
                ViewBag.RequirePicPlacement = false;
                return true;
            }

            if (string.Equals(choice, "Pool", StringComparison.OrdinalIgnoreCase))
            {
                ViewBag.RequirePicPlacement = false;
                return true;
            }

            var dept = BuildDepartmentService().GetById(model.ToDepartmentId.Value);
            var picUser = BuildUserService().GetById(pic);
            ViewBag.RequirePicPlacement = true;
            ViewBag.PicPlacementValue = choice;
            ViewBag.PicUserName = picUser == null ? pic : BuildUserLabel(picUser);
            ViewBag.PicRoleLabel = dept != null && dept.DepartmentKind == AssetManagement.Domain.Enums.DepartmentKind.Class
                ? "class teacher"
                : "room custodian";
            ViewBag.PicTargetDepartmentName = dept == null ? "target location" : dept.Name;
            ModelState.AddModelError(
                "PicPlacementChoice",
                "This Class/Room has a person in charge. Choose whether to put the asset under that person or leave it as a department pool.");
            return false;
        }

        private AssetManagement.Domain.Enums.DepartmentKind? ResolveDepartmentKind(int? departmentId)
        {
            if (!departmentId.HasValue)
            {
                return null;
            }

            var dept = GetActiveDepartments().FirstOrDefault(d => d.Id == departmentId.Value);
            return dept == null ? (AssetManagement.Domain.Enums.DepartmentKind?)null : dept.DepartmentKind;
        }

        private void ApplyDepartmentDispositionViewBag(Asset asset, int? selectedDepartmentId, string disposition, bool needsDisposition)
        {
            var departments = GetActiveDepartments();
            ViewBag.RequireDepartmentDisposition = needsDisposition;
            ViewBag.DepartmentDispositionValue = disposition;
            // Move must still be an allowed move (AssetMoveRules); otherwise the prompt disables Move with the rule message.
            var fromKindVm = asset != null && asset.DepartmentId > 0 ? departments.FirstOrDefault(d => d.Id == asset.DepartmentId) : null;
            var toKindVm = selectedDepartmentId.HasValue ? departments.FirstOrDefault(d => d.Id == selectedDepartmentId.Value) : null;
            ViewBag.DepartmentMoveBlockedMessage = needsDisposition && toKindVm != null
                && !AssetMoveRules.IsAllowedAssignmentTarget(
                    fromKindVm == null ? (AssetManagement.Domain.Enums.DepartmentKind?)null : fromKindVm.DepartmentKind,
                    fromKindVm != null && !fromKindVm.ParentDepartmentId.HasValue,
                    toKindVm.DepartmentKind,
                    !toKindVm.ParentDepartmentId.HasValue)
                ? AssetMoveRules.AssignmentRefusedMessage
                : null;
            ViewBag.AssetDepartmentName = asset != null && asset.DepartmentId > 0
                ? (DepartmentUserWorkflowHelper.ResolveDepartmentDisplayName(asset.DepartmentId, departments) ?? "current department")
                : "current department";
            ViewBag.SelectedDepartmentName = selectedDepartmentId.HasValue
                ? (DepartmentUserWorkflowHelper.ResolveDepartmentDisplayName(selectedDepartmentId, departments) ?? "selected department")
                : "selected department";
        }

    }
}
