using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace AssetManagement.Application.ViewModels
{
    /// <summary>Migration 116: one row on Settings > Sections.</summary>
    public class OrganizationSectionRowVm
    {
        public int Id { get; set; }

        public int? ParentSectionId { get; set; }

        public string ParentName { get; set; }

        public string Code { get; set; }

        public string Name { get; set; }

        public string Label { get; set; }

        public int DisplayOrder { get; set; }

        public bool IsActive { get; set; }

        public string TagPrefix { get; set; }

        public string HeadName { get; set; }

        public string DeputyName { get; set; }

        public bool HeadSeesAllAssets { get; set; }

        public bool DeputySeesAllAssets { get; set; }

        public bool DeputyMayApproveWhenHeadAway { get; set; }

        public bool HeadIsAway { get; set; }

        public int UnitCount { get; set; }

        public bool IsSubGroup
        {
            get { return ParentSectionId.HasValue; }
        }
    }

    /// <summary>Migration 116: create / edit one section or sub-group.</summary>
    public class OrganizationSectionEditVm
    {
        public int Id { get; set; }

        [Display(Name = "Sub-group of")]
        public int? ParentSectionId { get; set; }

        [Required]
        [StringLength(20)]
        public string Code { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; }

        [Display(Name = "Display order")]
        public int DisplayOrder { get; set; }

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Tag prefix (new assets only)")]
        [StringLength(20)]
        public string TagPrefix { get; set; }

        [Display(Name = "Head")]
        public string HeadUserId { get; set; }

        [Display(Name = "Deputy")]
        public string DeputyHeadUserId { get; set; }

        [Display(Name = "Head sees all of this section's assets")]
        public bool HeadSeesAllAssets { get; set; }

        [Display(Name = "Deputy sees all of this section's assets")]
        public bool DeputySeesAllAssets { get; set; }

        [Display(Name = "Deputy may approve while the head is away")]
        public bool DeputyMayApproveWhenHeadAway { get; set; }

        [Display(Name = "Head is away")]
        public bool HeadIsAway { get; set; }
    }

    /// <summary>Migration 116: put units (departments, Years, classes, rooms) in a section, or make them school-wide.</summary>
    public class SectionAssignVm
    {
        /// <summary>Null = school-wide (no section).</summary>
        public int? SectionId { get; set; }

        public IList<int> DepartmentIds { get; set; } = new List<int>();

        /// <summary>When on, every unit under each chosen unit moves too (a Year's classes, a department's rooms).</summary>
        public bool IncludeChildren { get; set; } = true;
    }

    /// <summary>A unit on the assign screen.</summary>
    public class SectionAssignUnitVm
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public string KindLabel { get; set; }

        public string ParentName { get; set; }

        public int? SectionId { get; set; }

        public string SectionLabel { get; set; }

        public int Depth { get; set; }
    }
}
