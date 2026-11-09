using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    /// <summary>
    /// Migration 114 (Allan, 2026-11-09): a "linked item" - sub-types that are the same physical thing under different
    /// names (e.g. Senior "Student chair (Plastic)" and KG/Prep "Assistant teacher chair"). Every member shares this
    /// group's AssetTypeId (and so its category): FK (GroupId, AssetTypeId) and (AssetSubTypeId, AssetTypeId) enforce it.
    /// ReportName is what reports show when linked items are combined; unique per company among active groups.
    /// No navigation properties on purpose (the reflection map would bind them).
    /// </summary>
    public class AssetSubTypeLinkGroup : AuditableEntity, ITenantEntity
    {
        public int Id { get; set; }

        public int? OrganizationId { get; set; }

        public int AssetTypeId { get; set; }

        public string ReportName { get; set; }

        /// <summary>AspNetUsers / Users.Id of who created the group (NULL for script seeds).</summary>
        public string CreatedById { get; set; }
    }
}
