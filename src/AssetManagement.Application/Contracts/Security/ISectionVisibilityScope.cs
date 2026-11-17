using System.Collections.Generic;

namespace AssetManagement.Application.Contracts.Security
{
    /// <summary>
    /// Migration 116: extra visibility for a section head / deputy whose section has "sees all of this section's assets"
    /// switched on for them. Implemented by the department scope service; SQL list queries read
    /// <see cref="SectionScopeUserId"/>, LINQ scopes read <see cref="SectionScopeDepartmentIds"/>, so Assets, Bulk
    /// Label Print, reports and the room picker apply the same rule.
    /// </summary>
    public interface ISectionVisibilityScope
    {
        /// <summary>The signed-in user's id when they see at least one whole section; null otherwise (or when org-wide).</summary>
        string SectionScopeUserId { get; }

        /// <summary>Every unit of the sections (and sub-groups) the user sees in full; empty when none.</summary>
        IList<int> SectionScopeDepartmentIds { get; }
    }
}
