using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Linked Department + Room type-ahead pickers on Bulk Label Print and the Asset Register (Allan, 2026-11-12 12:58 EAT):
    /// the old Department dropdown mixed rooms in with departments. Now the Department box lists every non-room unit in tree
    /// order with its depth (indented like the Departments screen) and the Room box lists only rooms (DepartmentKind.Room).
    /// A room belongs to a department when the department is above it in the stored tree or in the displayed tree
    /// (a room in a "Grade N homerooms" group is shown under Year N, see <see cref="HomeroomYearAlias"/>), so the Room list
    /// for a department matches the rooms that "Room empty = whole department" covers.
    /// Built from the caller's company- and scope-filtered departments only; inactive units (and units under an inactive
    /// parent) are left out by <see cref="DepartmentTreeHelper.BuildTreeOptions"/>.
    /// </summary>
    public static class DepartmentRoomPicker
    {
        private const int MaxDepth = 32;

        public static DepartmentRoomOptionsVm Build(IEnumerable<DepartmentVm> visibleDepartments)
        {
            var list = Distinct(visibleDepartments);
            var byId = list.ToDictionary(x => x.Id);
            var aliasMap = HomeroomYearAlias.BuildMap(list);
            var ordered = DepartmentTreeHelper.BuildTreeOptions(list, false);
            var shownIds = new HashSet<int>(ordered.Select(x => x.Key));
            var result = new DepartmentRoomOptionsVm();

            foreach (var pair in ordered)
            {
                DepartmentVm unit;
                if (!byId.TryGetValue(pair.Key, out unit))
                {
                    continue;
                }

                var displayChain = DisplayAncestors(unit, byId, aliasMap).Where(shownIds.Contains).ToList();
                var name = GradeDisplay.ToYear(unit.Name ?? string.Empty);
                var path = GradeDisplay.ToYear(pair.Value ?? string.Empty);
                if (unit.DepartmentKind == DepartmentKind.Room)
                {
                    var departmentId = displayChain.FirstOrDefault(id => byId[id].DepartmentKind != DepartmentKind.Room);
                    result.Rooms.Add(new DepartmentRoomOptionVm
                    {
                        Id = unit.Id,
                        Name = name,
                        Path = path,
                        Kind = AssetUnitFilter.KindLabel(unit.DepartmentKind),
                        DepartmentId = departmentId > 0 ? departmentId : (int?)null,
                        AncestorIds = AllAncestors(unit, byId, aliasMap).Where(shownIds.Contains).ToList()
                    });
                }
                else
                {
                    result.Departments.Add(new DepartmentRoomOptionVm
                    {
                        Id = unit.Id,
                        Name = name,
                        Path = path,
                        Kind = AssetUnitFilter.KindLabel(unit.DepartmentKind),
                        Depth = displayChain.Count,
                        ParentId = displayChain.Count > 0 ? displayChain[0] : (int?)null
                    });
                }
            }

            return result;
        }

        /// <summary>
        /// True when <paramref name="roomId"/> is a room the caller can see and <paramref name="departmentId"/> is one of its
        /// ancestors (stored or displayed tree). Both ids must be in <paramref name="visibleDepartments"/>.
        /// </summary>
        public static bool IsRoomUnder(int roomId, int departmentId, IEnumerable<DepartmentVm> visibleDepartments)
        {
            var list = Distinct(visibleDepartments);
            var byId = list.ToDictionary(x => x.Id);
            DepartmentVm room;
            if (!byId.TryGetValue(roomId, out room) || room.DepartmentKind != DepartmentKind.Room || !byId.ContainsKey(departmentId))
            {
                return false;
            }

            return AllAncestors(room, byId, HomeroomYearAlias.BuildMap(list)).Contains(departmentId);
        }

        /// <summary>True when <paramref name="roomId"/> is a Room among <paramref name="visibleDepartments"/>.</summary>
        public static bool IsVisibleRoom(int roomId, IEnumerable<DepartmentVm> visibleDepartments)
        {
            return Distinct(visibleDepartments).Any(x => x.Id == roomId && x.DepartmentKind == DepartmentKind.Room);
        }

        /// <summary>
        /// The unit and everything below it, plus the "Grade N homerooms" groups shown under a Year in that set and their
        /// rooms (same rule as Bulk Label Print's <see cref="PrintCandidateQuery.ResolveDepartmentIds"/>).
        /// </summary>
        public static IList<int> SubtreeWithHomerooms(int rootId, IEnumerable<DepartmentVm> departments)
        {
            var list = Distinct(departments);
            var ids = new HashSet<int>(AssetUnitFilter.SubtreeIds(rootId, list));
            var aliasMap = HomeroomYearAlias.BuildMap(list);
            foreach (var alias in aliasMap.Where(x => ids.Contains(x.Value)).ToList())
            {
                ids.UnionWith(AssetUnitFilter.SubtreeIds(alias.Key, list));
            }

            return ids.ToList();
        }

        private static List<DepartmentVm> Distinct(IEnumerable<DepartmentVm> departments)
        {
            return (departments ?? Enumerable.Empty<DepartmentVm>())
                .Where(x => x != null)
                .GroupBy(x => x.Id)
                .Select(g => g.First())
                .ToList();
        }

        /// <summary>Displayed parents, nearest first (a homerooms group is replaced by its Year). Cycle-safe.</summary>
        private static List<int> DisplayAncestors(DepartmentVm unit, IDictionary<int, DepartmentVm> byId, IDictionary<int, int> aliasMap)
        {
            var result = new List<int>();
            var seen = new HashSet<int> { unit.Id };
            var parentId = HomeroomYearAlias.DisplayParentId(unit.ParentDepartmentId, aliasMap);
            while (parentId.HasValue && seen.Add(parentId.Value) && result.Count < MaxDepth)
            {
                DepartmentVm parent;
                if (!byId.TryGetValue(parentId.Value, out parent))
                {
                    break;
                }

                result.Add(parent.Id);
                parentId = HomeroomYearAlias.DisplayParentId(parent.ParentDepartmentId, aliasMap);
            }

            return result;
        }

        /// <summary>Stored parents plus displayed parents (nearest first, no duplicates). Cycle-safe.</summary>
        private static List<int> AllAncestors(DepartmentVm unit, IDictionary<int, DepartmentVm> byId, IDictionary<int, int> aliasMap)
        {
            var result = new List<int>();
            var seen = new HashSet<int> { unit.Id };
            var parentId = unit.ParentDepartmentId;
            while (parentId.HasValue && seen.Add(parentId.Value) && result.Count < MaxDepth)
            {
                DepartmentVm parent;
                if (!byId.TryGetValue(parentId.Value, out parent))
                {
                    break;
                }

                result.Add(parent.Id);
                parentId = parent.ParentDepartmentId;
            }

            foreach (var id in DisplayAncestors(unit, byId, aliasMap))
            {
                if (!result.Contains(id))
                {
                    result.Add(id);
                }
            }

            return result;
        }
    }

    /// <summary>Options for the linked Department + Room pickers (serialised to the page as JSON).</summary>
    public class DepartmentRoomOptionsVm
    {
        public IList<DepartmentRoomOptionVm> Departments { get; set; } = new List<DepartmentRoomOptionVm>();

        public IList<DepartmentRoomOptionVm> Rooms { get; set; } = new List<DepartmentRoomOptionVm>();
    }

    public class DepartmentRoomOptionVm
    {
        public int Id { get; set; }

        public string Name { get; set; }

        /// <summary>"Academics &gt; Science &gt; Biology Lab" (search text and context).</summary>
        public string Path { get; set; }

        /// <summary>Department, Sub-department, Year, Class or Room.</summary>
        public string Kind { get; set; }

        /// <summary>Department box: indent level (0 = top). Rooms: 0.</summary>
        public int Depth { get; set; }

        /// <summary>Department box: displayed parent (null = top level).</summary>
        public int? ParentId { get; set; }

        /// <summary>Room box: the department a room-first pick fills in (nearest displayed non-room parent).</summary>
        public int? DepartmentId { get; set; }

        /// <summary>Room box: every department the room counts under (stored and displayed tree).</summary>
        public IList<int> AncestorIds { get; set; }
    }
}
