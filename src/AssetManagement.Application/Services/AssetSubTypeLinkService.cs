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
    /// Linked items (migration 114, Allan 2026-11-09): "create a place on the system for linking similar assets between
    /// senior and kg and prep ... this assets exist with different names but are the same thing".
    /// Rules enforced here (and again by the database for the type rule):
    ///   * sub-types only; every member has the group's AssetTypeId (no cross-type links);
    ///   * a sub-type belongs to at most one group; members are active sub-types of the current company;
    ///   * at least two members; the report name is a member's name or a custom name, unique per company.
    /// Nothing is merged or renamed: tags, assets, prices and history stay on each sub-type.
    /// When migration 114 is not applied every read returns empty and every write is refused with a clear message.
    /// </summary>
    public class AssetSubTypeLinkService : IAssetSubTypeLinkService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IAssetSubTypeLinkAvailability _availability;
        private readonly IAuditWriter _auditWriter;
        private readonly ICurrentUserContext _currentUser;

        public AssetSubTypeLinkService(
            IUnitOfWork unitOfWork,
            IOrganizationScopeService organizationScope,
            IAssetSubTypeLinkAvailability availability,
            IAuditWriter auditWriter = null,
            ICurrentUserContext currentUser = null)
        {
            _unitOfWork = unitOfWork;
            _organizationScope = organizationScope;
            _availability = availability;
            _auditWriter = auditWriter;
            _currentUser = currentUser;
        }

        public bool IsAvailable
        {
            get { return _availability != null && _availability.IsAvailable(); }
        }

        public IList<AssetSubTypeLinkGroupVm> GetGroups()
        {
            int organizationId;
            if (!TryGetOrganization(out organizationId))
            {
                return new List<AssetSubTypeLinkGroupVm>();
            }

            var groups = LoadGroups(organizationId);
            var members = LoadMembers(organizationId);
            return groups
                .Select(g => MapGroup(g, members.Where(m => m.GroupId == g.Id).ToList()))
                .OrderBy(x => x.ReportName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public AssetSubTypeLinkGroupVm GetGroup(int id)
        {
            int organizationId;
            if (!TryGetOrganization(out organizationId))
            {
                return null;
            }

            var group = FindGroup(organizationId, id);
            if (group == null)
            {
                return null;
            }

            var groupId = group.Id;
            var members = _unitOfWork.Repository<AssetSubTypeLinkMember>()
                .Find(x => x.GroupId == groupId)
                .Where(x => x.OrganizationId == organizationId)
                .ToList();
            return MapGroup(group, members);
        }

        public AssetSubTypeLinkInfo GetLinkForSubType(int assetSubTypeId)
        {
            int organizationId;
            if (assetSubTypeId <= 0 || !TryGetOrganization(out organizationId))
            {
                return null;
            }

            var member = _unitOfWork.Repository<AssetSubTypeLinkMember>()
                .Find(x => x.AssetSubTypeId == assetSubTypeId)
                .FirstOrDefault(x => x.OrganizationId == organizationId);
            if (member == null)
            {
                return null;
            }

            var group = FindGroup(organizationId, member.GroupId);
            return group == null ? null : new AssetSubTypeLinkInfo { GroupId = group.Id, ReportName = group.ReportName, AssetTypeId = group.AssetTypeId };
        }

        public IDictionary<int, AssetSubTypeLinkInfo> GetMemberMap()
        {
            var map = new Dictionary<int, AssetSubTypeLinkInfo>();
            int organizationId;
            if (!TryGetOrganization(out organizationId))
            {
                return map;
            }

            var groups = LoadGroups(organizationId).ToDictionary(x => x.Id);
            foreach (var member in LoadMembers(organizationId))
            {
                AssetSubTypeLinkGroup group;
                if (groups.TryGetValue(member.GroupId, out group) && !map.ContainsKey(member.AssetSubTypeId))
                {
                    map[member.AssetSubTypeId] = new AssetSubTypeLinkInfo { GroupId = group.Id, ReportName = group.ReportName, AssetTypeId = group.AssetTypeId };
                }
            }

            return map;
        }

        public IList<AssetSubTypeLinkCandidateVm> GetCandidates(int assetTypeId, int? editingGroupId)
        {
            int organizationId;
            if (assetTypeId <= 0 || !TryGetOrganization(out organizationId))
            {
                return new List<AssetSubTypeLinkCandidateVm>();
            }

            var memberMap = GetMemberMap();
            return _unitOfWork.Repository<AssetSubType>()
                .Find(x => x.AssetTypeId == assetTypeId && x.IsActive)
                .Where(x => x.OrganizationId == organizationId)
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(x =>
                {
                    AssetSubTypeLinkInfo link;
                    memberMap.TryGetValue(x.Id, out link);
                    var inOtherGroup = link != null && (!editingGroupId.HasValue || link.GroupId != editingGroupId.Value);
                    return new AssetSubTypeLinkCandidateVm
                    {
                        Id = x.Id,
                        Name = AssetSubTypeNormalizer.NormalizeName(x.Name),
                        AssetTypeId = x.AssetTypeId,
                        LinkedGroupId = inOtherGroup ? link.GroupId : (int?)null,
                        LinkedGroupName = inOtherGroup ? link.ReportName : null
                    };
                })
                .ToList();
        }

        public int Create(AssetSubTypeLinkEditVm model)
        {
            var organizationId = RequireWritable();
            var validated = Validate(organizationId, model, null);
            var now = DateTime.UtcNow;
            var group = new AssetSubTypeLinkGroup
            {
                OrganizationId = organizationId,
                AssetTypeId = validated.AssetTypeId,
                ReportName = validated.ReportName,
                CreatedById = _currentUser == null ? null : _currentUser.UserId,
                CreatedAt = now,
                IsActive = true
            };

            _unitOfWork.ExecuteInTransaction(() =>
            {
                _unitOfWork.Repository<AssetSubTypeLinkGroup>().Add(group);
                _unitOfWork.SaveChanges();
                foreach (var subType in validated.Members)
                {
                    _unitOfWork.Repository<AssetSubTypeLinkMember>().Add(NewMember(organizationId, group.Id, subType, now));
                }

                _unitOfWork.SaveChanges();
            });

            Audit(AssetSubTypeLinkRules.AuditCreate, group.Id, null, Describe(group.ReportName, validated.Members));
            return group.Id;
        }

        public void Update(AssetSubTypeLinkEditVm model)
        {
            var organizationId = RequireWritable();
            if (model == null || model.Id <= 0)
            {
                throw new BusinessException("Linked item not found.");
            }

            var group = FindGroup(organizationId, model.Id);
            if (group == null)
            {
                throw new BusinessException("Linked item not found.");
            }

            if (model.AssetTypeId > 0 && model.AssetTypeId != group.AssetTypeId)
            {
                throw new BusinessException("The asset type of a linked item cannot be changed. Delete it and create a new one under the other type.");
            }

            model.AssetTypeId = group.AssetTypeId;
            var validated = Validate(organizationId, model, group.Id);
            var groupId = group.Id;
            var existing = _unitOfWork.Repository<AssetSubTypeLinkMember>()
                .Find(x => x.GroupId == groupId)
                .Where(x => x.OrganizationId == organizationId)
                .ToList();
            var oldDescription = Describe(group.ReportName, existing.Select(x => x.AssetSubTypeId));
            var keepIds = new HashSet<int>(validated.Members.Select(x => x.Id));
            var existingIds = new HashSet<int>(existing.Select(x => x.AssetSubTypeId));
            var now = DateTime.UtcNow;

            _unitOfWork.ExecuteInTransaction(() =>
            {
                foreach (var member in existing.Where(x => !keepIds.Contains(x.AssetSubTypeId)))
                {
                    _unitOfWork.Repository<AssetSubTypeLinkMember>().Remove(member);
                }

                group.ReportName = validated.ReportName;
                group.UpdatedAt = now;
                _unitOfWork.Repository<AssetSubTypeLinkGroup>().Update(group);
                _unitOfWork.SaveChanges();

                foreach (var subType in validated.Members.Where(x => !existingIds.Contains(x.Id)))
                {
                    _unitOfWork.Repository<AssetSubTypeLinkMember>().Add(NewMember(organizationId, group.Id, subType, now));
                }

                _unitOfWork.SaveChanges();
            });

            Audit(AssetSubTypeLinkRules.AuditEdit, group.Id, oldDescription, Describe(group.ReportName, validated.Members));
        }

        public void Delete(int id)
        {
            var organizationId = RequireWritable();
            var group = FindGroup(organizationId, id);
            if (group == null)
            {
                throw new BusinessException("Linked item not found.");
            }

            var groupId = group.Id;
            var members = _unitOfWork.Repository<AssetSubTypeLinkMember>()
                .Find(x => x.GroupId == groupId)
                .Where(x => x.OrganizationId == organizationId)
                .ToList();
            var description = Describe(group.ReportName, members.Select(x => x.AssetSubTypeId));
            _unitOfWork.ExecuteInTransaction(() =>
            {
                foreach (var member in members)
                {
                    _unitOfWork.Repository<AssetSubTypeLinkMember>().Remove(member);
                }

                _unitOfWork.SaveChanges();
                _unitOfWork.Repository<AssetSubTypeLinkGroup>().Remove(group);
                _unitOfWork.SaveChanges();
            });

            Audit(AssetSubTypeLinkRules.AuditDelete, groupId, description, null);
        }

        public IList<string> GetStockHints(int assetSubTypeId)
        {
            var link = GetLinkForSubType(assetSubTypeId);
            if (link == null)
            {
                return new List<string>();
            }

            int organizationId;
            TryGetOrganization(out organizationId);
            var statuses = AssetSubTypeLinkRules.FreeStockStatuses;
            var assets = _unitOfWork.Repository<Asset>();
            var ownFree = assets.Count(x => x.IsActive && x.AssetSubTypeId == assetSubTypeId && statuses.Contains(x.CurrentStatus));
            if (ownFree > 0)
            {
                return new List<string>();
            }

            var groupId = link.GroupId;
            var otherIds = _unitOfWork.Repository<AssetSubTypeLinkMember>()
                .Find(x => x.GroupId == groupId)
                .Where(x => x.OrganizationId == organizationId && x.AssetSubTypeId != assetSubTypeId)
                .Select(x => x.AssetSubTypeId)
                .Distinct()
                .ToArray();
            if (otherIds.Length == 0)
            {
                return new List<string>();
            }

            var freeUnits = new List<Asset>();
            foreach (var otherId in otherIds)
            {
                var memberId = otherId;
                freeUnits.AddRange(assets.Find(x => x.IsActive && x.AssetSubTypeId == memberId && statuses.Contains(x.CurrentStatus))
                    .Where(x => x.OrganizationId == organizationId));
            }

            var departmentIds = freeUnits.Where(x => x.DepartmentId.HasValue).Select(x => x.DepartmentId.Value).Distinct().ToArray();
            var sections = departmentIds.Length == 0
                ? new Dictionary<int, int?>()
                : _unitOfWork.Repository<Department>().Find(x => departmentIds.Contains(x.Id))
                    .Where(x => x.OrganizationId == organizationId)
                    .GroupBy(x => x.Id)
                    .ToDictionary(g => g.Key, g => g.First().SectionId);
            var catalog = OrganizationSectionService.LoadCatalog(_unitOfWork);
            // One line per linked sub-type (by its own name, so the user knows what to look for) and section.
            var hints = new List<string>();
            foreach (var subTypeGroup in freeUnits.GroupBy(x => x.AssetSubTypeId.Value)
                .Select(g => new { Name = ResolveSubTypeName(g.Key), Units = g.ToList() })
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                var bySection = subTypeGroup.Units.Select(x =>
                {
                    int? section;
                    return x.DepartmentId.HasValue && sections.TryGetValue(x.DepartmentId.Value, out section)
                        ? section
                        : null;
                })
                .GroupBy(x => x)
                .Select(g => new KeyValuePair<int?, int>(g.Key, g.Count()));
                hints.AddRange(AssetSubTypeLinkRules.BuildStockHints(ownFree, subTypeGroup.Name, bySection, catalog));
            }

            return hints;
        }

        private string ResolveSubTypeName(int assetSubTypeId)
        {
            var subType = _unitOfWork.Repository<AssetSubType>().GetById(assetSubTypeId);
            return subType == null ? "Sub-type #" + assetSubTypeId : AssetSubTypeNormalizer.NormalizeName(subType.Name);
        }

        /// <summary>
        /// Called when a sub-type is deactivated: it leaves its group (a linked item only joins active sub-types).
        /// Returns true when a membership was removed.
        /// </summary>
        public bool RemoveSubType(int assetSubTypeId)
        {
            int organizationId;
            if (assetSubTypeId <= 0 || !TryGetOrganization(out organizationId))
            {
                return false;
            }

            var members = _unitOfWork.Repository<AssetSubTypeLinkMember>()
                .Find(x => x.AssetSubTypeId == assetSubTypeId)
                .Where(x => x.OrganizationId == organizationId)
                .ToList();
            if (members.Count == 0)
            {
                return false;
            }

            foreach (var member in members)
            {
                _unitOfWork.Repository<AssetSubTypeLinkMember>().Remove(member);
            }

            _unitOfWork.SaveChanges();
            foreach (var member in members)
            {
                Audit(AssetSubTypeLinkRules.AuditMemberRemoved, member.GroupId, "sub-type #" + assetSubTypeId, "removed (sub-type deactivated)");
            }

            return true;
        }

        // ---------------------------------------------------------------- validation

        private sealed class ValidatedLink
        {
            public int AssetTypeId { get; set; }
            public string ReportName { get; set; }
            public IList<AssetSubType> Members { get; set; }
        }

        private ValidatedLink Validate(int organizationId, AssetSubTypeLinkEditVm model, int? currentGroupId)
        {
            if (model == null)
            {
                throw new BusinessException("Linked item details are required.");
            }

            if (model.AssetTypeId <= 0)
            {
                throw new BusinessException("Pick the asset type first: every linked sub-type must be under the same type.");
            }

            var assetTypeId = model.AssetTypeId;
            var assetType = _unitOfWork.Repository<AssetType>().GetById(assetTypeId);
            if (assetType == null || assetType.OrganizationId != organizationId)
            {
                throw new BusinessException("The selected asset type does not belong to this company.");
            }

            var ids = AssetSubTypeLinkRules.NormalizeMemberIds(model.MemberSubTypeIds);
            if (ids.Count < AssetSubTypeLinkRules.MinMembers)
            {
                throw new BusinessException("Pick at least two sub-types to link.");
            }

            new OrgReferenceValidator(_unitOfWork, _auditWriter).EnsureSubTypesInOrganization(
                organizationId, ids, "AssetSubTypeLinks", AssetSubTypeLinkRules.GroupTable, currentGroupId.HasValue ? currentGroupId.Value.ToString() : "new");

            var idArray = ids.ToArray();
            var subTypes = _unitOfWork.Repository<AssetSubType>()
                .Find(x => idArray.Contains(x.Id))
                .GroupBy(x => x.Id)
                .ToDictionary(g => g.Key, g => g.First());
            var members = new List<AssetSubType>();
            foreach (var id in ids)
            {
                AssetSubType subType;
                if (!subTypes.TryGetValue(id, out subType) || subType.OrganizationId != organizationId)
                {
                    throw new BusinessException("Sub-type #" + id + " does not belong to this company.");
                }

                if (!subType.IsActive)
                {
                    throw new BusinessException("\"" + subType.Name + "\" is inactive and cannot be linked.");
                }

                members.Add(subType);
            }

            var crossType = AssetSubTypeLinkRules.FindCrossTypeMembers(
                assetTypeId,
                members.Select(x => new KeyValuePair<int, int>(x.Id, x.AssetTypeId)));
            if (crossType.Count > 0)
            {
                var names = members.Where(x => crossType.Contains(x.Id)).Select(x => "\"" + x.Name + "\"");
                throw new BusinessException("Linked sub-types must all be under the asset type \"" + assetType.Name + "\". Not under it: "
                    + string.Join(", ", names.ToArray()) + ".");
            }

            var memberMap = GetMemberMap();
            foreach (var subType in members)
            {
                AssetSubTypeLinkInfo link;
                if (memberMap.TryGetValue(subType.Id, out link) && (!currentGroupId.HasValue || link.GroupId != currentGroupId.Value))
                {
                    throw new BusinessException("\"" + subType.Name + "\" is already linked in \"" + link.ReportName + "\". A sub-type can be in one linked item only.");
                }
            }

            string reportName;
            try
            {
                reportName = AssetSubTypeLinkRules.ResolveReportName(
                    model.ReportNameSource,
                    model.ReportNameSubTypeId,
                    model.CustomReportName,
                    members.ToDictionary(x => x.Id, x => AssetSubTypeNormalizer.NormalizeName(x.Name)));
            }
            catch (ArgumentException ex)
            {
                throw new BusinessException(ex.Message);
            }

            var duplicate = LoadGroups(organizationId)
                .Any(x => (!currentGroupId.HasValue || x.Id != currentGroupId.Value) && AssetSubTypeLinkRules.ReportNamesEqual(x.ReportName, reportName));
            if (duplicate)
            {
                throw new BusinessException("Another linked item is already called \"" + reportName + "\". Report names must be unique.");
            }

            return new ValidatedLink { AssetTypeId = assetTypeId, ReportName = reportName, Members = members };
        }

        // ---------------------------------------------------------------- helpers

        private bool TryGetOrganization(out int organizationId)
        {
            organizationId = 0;
            if (!IsAvailable || _organizationScope == null)
            {
                return false;
            }

            var org = _organizationScope.GetCurrentOrganizationId();
            if (!org.HasValue)
            {
                return false;
            }

            organizationId = org.Value;
            return true;
        }

        private int RequireWritable()
        {
            if (!IsAvailable)
            {
                throw new BusinessException(AssetSubTypeLinkRules.NotAvailableMessage);
            }

            int organizationId;
            if (!TryGetOrganization(out organizationId))
            {
                throw new BusinessException("Linked items are managed inside a company.");
            }

            return organizationId;
        }

        private IList<AssetSubTypeLinkGroup> LoadGroups(int organizationId)
        {
            var org = (int?)organizationId;
            return _unitOfWork.Repository<AssetSubTypeLinkGroup>()
                .Find(x => x.OrganizationId == org && x.IsActive)
                .Where(x => x.OrganizationId == organizationId && x.IsActive)
                .ToList();
        }

        private IList<AssetSubTypeLinkMember> LoadMembers(int organizationId)
        {
            var org = (int?)organizationId;
            return _unitOfWork.Repository<AssetSubTypeLinkMember>()
                .Find(x => x.OrganizationId == org)
                .Where(x => x.OrganizationId == organizationId)
                .ToList();
        }

        private AssetSubTypeLinkGroup FindGroup(int organizationId, int id)
        {
            if (id <= 0)
            {
                return null;
            }

            var group = _unitOfWork.Repository<AssetSubTypeLinkGroup>().GetById(id);
            return group != null && group.OrganizationId == organizationId && group.IsActive ? group : null;
        }

        private AssetSubTypeLinkGroupVm MapGroup(AssetSubTypeLinkGroup group, IList<AssetSubTypeLinkMember> members)
        {
            var assetType = _unitOfWork.Repository<AssetType>().GetById(group.AssetTypeId);
            var category = assetType == null ? null : _unitOfWork.Repository<AssetCategory>().GetById(assetType.AssetCategoryId);
            var vm = new AssetSubTypeLinkGroupVm
            {
                Id = group.Id,
                AssetTypeId = group.AssetTypeId,
                AssetTypeName = assetType == null ? null : assetType.Name,
                AssetCategoryName = category == null ? null : category.Name,
                ReportName = group.ReportName,
                CreatedAt = group.CreatedAt
            };

            foreach (var member in members)
            {
                var subTypeId = member.AssetSubTypeId;
                var subType = _unitOfWork.Repository<AssetSubType>().GetById(subTypeId);
                vm.Members.Add(new AssetSubTypeLinkMemberVm
                {
                    AssetSubTypeId = subTypeId,
                    Name = subType == null ? "Sub-type #" + subTypeId : AssetSubTypeNormalizer.NormalizeName(subType.Name),
                    IsActive = subType != null && subType.IsActive,
                    ActiveAssetCount = _unitOfWork.Repository<Asset>().Count(x => x.IsActive && x.AssetSubTypeId == subTypeId)
                });
            }

            vm.Members = vm.Members.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
            return vm;
        }

        private static AssetSubTypeLinkMember NewMember(int organizationId, int groupId, AssetSubType subType, DateTime now)
        {
            return new AssetSubTypeLinkMember
            {
                OrganizationId = organizationId,
                GroupId = groupId,
                AssetTypeId = subType.AssetTypeId,
                AssetSubTypeId = subType.Id,
                CreatedAt = now,
                IsActive = true
            };
        }

        private static string Describe(string reportName, IEnumerable<AssetSubType> members)
        {
            return Describe(reportName, members.Select(x => x.Id));
        }

        private static string Describe(string reportName, IEnumerable<int> memberIds)
        {
            return "ReportName=" + reportName + ";SubTypes=" + string.Join(",", memberIds.OrderBy(x => x).Select(x => x.ToString()).ToArray());
        }

        private void Audit(string action, int groupId, string oldValues, string newValues)
        {
            if (_auditWriter != null)
            {
                _auditWriter.Write(action, AssetSubTypeLinkRules.GroupTable, groupId.ToString(), oldValues, newValues);
            }
        }
    }
}
