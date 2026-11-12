using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Asset Register "All departments" popup (Allan, 2026-11-09 15:51 EAT): Department -> Sub-department -> Room.
    /// Query string: DepartmentId (top unit, also the legacy single-department filter), SubDepartmentId, FilterRoomId and
    /// IncludeSubUnits (true = the department / sub-department and everything below it; false = only assets registered
    /// on that unit itself). "FilterRoomId" and not "RoomId" because the Group-by-room endpoints already bind roomId.
    /// Every id is checked against the departments the current user may see (tenant + department scope), and each level
    /// must sit under the level above it; anything else is dropped (never widened to another tenant). A plain legacy
    /// ?DepartmentId=X with none of the new parameters keeps its old meaning (assets on X itself).
    /// </summary>
    public static class AssetUnitFilter
    {
        public const string DepartmentParam = "DepartmentId";
        public const string SubDepartmentParam = "SubDepartmentId";
        public const string RoomParam = "FilterRoomId";
        public const string IncludeSubUnitsParam = "IncludeSubUnits";
        public const string AllLabel = "All departments";

        /// <summary>True when the request uses the popup's parameters (not only the legacy DepartmentId).</summary>
        public static bool HasUnitSelection(AssetFilterVm filter)
        {
            return filter != null
                && (filter.SubDepartmentId.HasValue || filter.FilterRoomId.HasValue || filter.IncludeSubUnits.HasValue);
        }

        /// <summary>
        /// Validates the popup selection against <paramref name="visibleDepartments"/> (the user's scoped departments)
        /// and fills <see cref="AssetFilterVm.UnitDepartmentIds"/>. Safe to call more than once.
        /// </summary>
        public static AssetFilterVm Apply(AssetFilterVm filter, IEnumerable<DepartmentVm> visibleDepartments)
        {
            if (filter == null)
            {
                filter = new AssetFilterVm();
            }

            filter.UnitDepartmentIds = null;
            filter.UnitFilterRejected = false;
            if (!HasUnitSelection(filter))
            {
                return filter;
            }

            var byId = ToLookup(visibleDepartments);
            var rejected = false;

            DepartmentVm department = null;
            if (filter.DepartmentId.HasValue)
            {
                if (!byId.TryGetValue(filter.DepartmentId.Value, out department))
                {
                    rejected = true;
                }
            }

            DepartmentVm subDepartment = null;
            if (filter.SubDepartmentId.HasValue)
            {
                DepartmentVm candidate;
                if (byId.TryGetValue(filter.SubDepartmentId.Value, out candidate)
                    && candidate.DepartmentKind != DepartmentKind.Room
                    && candidate.ParentDepartmentId.HasValue
                    && (department == null
                        ? !filter.DepartmentId.HasValue
                        : candidate.ParentDepartmentId.Value == department.Id))
                {
                    subDepartment = candidate;
                    if (department == null)
                    {
                        byId.TryGetValue(candidate.ParentDepartmentId.Value, out department);
                    }
                }
                else
                {
                    rejected = true;
                }
            }

            DepartmentVm room = null;
            if (filter.FilterRoomId.HasValue)
            {
                DepartmentVm candidate;
                DepartmentVm parent = null;
                // 2026-11-12 14:05 EAT: classes are rooms (Room box), see DepartmentRoomPicker.IsRoomLike.
                var found = byId.TryGetValue(filter.FilterRoomId.Value, out candidate)
                    && DepartmentRoomPicker.IsRoomLike(candidate.DepartmentKind);
                if (found && candidate.ParentDepartmentId.HasValue)
                {
                    byId.TryGetValue(candidate.ParentDepartmentId.Value, out parent);
                }

                var fits = false;
                if (found)
                {
                    if (subDepartment != null)
                    {
                        fits = candidate.ParentDepartmentId == subDepartment.Id;
                    }
                    else if (filter.SubDepartmentId.HasValue)
                    {
                        fits = false;
                    }
                    else if (department != null)
                    {
                        // Anywhere under the department: directly (Academics -> Examinations), under one of its
                        // sub-departments, deeper, or a homerooms room shown under its Year (2026-11-12 Department + Room boxes).
                        fits = DepartmentRoomPicker.IsRoomUnder(candidate.Id, department.Id, byId.Values);
                        if (fits && parent != null && parent.Id != department.Id && parent.ParentDepartmentId == department.Id)
                        {
                            subDepartment = parent;
                        }
                    }
                    else if (filter.DepartmentId.HasValue)
                    {
                        fits = false;
                    }
                    else
                    {
                        // Deep link with only the room: fill the chain above it from what the user can see.
                        fits = true;
                        if (parent != null)
                        {
                            if (parent.ParentDepartmentId.HasValue && parent.DepartmentKind != DepartmentKind.Administrative)
                            {
                                subDepartment = parent;
                                byId.TryGetValue(parent.ParentDepartmentId.Value, out department);
                            }
                            else
                            {
                                department = parent;
                            }
                        }
                    }
                }

                if (fits)
                {
                    room = candidate;
                }
                else
                {
                    rejected = true;
                }
            }

            filter.DepartmentId = department == null ? (int?)null : department.Id;
            filter.SubDepartmentId = subDepartment == null ? (int?)null : subDepartment.Id;
            filter.FilterRoomId = room == null ? (int?)null : room.Id;
            filter.UnitFilterRejected = rejected;

            var unit = room ?? subDepartment ?? department;
            if (unit == null)
            {
                filter.IncludeSubUnits = null;
                return filter;
            }

            var include = filter.IncludeSubUnits ?? true;
            filter.IncludeSubUnits = include;
            // A picked room or class covers itself and anything under it (a room is a leaf; a class may hold rooms).
            filter.UnitDepartmentIds = !include
                ? new List<int> { unit.Id }
                : DepartmentRoomPicker.SubtreeWithHomerooms(unit.Id, byId.Values);
            return filter;
        }

        /// <summary>The unit and every unit below it (cycle-safe), within <paramref name="departments"/>.</summary>
        public static IList<int> SubtreeIds(int rootId, IEnumerable<DepartmentVm> departments)
        {
            var childrenByParent = (departments ?? Enumerable.Empty<DepartmentVm>())
                .Where(x => x != null && x.ParentDepartmentId.HasValue)
                .GroupBy(x => x.ParentDepartmentId.Value)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Id).Distinct().ToList());
            var result = new List<int>();
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            queue.Enqueue(rootId);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (!seen.Add(id))
                {
                    continue;
                }

                result.Add(id);
                List<int> children;
                if (childrenByParent.TryGetValue(id, out children))
                {
                    foreach (var child in children)
                    {
                        queue.Enqueue(child);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Popup options: the user's scoped departments, minus inactive ones and units under an inactive parent (same rule
        /// as the other department pickers) unless they are the current selection. ParentId is null when the parent is not
        /// visible to this user, so a scoped user's own unit becomes a top-level choice.
        /// </summary>
        public static IList<AssetUnitFilterOptionVm> BuildOptions(IEnumerable<DepartmentVm> visibleDepartments, AssetFilterVm filter)
        {
            var list = (visibleDepartments ?? Enumerable.Empty<DepartmentVm>())
                .Where(x => x != null)
                .GroupBy(x => x.Id)
                .Select(g => g.First())
                .ToList();
            var hidden = DepartmentPickerVisibility.HiddenIds(list);
            var selected = new HashSet<int>();
            if (filter != null)
            {
                foreach (var id in new[] { filter.DepartmentId, filter.SubDepartmentId, filter.FilterRoomId })
                {
                    if (id.HasValue)
                    {
                        selected.Add(id.Value);
                    }
                }
            }

            var shown = list.Where(x => !hidden.Contains(x.Id) || selected.Contains(x.Id)).ToList();
            var shownIds = new HashSet<int>(shown.Select(x => x.Id));
            return shown
                .Select(x => new AssetUnitFilterOptionVm
                {
                    Id = x.Id,
                    Name = GradeDisplay.ToYear(x.Name ?? string.Empty),
                    Kind = KindLabel(x.DepartmentKind),
                    IsRoom = x.DepartmentKind == DepartmentKind.Room,
                    ParentId = x.ParentDepartmentId.HasValue && shownIds.Contains(x.ParentDepartmentId.Value)
                        ? x.ParentDepartmentId
                        : null,
                    SortGroup = x.DepartmentKind == DepartmentKind.Administrative ? 0
                        : x.DepartmentKind == DepartmentKind.Grade ? 1
                        : 2
                })
                .OrderBy(x => x.SortGroup)
                .ThenBy(x => x.Name, System.StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Id)
                .ToList();
        }

        public static string KindLabel(DepartmentKind kind)
        {
            switch (kind)
            {
                case DepartmentKind.Administrative:
                    return "Department";
                case DepartmentKind.SubDepartment:
                    return "Sub-department";
                case DepartmentKind.Room:
                    return "Room";
                case DepartmentKind.Grade:
                    return "Year";
                case DepartmentKind.Class:
                    return "Class";
                default:
                    return kind.ToString();
            }
        }

        /// <summary>"Academics > Examinations" for the toolbar button; "All departments" when nothing is chosen.</summary>
        public static string BuildLabel(AssetFilterVm filter, IEnumerable<DepartmentVm> visibleDepartments)
        {
            if (filter == null)
            {
                return AllLabel;
            }

            var byId = ToLookup(visibleDepartments);
            var parts = new List<string>();
            foreach (var id in new[] { filter.DepartmentId, filter.SubDepartmentId, filter.FilterRoomId })
            {
                DepartmentVm unit;
                if (id.HasValue && byId.TryGetValue(id.Value, out unit))
                {
                    parts.Add(GradeDisplay.ToYear(unit.Name ?? string.Empty));
                }
            }

            if (parts.Count == 0)
            {
                return filter.DepartmentId.HasValue ? "Selected department" : AllLabel;
            }

            var label = string.Join(" \u203A ", parts);
            if (filter.IncludeSubUnits == false && !filter.FilterRoomId.HasValue)
            {
                label += " (this unit only)";
            }

            return label;
        }

        /// <summary>Writes the popup's parameters (only the ones set) into a query string collection.</summary>
        public static void WriteQuery(NameValueCollection query, AssetFilterVm filter)
        {
            if (query == null || filter == null)
            {
                return;
            }

            SetOrRemove(query, DepartmentParam, filter.DepartmentId);
            SetOrRemove(query, SubDepartmentParam, filter.SubDepartmentId);
            SetOrRemove(query, RoomParam, filter.FilterRoomId);
            if (filter.IncludeSubUnits.HasValue && (filter.SubDepartmentId.HasValue || filter.FilterRoomId.HasValue || filter.DepartmentId.HasValue))
            {
                query[IncludeSubUnitsParam] = filter.IncludeSubUnits.Value ? "true" : "false";
            }
            else
            {
                query.Remove(IncludeSubUnitsParam);
            }
        }

        /// <summary>Route values for redirects back to Assets/Index (keeps the popup selection).</summary>
        public static IDictionary<string, object> ToRouteValues(AssetFilterVm filter)
        {
            var values = new Dictionary<string, object>();
            if (filter == null)
            {
                return values;
            }

            var query = new NameValueCollection();
            WriteQuery(query, filter);
            foreach (string key in query.AllKeys)
            {
                values[key] = query[key];
            }

            return values;
        }

        /// <summary>The unit a legacy single-department link (e.g. the assign grid) should use: the deepest one chosen.</summary>
        public static int? EffectiveUnitId(AssetFilterVm filter)
        {
            if (filter == null)
            {
                return null;
            }

            return filter.FilterRoomId ?? filter.SubDepartmentId ?? filter.DepartmentId;
        }

        private static void SetOrRemove(NameValueCollection query, string name, int? value)
        {
            if (value.HasValue)
            {
                query[name] = value.Value.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                query.Remove(name);
            }
        }

        private static Dictionary<int, DepartmentVm> ToLookup(IEnumerable<DepartmentVm> departments)
        {
            return (departments ?? Enumerable.Empty<DepartmentVm>())
                .Where(x => x != null)
                .GroupBy(x => x.Id)
                .ToDictionary(g => g.Key, g => g.First());
        }
    }

    /// <summary>One unit in the Asset Register department popup (serialised to the page as JSON).</summary>
    public class AssetUnitFilterOptionVm
    {
        public int Id { get; set; }

        public string Name { get; set; }

        /// <summary>Department, Sub-department, Room, Year or Class.</summary>
        public string Kind { get; set; }

        public bool IsRoom { get; set; }

        /// <summary>Parent unit when the user can see it; null = top-level choice.</summary>
        public int? ParentId { get; set; }

        /// <summary>0 departments, 1 years, 2 anything else at the top level.</summary>
        public int SortGroup { get; set; }
    }
}
