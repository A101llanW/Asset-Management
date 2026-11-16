using System.Collections.Generic;

namespace AssetManagement.Web.ViewModels
{
    public class AssetTagSettingsVm
    {
        public bool Enabled { get; set; } = true;
        public string TenantPrefix { get; set; }
        /// <summary>Migration 116: read-only list of the company's section tag prefixes (edited on Settings &gt; Sections).</summary>
        public List<AssetTagSectionPrefixVm> SectionPrefixes { get; set; } = new List<AssetTagSectionPrefixVm>();

        /// <summary>rel1018b tenant defaults for the per-level segment switches.</summary>
        public bool UseDepartmentSegment { get; set; } = true;
        public bool UseSubDepartmentSegment { get; set; }
        public bool UseRoomSegment { get; set; } = true;

        public List<AssetTagOverrideRowVm> Rows { get; set; } = new List<AssetTagOverrideRowVm>();
        /// <summary>Three-level prefix preview (read-only; does not change the saved settings).</summary>
        public int? LevelScopeId { get; set; }
        public AssetTagLevelPreviewVm Level { get; set; } = new AssetTagLevelPreviewVm { FormId = "levelPreviewForm", CountLabel = "unit(s)" };
    }

    /// <summary>Migration 116: one active section and the tag prefix its NEW assets get.</summary>
    public class AssetTagSectionPrefixVm
    {
        public string Label { get; set; }

        /// <summary>The section's own prefix (null = none set).</summary>
        public string Prefix { get; set; }

        /// <summary>Effective prefix (own, else the parent section's); null = no section prefix.</summary>
        public string InheritedPrefix { get; set; }
    }

    public class AssetTagOverrideRowVm
    {
        public int DepartmentId { get; set; }
        public int? ParentDepartmentId { get; set; }
        public string Label { get; set; }
        public string KindLabel { get; set; }
        public int Depth { get; set; }
        public bool IsRoom { get; set; }
        public string Override { get; set; }

        /// <summary>rel1018b per-node switches as posted by the tri-state selects: "" = inherit, "true", "false".</summary>
        public string UseDepartment { get; set; }
        public string UseSubDepartment { get; set; }
        public string UseRoom { get; set; }

        public string EffectivePrefix { get; set; }
        public string EffectiveSource { get; set; }
    }
}
