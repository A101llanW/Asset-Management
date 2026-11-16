using System;
using System.Collections.Generic;

namespace AssetManagement.Application.ViewModels
{
    /// <summary>One linked item (migration 114) for the list / edit pages.</summary>
    public class AssetSubTypeLinkGroupVm
    {
        public int Id { get; set; }

        public int AssetTypeId { get; set; }

        public string AssetTypeName { get; set; }

        public string AssetCategoryName { get; set; }

        public string ReportName { get; set; }

        public DateTime CreatedAt { get; set; }

        public IList<AssetSubTypeLinkMemberVm> Members { get; set; } = new List<AssetSubTypeLinkMemberVm>();
    }

    public class AssetSubTypeLinkMemberVm
    {
        public int AssetSubTypeId { get; set; }

        public string Name { get; set; }

        public bool IsActive { get; set; }

        public int ActiveAssetCount { get; set; }
    }

    /// <summary>Posted by the Create / Edit form.</summary>
    public class AssetSubTypeLinkEditVm
    {
        public int Id { get; set; }

        public int AssetTypeId { get; set; }

        public List<int> MemberSubTypeIds { get; set; } = new List<int>();

        /// <summary>"member" (use ReportNameSubTypeId's name) or "custom" (use CustomReportName).</summary>
        public string ReportNameSource { get; set; }

        public int? ReportNameSubTypeId { get; set; }

        public string CustomReportName { get; set; }
    }

    /// <summary>A sub-type the picker may offer: always limited to one asset type (Allan: no cross-type links).</summary>
    public class AssetSubTypeLinkCandidateVm
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public int AssetTypeId { get; set; }

        /// <summary>Set when the sub-type already belongs to ANOTHER group (it cannot be picked).</summary>
        public int? LinkedGroupId { get; set; }

        public string LinkedGroupName { get; set; }
    }

    /// <summary>The group a sub-type belongs to (for combining, labels and hints).</summary>
    public class AssetSubTypeLinkInfo
    {
        public int GroupId { get; set; }

        public string ReportName { get; set; }

        public int AssetTypeId { get; set; }
    }
}

namespace AssetManagement.Application.ViewModels
{
    /// <summary>Active assets of one sub-type in one section (null section = no department / company custody).</summary>
    public class SubTypeSectionCountVm
    {
        public int? AssetSubTypeId { get; set; }

        /// <summary>Migration 116: the unit's company section id; null = company custody or no section.</summary>
        public int? SectionId { get; set; }

        public int Count { get; set; }

        public decimal TotalCost { get; set; }
    }
}
