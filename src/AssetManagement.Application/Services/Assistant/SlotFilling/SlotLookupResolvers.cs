using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class SlotLookupResolvers
    {
        private readonly IDepartmentService _departmentService;
        private readonly IUserService _userService;
        private readonly IReferenceDataCache _referenceDataCache;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IOrganizationScopeService _organizationScope;

        public SlotLookupResolvers(
            IDepartmentService departmentService,
            IUserService userService,
            IReferenceDataCache referenceDataCache,
            IUnitOfWork unitOfWork,
            IOrganizationScopeService organizationScope)
        {
            _departmentService = departmentService;
            _userService = userService;
            _referenceDataCache = referenceDataCache;
            _unitOfWork = unitOfWork;
            _organizationScope = organizationScope;
        }

        public IList<SlotLookupCandidate> Resolve(string resolverName, int organizationId, string text)
        {
            if (string.IsNullOrWhiteSpace(resolverName))
            {
                return new List<SlotLookupCandidate>();
            }

            switch (resolverName)
            {
                case AssistantSlotResolverNames.RoomParents:
                    return ResolveRoomParents(text);
                case AssistantSlotResolverNames.Grades:
                    return ResolveGrades(text);
                case AssistantSlotResolverNames.Sections:
                    return ResolveSections(text);
                case AssistantSlotResolverNames.Users:
                    return ResolveUsers(organizationId, text);
                case AssistantSlotResolverNames.Categories:
                    return ResolveCategories(organizationId, text);
                case AssistantSlotResolverNames.AssetTypes:
                    return ResolveAssetTypes(organizationId, text);
                case AssistantSlotResolverNames.Departments:
                    return ResolveAssetDepartments(text);
                default:
                    return new List<SlotLookupCandidate>();
            }
        }

        public IList<SlotLookupCandidate> ResolveRoomParents(string text)
        {
            var departments = _departmentService.GetAll().Where(x => x.IsActive).ToList();
            var parents = departments
                .Where(x => DepartmentRoomParentCandidates.IsValidRoomParentDepartment(x))
                .ToList();

            return FilterByText(parents.Select(x => new SlotLookupCandidate
            {
                Id = x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Label = x.Name
            }), text);
        }

        public IList<SlotLookupCandidate> ResolveGrades(string text)
        {
            var grades = _departmentService.GetAll()
                .Where(x => x.IsActive && x.DepartmentKind == DepartmentKind.Grade)
                .ToList();

            return FilterByText(grades.Select(x => new SlotLookupCandidate
            {
                Id = x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Label = x.Name
            }), text);
        }

        public IList<SlotLookupCandidate> ResolveSections(string text)
        {
            var catalog = OrganizationSectionService.LoadCatalog(_unitOfWork);
            if (!catalog.HasActiveSections)
            {
                return new List<SlotLookupCandidate>();
            }

            return FilterByText(catalog.All
                .Where(x => x.IsActive)
                .Select(x => new SlotLookupCandidate
                {
                    Id = x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Label = catalog.Label(x.Id)
                }), text);
        }

        public IList<SlotLookupCandidate> ResolveUsers(int organizationId, string text)
        {
            var users = _userService.GetAll().Where(x => x.IsActive).ToList();
            return FilterByText(users.Select(x => new SlotLookupCandidate
            {
                Id = x.Id,
                Label = ((x.FirstName ?? string.Empty) + " " + (x.LastName ?? string.Empty)).Trim() + " <" + x.Email + ">"
            }), text);
        }

        public IList<SlotLookupCandidate> ResolveCategories(int organizationId, string text)
        {
            var categories = _referenceDataCache.GetCategories(organizationId, true);
            return FilterByText(categories.Select(x => new SlotLookupCandidate
            {
                Id = x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Label = x.Name
            }), text);
        }

        public IList<SlotLookupCandidate> ResolveAssetTypes(int organizationId, string text)
        {
            var types = _referenceDataCache.GetAssetTypes(organizationId, true);
            return FilterByText(types.Select(x => new SlotLookupCandidate
            {
                Id = x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Label = x.Name
            }), text);
        }

        public IList<SlotLookupCandidate> ResolveAssetDepartments(string text)
        {
            var departments = _departmentService.GetAll()
                .Where(x => x.IsActive
                    && (x.DepartmentKind == DepartmentKind.Room || x.DepartmentKind == DepartmentKind.Class))
                .ToList();

            return FilterByText(departments.Select(x => new SlotLookupCandidate
            {
                Id = x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Label = x.Name + " (" + DepartmentHierarchyRules.DisplayLabel(x.DepartmentKind) + ")"
            }), text);
        }

        public bool IsParentInOrganization(int parentDepartmentId, int organizationId)
        {
            var entity = _unitOfWork.Repository<Department>().GetById(parentDepartmentId);
            if (entity == null)
            {
                return false;
            }

            var entityOrg = entity.OrganizationId ?? (_organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId());
            return entityOrg.HasValue && entityOrg.Value == organizationId;
        }

        private static IList<SlotLookupCandidate> FilterByText(IEnumerable<SlotLookupCandidate> candidates, string text)
        {
            var list = candidates.ToList();
            if (string.IsNullOrWhiteSpace(text))
            {
                return list;
            }

            var term = text.Trim();
            var matches = list
                .Where(x => x.Label != null && x.Label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();

            return matches.Count > 0 ? matches : list;
        }
    }
}