using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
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
                case AssistantSlotResolverNames.AssetSubTypes:
                    return new List<SlotLookupCandidate>();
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

        public IList<SlotLookupCandidate> ResolveAssetSubTypes(int organizationId, int assetTypeId, string text)
        {
            if (assetTypeId <= 0)
            {
                return new List<SlotLookupCandidate>();
            }

            var subTypes = _unitOfWork.Repository<AssetSubType>().GetAll()
                .Where(x => x.IsActive
                    && x.AssetTypeId == assetTypeId
                    && (!x.OrganizationId.HasValue || x.OrganizationId.Value == organizationId))
                .ToList();

            return FilterByText(subTypes.Select(x => new SlotLookupCandidate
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

        public bool TryValidateAssetClassification(
            int organizationId,
            int categoryId,
            int assetTypeId,
            int? assetSubTypeId,
            out string error)
        {
            error = null;
            if (categoryId <= 0 || assetTypeId <= 0)
            {
                error = "Category and asset type are required.";
                return false;
            }

            if (!assetSubTypeId.HasValue || assetSubTypeId.Value <= 0)
            {
                error = "Choose an asset sub-type before saving.";
                return false;
            }

            var categories = _referenceDataCache.GetCategories(organizationId, true);
            var category = categories.FirstOrDefault(x => x.Id == categoryId);
            if (category == null)
            {
                error = "Selected category was not found.";
                return false;
            }

            var types = _referenceDataCache.GetAssetTypes(organizationId, true);
            var type = types.FirstOrDefault(x => x.Id == assetTypeId);
            if (type == null)
            {
                error = "Selected asset type was not found.";
                return false;
            }

            if (type.AssetCategoryId != categoryId)
            {
                error = "Selected asset type does not belong to the chosen category.";
                return false;
            }

            var subType = _unitOfWork.Repository<AssetSubType>().GetById(assetSubTypeId.Value);
            if (subType == null || !subType.IsActive)
            {
                error = "Selected asset sub-type was not found.";
                return false;
            }

            if (subType.OrganizationId.HasValue && subType.OrganizationId.Value != organizationId)
            {
                error = "Selected asset sub-type is not in your organization.";
                return false;
            }

            if (subType.AssetTypeId != assetTypeId)
            {
                error = "Selected sub-type does not match the chosen asset type.";
                return false;
            }

            return true;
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