using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    internal static class AssistantSlotOrganizationGuards
    {
        public static Department RequireActiveDepartmentInOrganization(
            IUnitOfWork unitOfWork,
            int departmentId,
            int organizationId,
            string label)
        {
            if (unitOfWork == null)
            {
                throw new BusinessException(label + " could not be verified.");
            }

            var entity = unitOfWork.Repository<Department>().GetById(departmentId);
            if (entity == null || !entity.IsActive)
            {
                throw new BusinessException(label + " was not found.");
            }

            if (!entity.OrganizationId.HasValue || entity.OrganizationId.Value != organizationId)
            {
                throw new BusinessException(label + " is not in your organization.");
            }

            return entity;
        }

        public static void EnsureRoomOrClassDepartment(Department entity)
        {
            if (entity.DepartmentKind != DepartmentKind.Room && entity.DepartmentKind != DepartmentKind.Class)
            {
                throw new BusinessException("Assets must be registered to a room or class department.");
            }
        }
    }
}