using System;
using System.Collections.Generic;
using System.Globalization;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class DepartmentCreatePlanExecutor
    {
        private readonly IDepartmentService _departmentService;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IOrganizationScopeService _organizationScope;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SlotLookupResolvers _resolvers;

        public DepartmentCreatePlanExecutor(
            IDepartmentService departmentService,
            IDepartmentScopeService departmentScope,
            IOrganizationScopeService organizationScope,
            IUnitOfWork unitOfWork,
            SlotLookupResolvers resolvers)
        {
            _departmentService = departmentService;
            _departmentScope = departmentScope;
            _organizationScope = organizationScope;
            _unitOfWork = unitOfWork;
            _resolvers = resolvers;
        }

        public int ExecuteItem(AssistantExecutionContext context, IDictionary<string, string> payload)
        {
            var unitKind = Get(payload, "UnitKind");
            var model = new DepartmentCreateVm
            {
                IsRequisitionTarget = true,
                Name = Get(payload, "Name"),
                TagInitials = Get(payload, "TagInitials")
            };

            if (string.Equals(unitKind, "Class", StringComparison.OrdinalIgnoreCase))
            {
                model.SetupMode = DepartmentService.SetupModeClass;
                var yearId = ParseInt(Get(payload, "YearId"));
                if (!yearId.HasValue)
                {
                    throw new BusinessException("Year is required for classes.");
                }

                AssistantSlotOrganizationGuards.RequireActiveDepartmentInOrganization(
                    _unitOfWork,
                    yearId.Value,
                    context.OrganizationId,
                    "Year");
                model.ParentDepartmentId = yearId;
                model.ClassTeacherUserId = NormalizeOptionalUserId(Get(payload, "ClassTeacherUserId"));
                model.RoomCustodianUserId = null;
            }
            else
            {
                model.SetupMode = DepartmentService.SetupModeRoom;
                var independent = string.Equals(Get(payload, "IndependentRoom"), "true", StringComparison.OrdinalIgnoreCase);
                if (independent)
                {
                    EnsureStandaloneRoomAllowed();
                    model.Code = Get(payload, "Code");
                }
                else
                {
                    var parentId = ParseInt(Get(payload, "ParentDepartmentId"));
                    if (!parentId.HasValue)
                    {
                        throw new BusinessException("Parent department is required for this room.");
                    }

                    EnsureParentScope(context, parentId.Value);
                    model.ParentDepartmentId = parentId;
                }

                model.RoomCustodianUserId = NormalizeOptionalUserId(Get(payload, "RoomCustodianUserId"));
                model.ClassTeacherUserId = null;
            }

            var sectionId = ParseInt(Get(payload, "SectionId"));
            if (sectionId.HasValue)
            {
                model.SectionId = sectionId;
            }

            return _departmentService.CreateFromWizard(model);
        }

        public string BuildPreviewLine(IDictionary<string, string> payload)
        {
            var unitKind = Get(payload, "UnitKind");
            var name = Get(payload, "Name");
            var tag = Get(payload, "TagInitials");
            if (string.Equals(unitKind, "Class", StringComparison.OrdinalIgnoreCase))
            {
                var yearLabel = Get(payload, "YearLabel") ?? Get(payload, "YearId");
                return "Create class \"" + name + "\" under " + yearLabel + ", tag initials " + tag + ".";
            }

            var independent = string.Equals(Get(payload, "IndependentRoom"), "true", StringComparison.OrdinalIgnoreCase);
            if (independent)
            {
                return "Create standalone staff room \"" + name + "\" (code " + Get(payload, "Code") + "), tag initials " + tag + ".";
            }

            var parentLabel = Get(payload, "ParentDepartmentLabel") ?? Get(payload, "ParentDepartmentId");
            return "Create staff room \"" + name + "\" under " + parentLabel + ", tag initials " + tag + ".";
        }

        public void EnsureStandaloneRoomAllowed()
        {
            if (_departmentScope != null && !_departmentScope.BypassesDepartmentScope)
            {
                throw new BusinessException("Department-scoped users cannot create standalone rooms. Choose a parent unit.");
            }
        }

        public void EnsureParentScope(AssistantExecutionContext context, int parentDepartmentId)
        {
            AssistantSlotOrganizationGuards.RequireActiveDepartmentInOrganization(
                _unitOfWork,
                parentDepartmentId,
                context.OrganizationId,
                "Parent department");

            var parentVm = _departmentService.GetById(parentDepartmentId);
            if (parentVm == null || !parentVm.IsActive)
            {
                throw new BusinessException("Parent department was not found.");
            }

            if (!DepartmentRoomParentCandidates.IsValidRoomParentDepartment(parentVm))
            {
                throw new BusinessException("Rooms must be created under an administrative department or a sub-unit.");
            }

            var parentEntity = new Department
            {
                Id = parentVm.Id,
                DepartmentKind = parentVm.DepartmentKind,
                ParentDepartmentId = parentVm.ParentDepartmentId,
                IsActive = parentVm.IsActive
            };

            _departmentScope.EnsureCanAccessDepartment(parentEntity);
        }

        private static string Get(IDictionary<string, string> payload, string key)
        {
            if (payload == null)
            {
                return null;
            }

            string value;
            return payload.TryGetValue(key, out value) ? value : null;
        }

        private static int? ParseInt(string raw)
        {
            int value;
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? (int?)value : null;
        }

        private static string NormalizeOptionalUserId(string raw)
        {
            return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        }
    }
}