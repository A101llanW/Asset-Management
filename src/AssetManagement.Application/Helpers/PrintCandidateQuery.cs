using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Validated query for AssetScan/PrintCandidates (scan page print queue and Bulk Label Print).
    /// Sort keys are whitelisted; dates are yyyy-MM-dd calendar days in Kenya time (EAT) converted to the
    /// UTC range used by storage; take is capped at <see cref="MaxTake"/>.
    /// </summary>
    public sealed class PrintCandidateQuery
    {
        public const int MaxTake = 100;
        public const int DefaultTake = 50;

        /// <summary>2026-11-12: highest page number accepted for print candidates (keeps OFFSET bounded).</summary>
        public const int MaxPage = 10000;

        /// <summary>Page number for print candidates: below 1 becomes 1, above <see cref="MaxPage"/> becomes MaxPage.</summary>
        public static int NormalizePage(int? page)
        {
            return Math.Min(Math.Max(page ?? 1, 1), MaxPage);
        }
        public const string DateFormat = "yyyy-MM-dd";

        /// <summary>rel1014a: default sort is date of entry, newest first.</summary>
        public const string DefaultSort = "created";

        /// <summary>
        /// rel1014a: registration-day key (yyyy-MM-dd, Kenya time) for the collapsible day headers on
        /// Bulk Label Print. A missing entry date maps to "unknown".
        /// </summary>
        public static string EntryDayKey(DateTime? createdUtc)
        {
            if (!createdUtc.HasValue)
            {
                return "unknown";
            }

            var utc = createdUtc.Value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(createdUtc.Value, DateTimeKind.Utc)
                : createdUtc.Value.ToUniversalTime();
            return KenyaTimeHelper.FromUtc(utc).ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>tag = asset tag; created = date of entry (Asset.CreatedAt);
        /// assigned = latest AssetAssignment.AssignedDate; activity = latest of CreatedAt, UpdatedAt and AssetCustodyEvent.ActionDate.</summary>
        public static readonly string[] SortKeys = { "tag", "created", "assigned", "activity" };

        public string Sort { get; private set; }

        public string Direction { get; private set; }

        public DateTime? CreatedFromUtc { get; private set; }

        public DateTime? CreatedToUtcExclusive { get; private set; }

        public DateTime? AssignedFromUtc { get; private set; }

        public DateTime? AssignedToUtcExclusive { get; private set; }

        public int Take { get; private set; }

        public string Error { get; private set; }

        public bool IsValid
        {
            get { return Error == null; }
        }

        public static PrintCandidateQuery Parse(
            string sort,
            string direction,
            string createdFrom,
            string createdTo,
            string assignedFrom,
            string assignedTo,
            int? take)
        {
            var query = new PrintCandidateQuery();
            var sortKey = string.IsNullOrWhiteSpace(sort) ? DefaultSort : sort.Trim().ToLowerInvariant();
            if (!SortKeys.Contains(sortKey))
            {
                return Fail(query, "Unknown sort '" + sort + "'. Use one of: " + string.Join(", ", SortKeys) + ".");
            }

            query.Sort = sortKey;
            if (string.IsNullOrWhiteSpace(direction))
            {
                query.Direction = sortKey == "tag" ? "asc" : "desc";
            }
            else
            {
                var dir = direction.Trim().ToLowerInvariant();
                if (dir != "asc" && dir != "desc")
                {
                    return Fail(query, "Direction must be asc or desc.");
                }

                query.Direction = dir;
            }

            DateTime? cFrom, cTo, aFrom, aTo;
            string error;
            if (!TryParseDay(createdFrom, "createdFrom", out cFrom, out error)
                || !TryParseDay(createdTo, "createdTo", out cTo, out error)
                || !TryParseDay(assignedFrom, "assignedFrom", out aFrom, out error)
                || !TryParseDay(assignedTo, "assignedTo", out aTo, out error))
            {
                return Fail(query, error);
            }

            if (cFrom.HasValue && cTo.HasValue && cFrom.Value > cTo.Value)
            {
                return Fail(query, "Entry date 'from' must be on or before 'to'.");
            }

            if (aFrom.HasValue && aTo.HasValue && aFrom.Value > aTo.Value)
            {
                return Fail(query, "Assignment date 'from' must be on or before 'to'.");
            }

            query.CreatedFromUtc = KenyaTimeHelper.StartOfLocalDayToUtc(cFrom);
            query.CreatedToUtcExclusive = KenyaTimeHelper.ExclusiveEndOfLocalDayToUtc(cTo);
            query.AssignedFromUtc = KenyaTimeHelper.StartOfLocalDayToUtc(aFrom);
            query.AssignedToUtcExclusive = KenyaTimeHelper.ExclusiveEndOfLocalDayToUtc(aTo);
            query.Take = Math.Min(Math.Max(take ?? DefaultTake, 1), MaxTake);
            return query;
        }

        private static bool TryParseDay(string value, string name, out DateTime? day, out string error)
        {
            day = null;
            error = null;
            if (string.IsNullOrWhiteSpace(value))
            {
                return true;
            }

            DateTime parsed;
            if (!DateTime.TryParseExact(value.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                error = name + " must be a date in " + DateFormat + " format.";
                return false;
            }

            day = parsed.Date;
            return true;
        }

        /// <summary>Above this many nodes the department filter falls back to the exact node (SQL parameter limit).</summary>
        public const int MaxDepartmentScopeIds = 1500;

        /// <summary>
        /// Department filter for Bulk Label Print: the chosen department/class/room and, when includeDescendants,
        /// every node below it (DepartmentSubtreeHelper, cycle-safe). Null = no department filter.
        /// The filter list shows the rooms of "Grade N homerooms" under Year N (HomeroomYearAlias, display only), so a
        /// Year with sub-departments included also covers its homerooms group and the rooms in it (7A-7D under Year 7).
        /// Only departments in <paramref name="departments"/> (the caller's company / scope list) can be added.
        /// </summary>
        public static IList<int> ResolveDepartmentIds(int? departmentId, bool includeDescendants, IEnumerable<DepartmentVm> departments)
        {
            if (!departmentId.HasValue || departmentId.Value <= 0)
            {
                return null;
            }

            if (!includeDescendants)
            {
                return new List<int> { departmentId.Value };
            }

            var list = (departments ?? Enumerable.Empty<DepartmentVm>()).Where(x => x != null).ToList();
            var ids = DepartmentSubtreeHelper.GetSelfAndDescendantIds(departmentId.Value, list);
            foreach (var alias in HomeroomYearAlias.BuildMap(list).Where(x => ids.Contains(x.Value)).ToList())
            {
                ids.UnionWith(DepartmentSubtreeHelper.GetSelfAndDescendantIds(alias.Key, list));
            }

            if (ids.Count > MaxDepartmentScopeIds)
            {
                return new List<int> { departmentId.Value };
            }

            return ids.OrderBy(x => x).ToList();
        }

        /// <summary>
        /// 2026-11-12 (Allan 12:58 EAT): Room box on Bulk Label Print. A picked room filters to that room only.
        /// Null when no room was picked (the department filter applies). <paramref name="noMatch"/> is true when the room is
        /// not one of the caller's rooms or classes (another company, out of scope, not a Room/Class) or is not under the picked department:
        /// the caller then returns no assets (never widened to the department or the whole company).
        /// </summary>
        public static IList<int> ResolveRoomIds(int? departmentId, int? roomId, IEnumerable<DepartmentVm> departments, out bool noMatch)
        {
            noMatch = false;
            var room = NormalizeId(roomId);
            if (!room.HasValue)
            {
                return null;
            }

            var list = (departments ?? Enumerable.Empty<DepartmentVm>()).Where(x => x != null).ToList();
            var department = NormalizeId(departmentId);
            var fits = department.HasValue
                ? DepartmentRoomPicker.IsRoomUnder(room.Value, department.Value, list)
                : DepartmentRoomPicker.IsVisibleRoom(room.Value, list);
            if (!fits)
            {
                noMatch = true;
                return new List<int>();
            }

            // 2026-11-12 14:05 EAT: a class is a room too. The picked room/class and anything under it (a class with rooms
            // inside it); a plain room is a leaf, so this is that room only.
            return DepartmentRoomPicker.SubtreeWithHomerooms(room.Value, list).OrderBy(x => x != room.Value).ThenBy(x => x).ToList();
        }

        /// <summary>Positive ids only; anything else means "no filter".</summary>
        public static int? NormalizeId(int? id)
        {
            return id.HasValue && id.Value > 0 ? id : null;
        }

        private static PrintCandidateQuery Fail(PrintCandidateQuery query, string error)
        {
            query.Error = error;
            query.Take = DefaultTake;
            return query;
        }
    }
}
