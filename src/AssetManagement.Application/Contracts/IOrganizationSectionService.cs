using System.Collections.Generic;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Contracts
{
    /// <summary>Migration 116: company-managed sections (Settings > Sections).</summary>
    public interface IOrganizationSectionService
    {
        /// <summary>The current company's sections (empty when it has none or the 116 schema is missing).</summary>
        SectionCatalog GetCatalog();

        IList<OrganizationSectionRowVm> GetRows();

        OrganizationSectionEditVm GetForEdit(int id);

        /// <summary>Create (Id 0) or update. Throws BusinessException with every validation message.</summary>
        int Save(OrganizationSectionEditVm model);

        /// <summary>Activate / deactivate. Deactivating throws while the section is in use.</summary>
        void SetActive(int id, bool active);

        IList<SectionAssignUnitVm> GetAssignableUnits();

        /// <summary>Moves units into a section (or school-wide). Returns how many units changed. Audited per unit.</summary>
        int AssignUnits(SectionAssignVm model);
    }
}
