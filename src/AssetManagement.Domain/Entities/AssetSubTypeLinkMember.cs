using AssetManagement.Domain.Common;

namespace AssetManagement.Domain.Entities
{
    /// <summary>
    /// Migration 114: one sub-type in a linked-item group. A sub-type belongs to at most one group
    /// (UX_AssetSubTypeLinkMember_SubType). AssetTypeId repeats the group's and the sub-type's type so the database
    /// itself rejects a cross-type member. Deleted (not soft-deleted) when it leaves the group.
    /// </summary>
    public class AssetSubTypeLinkMember : AuditableEntity, ITenantEntity
    {
        public int Id { get; set; }

        public int? OrganizationId { get; set; }

        public int GroupId { get; set; }

        public int AssetTypeId { get; set; }

        public int AssetSubTypeId { get; set; }
    }
}
