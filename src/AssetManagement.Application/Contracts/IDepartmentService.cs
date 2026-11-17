using System.Collections.Generic;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Contracts
{
    public interface IDepartmentService
    {
        IEnumerable<DepartmentVm> GetAll();

        IEnumerable<DepartmentVm> GetRequisitionTargets();

        IEnumerable<DepartmentTreeSectionVm> GetTreeSections();

        IEnumerable<DepartmentTreeSectionVm> GetTreeSections(IEnumerable<DepartmentVm> scopedDepartments);

        DepartmentVm GetById(int id);

        int Create(DepartmentVm model);

        int CreateFromWizard(DepartmentCreateVm model);

        void Update(DepartmentVm model);

        /// <summary>Tag-to-register phase 2: current / effective tag initials of a unit and a preview of its next tag.</summary>
        DepartmentTagInitialsVm GetTagInitialsInfo(int departmentId);

        /// <summary>Format, duplicate (active units of the company) and section-clash warning, without saving. Rooms that already have initials cannot be cleared.</summary>
        AssetManagement.Application.Helpers.AssetTagInitialsRules.Check CheckTagInitials(int departmentId, string rawInitials);

        /// <summary>Create room or class: Tag initials are required and unique in the company.</summary>
        AssetManagement.Application.Helpers.AssetTagInitialsRules.Check CheckTagInitialsForCreate(string rawInitials);

        /// <summary>Saves Department.AssetTagPrefix (Departments.EditRoomCode only) and audits old/new. Never touches existing asset tags, rename-batch history, or the old prefix's AssetTagSequence row.</summary>
        AssetManagement.Application.Helpers.AssetTagInitialsRules.Check SaveTagInitials(int departmentId, string rawInitials, bool callerCanEditRoomCode);

        /// <summary>Active children that a Kind/Parent change would make invalid, with valid new-parent candidates.</summary>
        DepartmentKindChangeImpactVm GetKindChangeImpact(int id, AssetManagement.Domain.Enums.DepartmentKind newKind, int? newParentId);

        /// <summary>Inherit choices (Sub-department / Department) that exist in the unit's current ancestry.</summary>
        IList<RequisitionInheritOptionVm> GetRequisitionInheritOptions(int departmentId);

        IList<RequisitionInheritPreviewVm> GetRequisitionInheritPreviews(int departmentId);
    }
}
