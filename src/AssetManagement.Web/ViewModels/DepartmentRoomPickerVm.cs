using System.Linq;
using AssetManagement.Application.Helpers;

namespace AssetManagement.Web.ViewModels
{
    /// <summary>
    /// 2026-11-12 (Allan 12:58 EAT): model for Views/Shared/_DepartmentRoomPicker.cshtml, the linked Department + Room
    /// type-ahead boxes on Bulk Label Print and the Asset Register. The page keeps the chosen ids in its own hidden inputs.
    /// </summary>
    public class DepartmentRoomPickerVm
    {
        /// <summary>Element id prefix, e.g. "amScanBatch" gives amScanBatchDepartmentText / amScanBatchRoomText.</summary>
        public string IdPrefix { get; set; }

        public DepartmentRoomOptionsVm Options { get; set; }

        public int? SelectedDepartmentId { get; set; }

        public int? SelectedRoomId { get; set; }

        /// <summary>Bootstrap column class for each of the two boxes.</summary>
        public string ColumnClass { get; set; }

        /// <summary>true = small controls (Bulk Label Print), false = normal size (Asset Register toolbar).</summary>
        public bool Small { get; set; }

        /// <summary>Show "Department" / "Room" labels above the boxes (false = aria-label only).</summary>
        public bool ShowLabels { get; set; }

        public string SelectedDepartmentName
        {
            get { return NameOf(Options == null ? null : Options.Departments, SelectedDepartmentId); }
        }

        public string SelectedRoomName
        {
            get { return NameOf(Options == null ? null : Options.Rooms, SelectedRoomId); }
        }

        private static string NameOf(System.Collections.Generic.IEnumerable<DepartmentRoomOptionVm> items, int? id)
        {
            if (items == null || !id.HasValue)
            {
                return string.Empty;
            }

            var match = items.FirstOrDefault(x => x.Id == id.Value);
            return match == null ? string.Empty : match.Name;
        }
    }
}
