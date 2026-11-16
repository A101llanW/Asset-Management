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
    /// <summary>
    /// Migration 116: company-managed sections. Every company (school or not) creates, renames, orders, activates and
    /// deactivates its own sections and one level of sub-groups, and assigns its units to them. Nothing is hardcoded;
    /// a new company has none and every section control is hidden until it creates one. Every change is audited.
    /// </summary>
    public class OrganizationSectionService : IOrganizationSectionService
    {
        public const string AuditEntity = "OrganizationSection";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IUserService _userService;
        private readonly IAuditWriter _auditWriter;

        public OrganizationSectionService(
            IUnitOfWork unitOfWork,
            IOrganizationScopeService organizationScope,
            IUserService userService,
            IAuditWriter auditWriter = null)
        {
            _unitOfWork = unitOfWork;
            _organizationScope = organizationScope;
            _userService = userService;
            _auditWriter = auditWriter;
        }

        /// <summary>The tenant-filtered sections of the current company; empty when the 116 schema is not there yet.</summary>
        public static SectionCatalog LoadCatalog(IUnitOfWork unitOfWork)
        {
            if (unitOfWork == null)
            {
                return SectionCatalog.Empty;
            }

            try
            {
#pragma warning disable 618
                var repository = unitOfWork.Repository<OrganizationSection>();
                var rows = repository == null ? null : repository.GetAll();
                return rows == null ? SectionCatalog.Empty : new SectionCatalog(rows.ToList());
#pragma warning restore 618
            }
            catch (Exception ex)
            {
                if (SectionRules.IsMissingSectionSchema(ex))
                {
                    return SectionCatalog.Empty;
                }

                throw;
            }
        }

        public SectionCatalog GetCatalog()
        {
            return LoadCatalog(_unitOfWork);
        }

        public IList<OrganizationSectionRowVm> GetRows()
        {
            var catalog = GetCatalog();
            var users = GetUsers().ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
            var departments = GetDepartments();
            return catalog.Ordered(false).Select(x => new OrganizationSectionRowVm
            {
                Id = x.Id,
                ParentSectionId = x.ParentSectionId,
                ParentName = catalog.Get(x.ParentSectionId) == null ? null : catalog.Get(x.ParentSectionId).Name,
                Code = x.Code,
                Name = x.Name,
                Label = catalog.Label(x.Id),
                DisplayOrder = x.DisplayOrder,
                IsActive = x.IsActive,
                TagPrefix = x.TagPrefix,
                HeadName = UserName(users, x.HeadUserId),
                DeputyName = UserName(users, x.DeputyHeadUserId),
                HeadSeesAllAssets = x.HeadSeesAllAssets,
                DeputySeesAllAssets = x.DeputySeesAllAssets,
                DeputyMayApproveWhenHeadAway = x.DeputyMayApproveWhenHeadAway,
                HeadIsAway = x.HeadIsAway,
                UnitCount = departments.Count(d => d.IsActive && d.SectionId == x.Id)
            }).ToList();
        }

        public OrganizationSectionEditVm GetForEdit(int id)
        {
            var entity = GetCatalog().Get(id);
            if (entity == null)
            {
                return null;
            }

            return new OrganizationSectionEditVm
            {
                Id = entity.Id,
                ParentSectionId = entity.ParentSectionId,
                Code = entity.Code,
                Name = entity.Name,
                DisplayOrder = entity.DisplayOrder,
                IsActive = entity.IsActive,
                TagPrefix = entity.TagPrefix,
                HeadUserId = entity.HeadUserId,
                DeputyHeadUserId = entity.DeputyHeadUserId,
                HeadSeesAllAssets = entity.HeadSeesAllAssets,
                DeputySeesAllAssets = entity.DeputySeesAllAssets,
                DeputyMayApproveWhenHeadAway = entity.DeputyMayApproveWhenHeadAway,
                HeadIsAway = entity.HeadIsAway
            };
        }

        public int Save(OrganizationSectionEditVm model)
        {
            if (model == null)
            {
                throw new BusinessException("Nothing to save.");
            }

            var orgId = RequireOrganizationId();
            var catalog = GetCatalog();
            var existing = model.Id > 0 ? catalog.Get(model.Id) : null;
            if (model.Id > 0 && existing == null)
            {
                throw new BusinessException("Section not found in this company.");
            }

            var candidate = new OrganizationSection
            {
                Id = model.Id,
                OrganizationId = orgId,
                ParentSectionId = model.ParentSectionId.HasValue && model.ParentSectionId.Value > 0 ? model.ParentSectionId : null,
                Code = SectionRules.NormalizeCode(model.Code),
                Name = SectionRules.NormalizeName(model.Name),
                DisplayOrder = model.DisplayOrder,
                IsActive = model.IsActive,
                TagPrefix = string.IsNullOrWhiteSpace(model.TagPrefix) ? null : (System.Text.RegularExpressions.Regex.IsMatch(model.TagPrefix.Trim(), "^[A-Za-z0-9-]+$") ? AssetTagPrefixResolver.NormalizePrefix(model.TagPrefix) : null) ?? model.TagPrefix.Trim(),
                HeadUserId = Blank(model.HeadUserId),
                DeputyHeadUserId = Blank(model.DeputyHeadUserId),
                HeadSeesAllAssets = model.HeadSeesAllAssets,
                DeputySeesAllAssets = model.DeputySeesAllAssets,
                DeputyMayApproveWhenHeadAway = model.DeputyMayApproveWhenHeadAway,
                HeadIsAway = model.HeadIsAway
            };

            // Allan 2026-11-16: a sub-group is grouping / filtering only; whatever was posted for head, deputy, approval,
            // visibility or tag prefix is dropped (the parent section's apply).
            if (candidate.ParentSectionId.HasValue)
            {
                SectionRules.ClearOwnSettings(candidate);
            }

            var errors = SectionRules.Validate(candidate, catalog.All).ToList();
            var activeUsers = new HashSet<string>(GetUsers().Where(x => x.IsActive).Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            if (candidate.HeadUserId != null && !activeUsers.Contains(candidate.HeadUserId) && (existing == null || !string.Equals(existing.HeadUserId, candidate.HeadUserId, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add("The head must be an active user of this company.");
            }

            if (candidate.DeputyHeadUserId != null && !activeUsers.Contains(candidate.DeputyHeadUserId) && (existing == null || !string.Equals(existing.DeputyHeadUserId, candidate.DeputyHeadUserId, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add("The deputy must be an active user of this company.");
            }

            if (existing != null && existing.IsActive && !candidate.IsActive)
            {
                var blocked = DeactivateBlockedReason(existing.Id, catalog);
                if (blocked != null)
                {
                    errors.Add(blocked);
                }
            }

            if (candidate.IsActive && candidate.ParentSectionId.HasValue)
            {
                var parent = catalog.Get(candidate.ParentSectionId);
                if (parent != null && !parent.IsActive)
                {
                    errors.Add("The parent section " + parent.Name + " is inactive.");
                }
            }

            if (errors.Count > 0)
            {
                throw new BusinessException(string.Join(" ", errors.ToArray()));
            }

            var now = DateTime.UtcNow;
            if (existing == null)
            {
                candidate.Id = 0;
                candidate.CreatedAt = now;
                _unitOfWork.Repository<OrganizationSection>().Add(candidate);
                EnsureStageRoles(orgId, now);
                _unitOfWork.SaveChanges();
                Audit("Sections.Create", candidate.Id, null, Describe(candidate));
                return candidate.Id;
            }

            var before = Describe(existing);
            existing.ParentSectionId = candidate.ParentSectionId;
            existing.Code = candidate.Code;
            existing.Name = candidate.Name;
            existing.DisplayOrder = candidate.DisplayOrder;
            existing.IsActive = candidate.IsActive;
            existing.TagPrefix = candidate.TagPrefix;
            existing.HeadUserId = candidate.HeadUserId;
            existing.DeputyHeadUserId = candidate.DeputyHeadUserId;
            existing.HeadSeesAllAssets = candidate.HeadSeesAllAssets;
            existing.DeputySeesAllAssets = candidate.DeputySeesAllAssets;
            existing.DeputyMayApproveWhenHeadAway = candidate.DeputyMayApproveWhenHeadAway;
            existing.HeadIsAway = candidate.HeadIsAway;
            existing.UpdatedAt = now;
            _unitOfWork.Repository<OrganizationSection>().Update(existing);
            EnsureStageRoles(orgId, now);
            _unitOfWork.SaveChanges();
            Audit("Sections.Edit", existing.Id, before, Describe(existing));
            return existing.Id;
        }

        public void SetActive(int id, bool active)
        {
            var catalog = GetCatalog();
            var entity = catalog.Get(id);
            if (entity == null)
            {
                throw new BusinessException("Section not found in this company.");
            }

            if (entity.IsActive == active)
            {
                return;
            }

            if (!active)
            {
                var blocked = DeactivateBlockedReason(id, catalog);
                if (blocked != null)
                {
                    throw new BusinessException(blocked);
                }
            }
            else if (entity.ParentSectionId.HasValue)
            {
                var parent = catalog.Get(entity.ParentSectionId);
                if (parent != null && !parent.IsActive)
                {
                    throw new BusinessException("Activate the parent section " + parent.Name + " first.");
                }
            }

            entity.IsActive = active;
            entity.UpdatedAt = DateTime.UtcNow;
            _unitOfWork.Repository<OrganizationSection>().Update(entity);
            _unitOfWork.SaveChanges();
            Audit(active ? "Sections.Activate" : "Sections.Deactivate", id, "IsActive=" + !active, "IsActive=" + active);
        }

        public IList<SectionAssignUnitVm> GetAssignableUnits()
        {
            var catalog = GetCatalog();
            var departments = GetDepartments().Where(x => x.IsActive).ToList();
            var byId = departments.ToDictionary(x => x.Id);
            var children = departments.Where(x => x.ParentDepartmentId.HasValue).ToLookup(x => x.ParentDepartmentId.Value);
            var result = new List<SectionAssignUnitVm>();
            var visited = new HashSet<int>();
            Action<Department, int> walk = null;
            walk = (unit, depth) =>
            {
                if (!visited.Add(unit.Id))
                {
                    return;
                }

                Department parent;
                result.Add(new SectionAssignUnitVm
                {
                    Id = unit.Id,
                    Name = unit.Name,
                    KindLabel = DepartmentHierarchyRules.DisplayLabel(unit.DepartmentKind),
                    ParentName = unit.ParentDepartmentId.HasValue && byId.TryGetValue(unit.ParentDepartmentId.Value, out parent) ? parent.Name : null,
                    SectionId = unit.SectionId,
                    SectionLabel = catalog.LabelOrNone(unit.SectionId),
                    Depth = depth
                });
                foreach (var child in children[unit.Id].OrderBy(x => DepartmentSectionHelper.EffectiveSortNumber(x.SortOrder, x.Code)).ThenBy(x => x.Name))
                {
                    walk(child, depth + 1);
                }
            };

            var roots = departments.Where(x => !x.ParentDepartmentId.HasValue || !byId.ContainsKey(x.ParentDepartmentId.Value))
                .OrderBy(x => x.DepartmentKind == DepartmentKind.Grade ? 1 : 0)
                .ThenBy(x => DepartmentSectionHelper.EffectiveSortNumber(x.SortOrder, x.Code))
                .ThenBy(x => x.Name);
            foreach (var root in roots)
            {
                walk(root, 0);
            }

            return result;
        }

        public int AssignUnits(SectionAssignVm model)
        {
            if (model == null || model.DepartmentIds == null || model.DepartmentIds.Count == 0)
            {
                throw new BusinessException("Pick at least one unit.");
            }

            RequireOrganizationId();
            var catalog = GetCatalog();
            if (model.SectionId.HasValue)
            {
                var target = catalog.Get(model.SectionId);
                if (target == null)
                {
                    throw new BusinessException("Section not found in this company.");
                }

                if (!target.IsActive)
                {
                    throw new BusinessException("The section " + target.Name + " is inactive.");
                }
            }

            var departments = GetDepartments();
            var byId = departments.ToDictionary(x => x.Id);
            var children = departments.Where(x => x.ParentDepartmentId.HasValue).ToLookup(x => x.ParentDepartmentId.Value);
            var toChange = new List<Department>();
            var seen = new HashSet<int>();
            foreach (var id in model.DepartmentIds.Distinct())
            {
                Department unit;
                if (!byId.TryGetValue(id, out unit))
                {
                    throw new BusinessException("Unit " + id + " was not found in this company.");
                }

                var stack = new Stack<Department>();
                stack.Push(unit);
                while (stack.Count > 0)
                {
                    var current = stack.Pop();
                    if (!seen.Add(current.Id))
                    {
                        continue;
                    }

                    toChange.Add(current);
                    if (model.IncludeChildren)
                    {
                        foreach (var child in children[current.Id])
                        {
                            stack.Push(child);
                        }
                    }
                }
            }

            var changed = 0;
            var now = DateTime.UtcNow;
            foreach (var unit in toChange.Where(x => x.SectionId != model.SectionId))
            {
                var old = unit.SectionId;
                unit.SectionId = model.SectionId;
                unit.UpdatedAt = now;
                _unitOfWork.Repository<Department>().Update(unit);
                _auditWriter?.Write(
                    "Departments.Section",
                    nameof(Department),
                    unit.Id.ToString(),
                    "SectionId=" + (old.HasValue ? old.Value.ToString() : "null") + ";Section=" + catalog.LabelOrNone(old),
                    unit.Name + ";SectionId=" + (model.SectionId.HasValue ? model.SectionId.Value.ToString() : "null") + ";Section=" + catalog.LabelOrNone(model.SectionId));
                changed++;
            }

            if (changed > 0)
            {
                _unitOfWork.SaveChanges();
            }

            return changed;
        }

        /// <summary>
        /// The two Section Head stage roles, created (once per company) the first time it saves a section, so the
        /// approval setup can use them. They carry no permissions and are not meant to be assigned to users.
        /// </summary>
        private void EnsureStageRoles(int orgId, DateTime now)
        {
#pragma warning disable 618
            var roles = _unitOfWork.Repository<Role>().GetAll().ToList();
#pragma warning restore 618
            foreach (var name in new[] { SectionApprovalRules.SectionHeadRoleName, SectionApprovalRules.SectionHeadAllRequestsRoleName })
            {
                if (roles.Any(x => string.Equals((x.Name ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var role = new Role
                {
                    OrganizationId = orgId,
                    Name = name,
                    Description = name == SectionApprovalRules.SectionHeadRoleName
                        ? "Approval stage: the section head (or permitted deputy) of the request's unit. Room / unit requests only. Do not assign to users."
                        : "Approval stage: the section head (or permitted deputy) of the request's unit, also for requests raised for a person. Do not assign to users.",
                    IsSystemRole = false,
                    IsActive = true,
                    CreatedAt = now
                };
                _unitOfWork.Repository<Role>().Add(role);
                Audit("Sections.StageRole", 0, null, "Role=" + name);
            }
        }

        private string DeactivateBlockedReason(int sectionId, SectionCatalog catalog)
        {
            var ids = catalog.ExpandIds(sectionId);
            var departments = GetDepartments();
            var unitIds = departments.Where(x => x.SectionId.HasValue && ids.Contains(x.SectionId.Value)).Select(x => (int?)x.Id).ToList();
            var assetCount = 0;
            var openRequests = 0;
            if (unitIds.Count > 0)
            {
                assetCount = _unitOfWork.Repository<Asset>().Count(x => x.IsActive && unitIds.Contains(x.DepartmentId));
                openRequests = _unitOfWork.Repository<PurchaseRequest>().Count(x => x.IsActive && x.ApprovalStatus == ApprovalStatus.Pending && (unitIds.Contains(x.DepartmentId) || unitIds.Contains(x.TargetDepartmentId)));
            }

            return SectionRules.DeactivateBlockedReason(sectionId, catalog, departments, openRequests, assetCount);
        }

        private IList<Department> GetDepartments()
        {
#pragma warning disable 618
            return _unitOfWork.Repository<Department>().GetAll().ToList();
#pragma warning restore 618
        }

        private IList<UserVm> GetUsers()
        {
            return _userService == null ? new List<UserVm>() : (_userService.GetAll() ?? Enumerable.Empty<UserVm>()).Where(x => x != null && !string.IsNullOrWhiteSpace(x.Id)).ToList();
        }

        private int RequireOrganizationId()
        {
            var orgId = _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
            if (!orgId.HasValue || orgId.Value <= 0)
            {
                throw new BusinessException("Sections are managed inside a company.");
            }

            return orgId.Value;
        }

        private void Audit(string action, int id, string oldValues, string newValues)
        {
            _auditWriter?.Write(action, AuditEntity, id.ToString(), oldValues, newValues);
        }

        private static string Describe(OrganizationSection x)
        {
            return "Code=" + x.Code + ";Name=" + x.Name + ";Parent=" + (x.ParentSectionId.HasValue ? x.ParentSectionId.Value.ToString() : "null")
                + ";Order=" + x.DisplayOrder + ";Active=" + x.IsActive + ";TagPrefix=" + x.TagPrefix + ";Head=" + x.HeadUserId
                + ";Deputy=" + x.DeputyHeadUserId + ";HeadSeesAll=" + x.HeadSeesAllAssets + ";DeputySeesAll=" + x.DeputySeesAllAssets
                + ";DeputyMayApprove=" + x.DeputyMayApproveWhenHeadAway + ";HeadAway=" + x.HeadIsAway;
        }

        private static string UserName(IDictionary<string, UserVm> users, string id)
        {
            UserVm user;
            if (string.IsNullOrWhiteSpace(id) || !users.TryGetValue(id.Trim(), out user))
            {
                return string.IsNullOrWhiteSpace(id) ? null : "(unknown user)";
            }

            var name = ((user.FirstName ?? string.Empty) + " " + (user.LastName ?? string.Empty)).Trim();
            return (name.Length == 0 ? user.Email : name) + (user.IsActive ? string.Empty : " (inactive)");
        }

        private static string Blank(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
