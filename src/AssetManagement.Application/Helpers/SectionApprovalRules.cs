using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Helpers
{
    /// <summary>The approver of a Section Head stage for one unit: who, or why nobody (never "someone else").</summary>
    public sealed class SectionApproverResult
    {
        public SectionApproverResult(int? approverSectionId, IEnumerable<string> userIds, string blockedReason)
        {
            ApproverSectionId = approverSectionId;
            UserIds = (userIds ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
            BlockedReason = UserIds.Count == 0 ? (blockedReason ?? "No eligible section approver.") : null;
        }

        /// <summary>The section whose head / deputy was used (a sub-group always uses its parent section).</summary>
        public int? ApproverSectionId { get; private set; }

        public IList<string> UserIds { get; private set; }

        /// <summary>Set (and shown on the request) when nobody may approve: the request stays pending, it never passes on.</summary>
        public string BlockedReason { get; private set; }

        public bool IsBlocked
        {
            get { return UserIds.Count == 0; }
        }
    }

    /// <summary>
    /// Migration 116: the "Section Head" approval stage.
    /// * A stage is a Section Head stage when its role is the company's "Section Head" role (rooms / units only) or
    ///   "Section Head (incl. person requests)" (also requisitions raised for a person). Both roles are created for a
    ///   company the first time it saves a section, and are then picked like any other stage role on the approval setup.
    /// * Only the section's head - or its deputy, when the section allows "deputy approves while the head is away" and
    ///   the head is away, inactive or not set - may approve. Never the HOD, the role holders or anyone else.
    /// * The stage is optional and off by default: it applies only when a company places one of the two roles as a stage
    ///   in an approval flow. A flow without it is never held for a section head, even when no head is set.
    /// * Where it is placed: no eligible approver = the stage stays pending with a visible reason (never skipped or handed on).
    /// * Sub-groups have no head / deputy / approval settings of their own: the parent section's head / deputy approve.
    /// * At submission a Section Head stage is dropped only when it does not apply: the unit has no section, or the
    ///   request is for a person and the stage role is the rooms-only one. If that would leave no stage at all, it is kept.
    /// </summary>
    public static class SectionApprovalRules
    {
        public const string SectionHeadRoleName = "Section Head";
        public const string SectionHeadAllRequestsRoleName = "Section Head (incl. person requests)";

        public static bool IsSectionStageRoleName(string roleName)
        {
            var name = (roleName ?? string.Empty).Trim();
            return string.Equals(name, SectionHeadRoleName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, SectionHeadAllRequestsRoleName, StringComparison.OrdinalIgnoreCase);
        }

        public static bool AppliesToPersonRequests(string roleName)
        {
            return string.Equals((roleName ?? string.Empty).Trim(), SectionHeadAllRequestsRoleName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Who approves a Section Head stage for a unit in <paramref name="unitSectionId"/>.</summary>
        public static SectionApproverResult Resolve(int? unitSectionId, SectionCatalog catalog, Func<string, bool> isActiveUser)
        {
            catalog = catalog ?? SectionCatalog.Empty;
            var section = catalog.Get(unitSectionId);
            if (section == null)
            {
                return new SectionApproverResult(null, null,
                    "Waiting: this unit is not in any section, so the Section Head stage has no approver. Put the unit in a section or remove the stage from the approval setup.");
            }

            // Allan 2026-11-16: a sub-group has no head, deputy or approval settings of its own; its parent section's apply.
            var approverSection = section;
            if (section.ParentSectionId.HasValue)
            {
                var parent = catalog.Get(section.ParentSectionId);
                if (parent == null)
                {
                    return new SectionApproverResult(null, null,
                        "Waiting: the sub-group " + section.Name + " has no section above it, so the Section Head stage has no approver.");
                }

                approverSection = parent;
            }

            var label = catalog.Label(approverSection.Id) ?? approverSection.Name;
            Func<string, bool> active = id => !string.IsNullOrWhiteSpace(id) && (isActiveUser == null || isActiveUser(id.Trim()));
            var head = (approverSection.HeadUserId ?? string.Empty).Trim();
            var deputy = (approverSection.DeputyHeadUserId ?? string.Empty).Trim();
            var headAvailable = head.Length > 0 && active(head) && !approverSection.HeadIsAway;
            if (headAvailable)
            {
                return new SectionApproverResult(approverSection.Id, new[] { head }, null);
            }

            string headState = head.Length == 0
                ? "has no head set"
                : !active(head) ? "has an inactive head" : "has its head marked away";
            if (approverSection.DeputyMayApproveWhenHeadAway)
            {
                if (deputy.Length > 0 && active(deputy))
                {
                    return new SectionApproverResult(approverSection.Id, new[] { deputy }, null);
                }

                return new SectionApproverResult(approverSection.Id, null,
                    "Waiting for a section approver: " + label + " " + headState + " and "
                    + (deputy.Length == 0 ? "no deputy is set." : "the deputy is inactive.")
                    + " Set an active head or deputy on Settings > Sections.");
            }

            return new SectionApproverResult(approverSection.Id, null,
                "Waiting for a section approver: " + label + " " + headState
                + " and only the head may approve (head-only). Set an active head, or allow the deputy, on Settings > Sections.");
        }

        /// <summary>
        /// The stages to snapshot on a new request: drops Section Head stages that do not apply (see class summary).
        /// <paramref name="stageUserIds"/> is kept aligned with <paramref name="stageRoleIds"/> (may be shorter or null).
        /// </summary>
        public static void FilterStagesForRequest(
            IList<int> stageRoleIds,
            IList<string> stageUserIds,
            Func<int, string> roleNameById,
            bool unitHasSection,
            bool isPersonTarget,
            out List<int> filteredRoleIds,
            out List<string> filteredUserIds)
        {
            filteredRoleIds = new List<int>();
            filteredUserIds = new List<string>();
            var roles = stageRoleIds ?? new List<int>();
            var hasUsers = stageUserIds != null && stageUserIds.Count > 0;
            for (var i = 0; i < roles.Count; i++)
            {
                var name = roleNameById == null ? null : roleNameById(roles[i]);
                var drop = IsSectionStageRoleName(name)
                    && (!unitHasSection || (isPersonTarget && !AppliesToPersonRequests(name)));
                if (drop)
                {
                    continue;
                }

                filteredRoleIds.Add(roles[i]);
                filteredUserIds.Add(hasUsers && i < stageUserIds.Count ? stageUserIds[i] : null);
            }

            if (filteredRoleIds.Count == 0 && roles.Count > 0)
            {
                // Never turn a request into "no approval needed": keep the configured stages (the section stage then waits visibly).
                filteredRoleIds = roles.ToList();
                filteredUserIds = roles.Select((x, i) => hasUsers && i < stageUserIds.Count ? stageUserIds[i] : null).ToList();
            }

            if (!hasUsers)
            {
                filteredUserIds = null;
            }
        }
    }
}
