using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Q1 C-a seam: after a rename batch is applied, save the prefix it used onto each room/class
    /// that still has no Department.AssetTagPrefix, when the prefix is unique in the company
    /// (cece3b3 / AssetTagInitialsRules). Isolated so Q1 A/B can turn this off
    /// (AssetTag.Rename.SaveRoomPrefix=false) without changing the planner's tag list.
    /// </summary>
    public static class AssetTagRenameRoomPrefixSaver
    {
        public const string SettingKey = "AssetTag.Rename.SaveRoomPrefix";
        public const bool DefaultEnabled = true;

        public sealed class Assignment
        {
            public int DepartmentId { get; set; }
            public string DepartmentName { get; set; }
            public string Prefix { get; set; }
            public string SkipReason { get; set; }
        }

        public static bool IsEnabled(IDictionary<string, string> settings)
        {
            if (settings == null)
            {
                return DefaultEnabled;
            }

            string value;
            bool parsed;
            if (settings.TryGetValue(SettingKey, out value) && value != null && bool.TryParse(value.Trim(), out parsed))
            {
                return parsed;
            }

            return DefaultEnabled;
        }

        /// <summary>
        /// Rooms/classes in the applied items that can receive a saved prefix. Does not mutate departments.
        /// Skips: not a room/class, already has initials, mixed prefixes in the batch for that room,
        /// invalid initials format, or a unique-per-company clash (including earlier assignments in this plan).
        /// </summary>
        public static IList<Assignment> Plan(
            IEnumerable<AssetTagRenamePlanItem> appliedItems,
            IEnumerable<Department> departments,
            int? organizationId)
        {
            var result = new List<Assignment>();
            var departmentList = (departments ?? Enumerable.Empty<Department>()).Where(x => x != null).ToList();
            var byId = departmentList.ToDictionary(x => x.Id);
            var items = (appliedItems ?? Enumerable.Empty<AssetTagRenamePlanItem>())
                .Where(x => x != null && x.DepartmentId.HasValue && x.DepartmentId.Value > 0 && !string.IsNullOrWhiteSpace(x.Prefix))
                .ToList();

            var prefixesByRoom = items
                .GroupBy(x => x.DepartmentId.Value)
                .OrderBy(g => g.Key);

            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var group in prefixesByRoom)
            {
                Department room;
                if (!byId.TryGetValue(group.Key, out room))
                {
                    result.Add(new Assignment { DepartmentId = group.Key, SkipReason = "Room was not found." });
                    continue;
                }

                if (!AssetTagPrefixResolver.IsRoomKind(room.DepartmentKind))
                {
                    result.Add(new Assignment { DepartmentId = room.Id, DepartmentName = room.Name, SkipReason = "Not a room or class." });
                    continue;
                }

                if (AssetTagPrefixResolver.NormalizePrefix(room.AssetTagPrefix) != null)
                {
                    result.Add(new Assignment { DepartmentId = room.Id, DepartmentName = room.Name, SkipReason = "Room already has tag initials." });
                    continue;
                }

                var distinct = group
                    .Select(x => AssetTagPrefixResolver.NormalizePrefix(x.Prefix))
                    .Where(x => x != null)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (distinct.Count != 1)
                {
                    result.Add(new Assignment { DepartmentId = room.Id, DepartmentName = room.Name, SkipReason = "Latest rename used more than one prefix for this room." });
                    continue;
                }

                var prefix = distinct[0];
                var format = AssetTagInitialsRules.ValidateFormat(prefix);
                if (!format.IsValid || format.Normalized == null)
                {
                    result.Add(new Assignment { DepartmentId = room.Id, DepartmentName = room.Name, Prefix = prefix, SkipReason = format.Error ?? "Prefix is not valid tag initials." });
                    continue;
                }

                prefix = format.Normalized;
                var duplicate = AssetTagInitialsRules.FindDuplicate(room.Id, organizationId, prefix, departmentList);
                if (duplicate != null || reserved.Contains(prefix))
                {
                    result.Add(new Assignment
                    {
                        DepartmentId = room.Id,
                        DepartmentName = room.Name,
                        Prefix = prefix,
                        SkipReason = AssetTagInitialsRules.DuplicateMessage(prefix, duplicate)
                    });
                    continue;
                }

                reserved.Add(prefix);
                result.Add(new Assignment { DepartmentId = room.Id, DepartmentName = room.Name, Prefix = prefix });
            }

            return result;
        }

        /// <summary>Assignments that should be written (no SkipReason).</summary>
        public static IList<Assignment> Saves(IEnumerable<Assignment> plan)
        {
            return (plan ?? Enumerable.Empty<Assignment>()).Where(x => x != null && x.SkipReason == null && !string.IsNullOrWhiteSpace(x.Prefix)).ToList();
        }

        /// <summary>Sets AssetTagPrefix on the matching department objects. Returns how many were updated.</summary>
        public static int ApplyToDepartments(IEnumerable<Assignment> plan, IDictionary<int, Department> departments)
        {
            var count = 0;
            if (departments == null)
            {
                return 0;
            }

            foreach (var assignment in Saves(plan))
            {
                Department room;
                if (!departments.TryGetValue(assignment.DepartmentId, out room) || room == null)
                {
                    continue;
                }

                if (AssetTagPrefixResolver.NormalizePrefix(room.AssetTagPrefix) != null)
                {
                    continue;
                }

                room.AssetTagPrefix = assignment.Prefix;
                count++;
            }

            return count;
        }
    }
}
