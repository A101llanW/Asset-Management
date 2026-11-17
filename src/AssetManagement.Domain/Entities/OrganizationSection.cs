using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    /// <summary>
    /// Migration 116: a company-managed section (for a school: KG, Prep, Middle School, Senior School ...; for any
    /// other company whatever it calls its divisions). Every company defines its own; a new company has none.
    /// A section may have ONE level of sub-groups (ParentSectionId set, e.g. Senior School > O levels); a sub-group
    /// can never have its own sub-groups. Departments, Years, classes and rooms point at a section through
    /// <see cref="Department.SectionId"/> (NULL = school-wide / no section).
    /// </summary>
    public class OrganizationSection : AuditableEntity, ITenantEntity
    {
        public int Id { get; set; }

        public int? OrganizationId { get; set; }

        /// <summary>NULL = a top-level section; set = a sub-group of that section (one level only).</summary>
        public int? ParentSectionId { get; set; }

        /// <summary>Short code, unique per company (A-Z, 0-9, hyphen).</summary>
        public string Code { get; set; }

        /// <summary>Display name, unique per company.</summary>
        public string Name { get; set; }

        public int DisplayOrder { get; set; }

        /// <summary>Optional asset tag prefix for NEW assets in this section (a sub-group without one uses its parent's). Never retags.</summary>
        public string TagPrefix { get; set; }

        /// <summary>Section head (any active user of the company). Approves the "Section Head" approval stage.</summary>
        public string HeadUserId { get; set; }

        /// <summary>Optional deputy. Approves only when <see cref="DeputyMayApproveWhenHeadAway"/> is on and the head is away.</summary>
        public string DeputyHeadUserId { get; set; }

        /// <summary>When on, the head sees every asset of the section (Assets, Bulk Label Print, reports, room picker).</summary>
        public bool HeadSeesAllAssets { get; set; }

        /// <summary>When on, the deputy sees every asset of the section.</summary>
        public bool DeputySeesAllAssets { get; set; }

        /// <summary>Off = strict: only the head approves. On = the deputy approves while the head is away (flag below, inactive or not set).</summary>
        public bool DeputyMayApproveWhenHeadAway { get; set; }

        /// <summary>Set by the company when the head is away (leave, travel). The head cannot approve while this is on.</summary>
        public bool HeadIsAway { get; set; }
    }
}
