(function () {
    "use strict";

    // 2026-11-12 (Allan 12:58 EAT): Asset Register Department + Room type-ahead boxes (dept-room-picker.js).
    // Writes the choice into the filter form's hidden inputs (same query parameters the Nov 9 popup used):
    //   DepartmentId = the Department box (any non-room unit), FilterRoomId = the Room box,
    //   IncludeSubUnits = true (Room empty = the whole department), SubDepartmentId = cleared (no separate level now).
    // Changing DepartmentId fires "change" on an input marked data-live-filter-watch, so live-filter.js reloads page 1.

    function setHidden(input, value) {
        if (!input) {
            return;
        }
        input.value = value || "";
        input.disabled = !value;
    }

    function init() {
        var form = document.getElementById("amAssetListFilterForm");
        var container = form ? form.querySelector("[data-am-deptroom]") : null;
        if (!container || !window.AmDeptRoomPicker) {
            return;
        }

        var department = document.getElementById("amUnitFilterDepartmentId");
        var subDepartment = document.getElementById("amUnitFilterSubDepartmentId");
        var room = document.getElementById("amUnitFilterRoomId");
        var include = document.getElementById("amUnitFilterIncludeSubUnits");
        // 2026-11-12 15:28 EAT (Allan): "Include sub-departments and rooms" checkbox under the boxes (same as Bulk Label
        // Print). Ticked (default) = IncludeSubUnits=true (Room empty = the whole department); unticked = the chosen unit only.
        var includeBox = document.getElementById("amAssetFilterIncludeSub");
        var current = { departmentId: department && !department.disabled ? department.value : "", roomId: room && !room.disabled ? room.value : "" };

        function includeValue() {
            return includeBox && !includeBox.checked ? "false" : "true";
        }

        function write(picked) {
            current = picked;
            setHidden(department, picked.departmentId);
            setHidden(subDepartment, "");
            setHidden(room, picked.roomId);
            setHidden(include, picked.departmentId || picked.roomId ? includeValue() : "");
            if (department) {
                department.dispatchEvent(new Event("change", { bubbles: true }));
            }
        }

        window.AmDeptRoomPicker.bind({
            container: container,
            onChange: function (state) {
                write(window.AmDeptRoomPicker.filterParams(state));
            }
        });

        if (includeBox) {
            includeBox.addEventListener("change", function () {
                if (current.departmentId || current.roomId) {
                    write(current);
                }
            });
        }
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
