using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    public class DepartmentScopeService : IDepartmentScopeService, ISectionVisibilityScope
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserContext _currentUser;
        private readonly IUserService _userService;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAuthorizationService _authorizationService;
        private bool _profileLoaded;
        private UserVm _profile;
        private Role _role;
        private bool? _includesClassDepartmentAssets;
        private bool? _bypassesDepartmentScope;
        private List<int> _sectionScopeDepartmentIds;

        public DepartmentScopeService(
            IUnitOfWork unitOfWork,
            ICurrentUserContext currentUser,
            IUserService userService,
            IOrganizationScopeService organizationScope,
            IAuthorizationService authorizationService = null)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _userService = userService;
            _organizationScope = organizationScope;
            _authorizationService = authorizationService;
        }

        public bool BypassesDepartmentScope
        {
            get
            {
                if (!_bypassesDepartmentScope.HasValue)
                {
                    _bypassesDepartmentScope = ResolveBypassesDepartmentScope();
                }

                return _bypassesDepartmentScope.Value;
            }
        }

        /// <summary>
        /// True when the signed-in user is a member of the current organization with no department. Such a user
        /// gets organization-wide scope (see <see cref="AssetManagement.Application.Security.DepartmentScopeRules"/>).
        /// </summary>
        public bool IsUnassignedOrganizationWide
        {
            get
            {
                EnsureProfileLoaded();
                return AssetManagement.Application.Security.DepartmentScopeRules.IsUnassignedMember(_profile);
            }
        }

        /// <summary>
        /// Organization-wide scope is a capability (Assets.ViewAll), not a role name. Platform support
        /// impersonation keeps its bypass. Company Admin holds every tenant permission, so it is unchanged.
        /// A tenant member with no department is organization-wide too (2026-10-27): before, every list was empty
        /// and every Ensure* threw "not assigned to a department". Still tenant-bounded (repositories and SQL keep
        /// the OrganizationId filter); permissions still decide which modules and actions the user can use.
        /// </summary>
        private bool ResolveBypassesDepartmentScope()
        {
            if (_organizationScope != null && _organizationScope.IsImpersonating())
            {
                return true;
            }

            if (IsUnassignedOrganizationWide)
            {
                return true;
            }

            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (_authorizationService != null)
            {
                return AssetManagement.Application.Security.OrgCapabilities.HasOrgWideScope(_authorizationService, userId);
            }

            // No authorization service wired (legacy construction): fall back to the tenant-admin identity.
            if (_organizationScope != null && _organizationScope.IsCompanyAdmin())
            {
                return true;
            }

            EnsureProfileLoaded();
            return _role != null
                && AssetManagement.Application.Security.OrgCapabilities.IsTenantAdministratorRole(_role.Name, _role.IsSystemRole);
        }

        public bool IncludesClassDepartmentAssets
        {
            get
            {
                if (BypassesDepartmentScope)
                {
                    return false;
                }

                if (!_includesClassDepartmentAssets.HasValue)
                {
                    _includesClassDepartmentAssets = ResolveIncludesClassDepartmentAssets();
                }

                return _includesClassDepartmentAssets.Value;
            }
        }

        public int? ScopedDepartmentId
        {
            get
            {
                EnsureProfileLoaded();
                return BypassesDepartmentScope ? null : _profile?.DepartmentId;
            }
        }

        /// <summary>Migration 116: see <see cref="ISectionVisibilityScope"/>.</summary>
        public string SectionScopeUserId
        {
            get
            {
                return HasWholeSectionVisibility() ? (_currentUser == null ? null : _currentUser.UserId) : null;
            }
        }

        /// <summary>Migration 116: units of every section the user sees in full (head / deputy with the per-person switch on).</summary>
        public IList<int> SectionScopeDepartmentIds
        {
            get
            {
                if (_sectionScopeDepartmentIds == null)
                {
                    _sectionScopeDepartmentIds = ResolveSectionScopeDepartmentIds();
                }

                return _sectionScopeDepartmentIds;
            }
        }

        private bool _wholeSection;

        private bool HasWholeSectionVisibility()
        {
            return SectionScopeDepartmentIds != null && _wholeSection;
        }

        private List<int> ResolveSectionScopeDepartmentIds()
        {
            _wholeSection = false;
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId) || _unitOfWork == null || BypassesDepartmentScope)
            {
                return new List<int>();
            }

            var catalog = OrganizationSectionService.LoadCatalog(_unitOfWork);
            var sectionIds = SectionVisibilityRules.VisibleSectionIds(catalog, userId);
            if (sectionIds.Count == 0)
            {
                return new List<int>();
            }

            _wholeSection = true;
#pragma warning disable 618
            var departments = _unitOfWork.Repository<Department>().GetAll().ToList();
#pragma warning restore 618
            return departments.Where(x => x.SectionId.HasValue && sectionIds.Contains(x.SectionId.Value)).Select(x => x.Id).ToList();
        }

        public IQueryable<Asset> ApplyAssetScope(IQueryable<Asset> query)
        {
            if (query == null)
            {
                return query;
            }

            if (BypassesDepartmentScope)
            {
                return query;
            }

            var departmentId = ScopedDepartmentId;
            var sectionIds = SectionScopeDepartmentIds.Select(x => (int?)x).ToList();
            if (!departmentId.HasValue)
            {
                return sectionIds.Count > 0 ? query.Where(x => sectionIds.Contains(x.DepartmentId)) : query.Where(x => false);
            }

            if (IncludesClassDepartmentAssets)
            {
                return query.Where(x =>
                    x.DepartmentId == departmentId.Value
                    || sectionIds.Contains(x.DepartmentId)
                    || (x.DepartmentId.HasValue && IsClassDepartmentId(x.DepartmentId.Value)));
            }

            if (sectionIds.Count > 0)
            {
                return query.Where(x => x.DepartmentId == departmentId.Value || sectionIds.Contains(x.DepartmentId));
            }

            return query.Where(x => x.DepartmentId == departmentId.Value);
        }

        public IQueryable<Department> ApplyDepartmentScope(IQueryable<Department> query)
        {
            if (query == null)
            {
                return query;
            }

            if (BypassesDepartmentScope)
            {
                return query;
            }

            var departmentId = ScopedDepartmentId;
            var sectionIds = SectionScopeDepartmentIds.ToList();
            if (!departmentId.HasValue)
            {
                return sectionIds.Count > 0 ? query.Where(x => sectionIds.Contains(x.Id)) : query.Where(x => false);
            }

            if (IncludesClassDepartmentAssets)
            {
                return query.Where(x =>
                    x.Id == departmentId.Value
                    || sectionIds.Contains(x.Id)
                    || (x.IsActive && x.DepartmentKind == DepartmentKind.Class));
            }

            if (sectionIds.Count > 0)
            {
                return query.Where(x => x.Id == departmentId.Value || sectionIds.Contains(x.Id));
            }

            return query.Where(x => x.Id == departmentId.Value);
        }

        public int CountVisibleDepartments(bool activeOnly = true)
        {
            var query = ApplyDepartmentScope(_unitOfWork.Repository<Department>().Query());
            if (activeOnly)
            {
                query = query.Where(x => x.IsActive);
            }

            return query.Count();
        }

        public void EnsureCanAccessAsset(Asset asset)
        {
            if (asset == null || BypassesDepartmentScope)
            {
                return;
            }

            if (asset.DepartmentId.HasValue && SectionScopeDepartmentIds.Contains(asset.DepartmentId.Value))
            {
                return;
            }

            var departmentId = ScopedDepartmentId;
            if (!departmentId.HasValue)
            {
                throw new BusinessException("Your account is not assigned to a department. Contact an administrator.");
            }

            if (asset.DepartmentId != departmentId.Value)
            {
                if (IncludesClassDepartmentAssets
                    && asset.DepartmentId.HasValue
                    && IsClassDepartmentId(asset.DepartmentId.Value))
                {
                    return;
                }

                var userId = _currentUser == null ? null : _currentUser.UserId;
                if (!string.IsNullOrWhiteSpace(userId)
                    && (ApprovalWorkflowHelper.CanAccessAssetForPendingApproval(
                            _unitOfWork,
                            _userService,
                            userId,
                            asset,
                            BypassesDepartmentScope)
                        || ApprovalWorkflowHelper.CanAccessAssetForReceiving(_unitOfWork, userId, asset)))
                {
                    return;
                }

                throw new BusinessException("This asset belongs to another department. Only administrators can access it.");
            }
        }

        public void EnsureCanAccessDepartment(Department department)
        {
            if (department == null || BypassesDepartmentScope || SectionScopeDepartmentIds.Contains(department.Id))
            {
                return;
            }

            var departmentId = ScopedDepartmentId;
            if (!departmentId.HasValue)
            {
                throw new BusinessException("Your account is not assigned to a department. Contact an administrator.");
            }

            if (department.Id != departmentId.Value)
            {
                if (IncludesClassDepartmentAssets
                    && department.IsActive
                    && department.DepartmentKind == DepartmentKind.Class)
                {
                    return;
                }

                throw new BusinessException("This department is outside your scope. Only administrators can access it.");
            }
        }

        public void EnsureCanAccessDepartmentId(int departmentId)
        {
            if (BypassesDepartmentScope || SectionScopeDepartmentIds.Contains(departmentId))
            {
                return;
            }

            var scopedDepartmentId = ScopedDepartmentId;
            if (!scopedDepartmentId.HasValue)
            {
                throw new BusinessException("Your account is not assigned to a department. Contact an administrator.");
            }

            if (departmentId != scopedDepartmentId.Value)
            {
                if (IncludesClassDepartmentAssets)
                {
                    var department = _unitOfWork.Repository<Department>().GetById(departmentId);
                    if (department != null
                        && department.IsActive
                        && department.DepartmentKind == DepartmentKind.Class)
                    {
                        return;
                    }
                }

                throw new BusinessException("This department is outside your scope. Only administrators can access it.");
            }
        }

        public void EnsureCanCreateForRequisitionTarget(Department department)
        {
            if (department == null)
            {
                throw new BusinessException("Department not found.");
            }

            if (!department.IsActive)
            {
                throw new BusinessException("Requisition target department is not active.");
            }

            if (!department.IsRequisitionTarget)
            {
                throw new BusinessException("Requisition target must be a leaf department (class or admin unit).");
            }

            // Allan 2026-11-02 (answers 1 and 2, corrected 14:34 EAT): one shared scope rule (RequisitionTargetScope).
            // Raising needs Purchases.Create (department membership alone is not enough). Organisation-wide for
            // Purchases.CreateForAnyDepartment, the tenant administrator and a member with no department; a department
            // user raises for their own department and the units below it. Assets.ViewAll and Assets.Transfer do not
            // widen it (2026-10-29 #10; the old Class exception for Assets.Transfer is gone).
            GetRequisitionTargetScope().EnsureContains(department);
        }

        /// <summary>The requisition target scope of the signed-in user (see RequisitionTargetScope).</summary>
        public AssetManagement.Application.Security.RequisitionTargetScope GetRequisitionTargetScope()
        {
            EnsureProfileLoaded();
            var ownDepartmentId = _profile == null ? null : _profile.DepartmentId;
            if (IsTenantAdministrator())
            {
                return AssetManagement.Application.Security.RequisitionTargetScope.OrganizationWideScope();
            }

            var canCreate = CanCreateRequisitions();
            var canCreateForAny = CanCreateForAnyDepartment() || (_authorizationService == null && BypassesDepartmentScope);
            var repository = _unitOfWork == null ? null : _unitOfWork.Repository<Department>();
            var all = repository == null ? null : repository.GetAll();
            var departments = all == null ? new List<Department>() : all.ToList();
            return AssetManagement.Application.Security.RequisitionTargetScope.Resolve(
                canCreate,
                canCreateForAny,
                false,
                ownDepartmentId,
                departments);
        }

        /// <summary>The tenant administrator (Company Admin or support impersonation) raises for any valid room.</summary>
        private bool IsTenantAdministrator()
        {
            if (_organizationScope != null && (_organizationScope.IsImpersonating() || _organizationScope.IsCompanyAdmin()))
            {
                return true;
            }

            EnsureProfileLoaded();
            return _role != null
                && AssetManagement.Application.Security.OrgCapabilities.IsTenantAdministratorRole(_role.Name, _role.IsSystemRole);
        }

        /// <summary>
        /// Allan 2026-11-02 correction 2: raising needs the requisition create permission (Purchases.Create), for
        /// department users and organisation-wide (no department / create-for-any) users alike. Without an
        /// authorization service (legacy construction) the controller's Purchases.Create filter is the gate.
        /// </summary>
        private bool CanCreateRequisitions()
        {
            if (_authorizationService == null)
            {
                return true;
            }

            var userId = _currentUser == null ? null : _currentUser.UserId;
            return !string.IsNullOrWhiteSpace(userId)
                && _authorizationService.HasPermission(userId, AssetManagement.Application.Security.RequisitionAccessRules.CreatePermission);
        }

        private bool CanCreateForAnyDepartment()
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            return !string.IsNullOrWhiteSpace(userId)
                && _authorizationService != null
                && _authorizationService.HasPermission(userId, "Purchases.CreateForAnyDepartment");
        }

        private bool ResolveIncludesClassDepartmentAssets()
        {
            var userId = _currentUser == null ? null : _currentUser.UserId;
            return !string.IsNullOrWhiteSpace(userId)
                && _authorizationService != null
                && _authorizationService.HasPermission(userId, "Assets.Transfer");
        }

        private bool IsClassDepartmentId(int departmentId)
        {
            if (_unitOfWork == null)
            {
                return false;
            }

            var department = _unitOfWork.Repository<Department>().GetById(departmentId);
            return department != null
                && department.IsActive
                && department.DepartmentKind == DepartmentKind.Class;
        }

        private void EnsureProfileLoaded()
        {
            if (_profileLoaded)
            {
                return;
            }

            _profileLoaded = true;
            var userId = _currentUser == null ? null : _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                return;
            }

            _profile = _userService.GetById(userId);
            if (_profile != null && _profile.RoleId.HasValue)
            {
                _role = _unitOfWork.Repository<Role>().GetById(_profile.RoleId.Value);
            }
        }
    }
}
