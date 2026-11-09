// Asset Register department popup (Allan, 2026-11-09): Department -> Sub-department -> Room.
// The choice is written to hidden inputs in #amAssetListFilterForm (DepartmentId, SubDepartmentId, FilterRoomId,
// IncludeSubUnits) and the page reloads with them in the URL, so it is bookmarkable and survives paging, sorting and
// live search. The server checks every id again (AssetUnitFilter.Apply); this script only builds the pickers.
(function () {
    "use strict";

    var ALL_LABEL = "All departments";

    function byId(id) {
        return document.getElementById(id);
    }

    function addOption(parent, value, text) {
        var option = document.createElement("option");
        option.value = value == null ? "" : String(value);
        option.textContent = text;
        parent.appendChild(option);
        return option;
    }

    function addGroup(select, label) {
        var group = document.createElement("optgroup");
        group.label = label;
        select.appendChild(group);
        return group;
    }

    function setHidden(input, value) {
        if (!input) {
            return;
        }
        var has = value !== null && value !== undefined && String(value) !== "";
        input.value = has ? String(value) : "";
        input.disabled = !has;
    }

    function init() {
        var dataEl = byId("amUnitFilterData");
        var modalEl = byId("amUnitFilterModal");
        var form = byId("amAssetListFilterForm");
        var openBtn = byId("amUnitFilterOpen");
        if (!dataEl || !modalEl || !form || !openBtn) {
            return;
        }

        var units = [];
        try {
            units = JSON.parse(dataEl.textContent || "[]") || [];
        } catch (err) {
            units = [];
        }

        var map = {};
        var kids = {};
        units.forEach(function (u) {
            map[String(u.Id)] = u;
            var key = u.ParentId == null ? "root" : String(u.ParentId);
            (kids[key] = kids[key] || []).push(u);
        });

        function children(id) {
            return kids[id == null || id === "" ? "root" : String(id)] || [];
        }

        var level1 = byId("amUnitFilterLevel1");
        var level2 = byId("amUnitFilterLevel2");
        var level3 = byId("amUnitFilterLevel3");
        var include = byId("amUnitFilterInclude");
        var hint = byId("amUnitFilterHint");
        var hDept = byId("amUnitFilterDepartmentId");
        var hSub = byId("amUnitFilterSubDepartmentId");
        var hRoom = byId("amUnitFilterRoomId");
        var hInclude = byId("amUnitFilterIncludeSubUnits");

        function fillLevel1() {
            level1.innerHTML = "";
            addOption(level1, "", ALL_LABEL);
            var groups = {};
            children(null).forEach(function (u) {
                var label = u.SortGroup === 0 ? "Departments" : (u.SortGroup === 1 ? "Years" : "Other units");
                if (!groups[label]) {
                    groups[label] = addGroup(level1, label);
                }
                addOption(groups[label], u.Id, u.SortGroup === 2 ? u.Name + " (" + u.Kind + ")" : u.Name);
            });
        }

        function fillLevel2(deptId) {
            level2.innerHTML = "";
            var dept = map[String(deptId)];
            var subs = deptId ? children(deptId).filter(function (u) { return !u.IsRoom; }) : [];
            addOption(level2, "", dept ? (subs.length ? "All of " + dept.Name : "No sub-departments") : "Pick a department first");
            subs.forEach(function (u) {
                addOption(level2, u.Id, u.Name + (u.Kind && u.Kind !== "Sub-department" ? " (" + u.Kind + ")" : ""));
            });
            level2.disabled = !subs.length;
        }

        function fillLevel3(deptId, subId) {
            level3.innerHTML = "";
            var count = 0;
            if (!deptId) {
                addOption(level3, "", "Pick a department first");
                level3.disabled = true;
                return;
            }
            var first = addOption(level3, "", "All rooms");
            if (subId) {
                children(subId).filter(function (u) { return u.IsRoom; }).forEach(function (u) {
                    var o = addOption(level3, u.Id, u.Name);
                    o.setAttribute("data-sub", String(subId));
                    count++;
                });
            } else {
                var dept = map[String(deptId)];
                var direct = children(deptId).filter(function (u) { return u.IsRoom; });
                if (direct.length) {
                    var directGroup = addGroup(level3, "Directly under " + (dept ? dept.Name : "this department"));
                    direct.forEach(function (u) {
                        addOption(directGroup, u.Id, u.Name).setAttribute("data-sub", "");
                        count++;
                    });
                }
                children(deptId).filter(function (u) { return !u.IsRoom; }).forEach(function (sub) {
                    var rooms = children(sub.Id).filter(function (u) { return u.IsRoom; });
                    if (!rooms.length) {
                        return;
                    }
                    var group = addGroup(level3, sub.Name);
                    rooms.forEach(function (u) {
                        addOption(group, u.Id, u.Name).setAttribute("data-sub", String(sub.Id));
                        count++;
                    });
                });
            }
            if (!count) {
                first.textContent = "No rooms here";
            }
            level3.disabled = !count;
        }

        function refreshInclude() {
            var stopsAboveRoom = !!level1.value && !level3.value;
            include.disabled = !stopsAboveRoom;
            if (hint) {
                if (!level1.value) {
                    hint.textContent = "Showing every department you can see.";
                } else if (level3.value) {
                    hint.textContent = "Only assets registered in this room.";
                } else {
                    hint.textContent = include.checked
                        ? "Assets here and in every sub-department and room below."
                        : "Only assets registered on this unit itself.";
                }
            }
        }

        // Pre-select from the hidden inputs; a legacy ?DepartmentId=<room or sub-unit> is placed by walking its parents.
        function preselect() {
            var deptId = hDept && !hDept.disabled ? hDept.value : "";
            var subId = hSub && !hSub.disabled ? hSub.value : "";
            var roomId = hRoom && !hRoom.disabled ? hRoom.value : "";
            if (deptId && map[deptId] && map[deptId].ParentId != null && !subId && !roomId) {
                var chain = [];
                var current = map[deptId];
                var guard = 0;
                while (current && guard++ < 20) {
                    chain.unshift(current);
                    current = current.ParentId == null ? null : map[String(current.ParentId)];
                }
                deptId = String(chain[0].Id);
                chain.slice(1).forEach(function (u) {
                    if (u.IsRoom) {
                        roomId = String(u.Id);
                    } else if (!subId) {
                        subId = String(u.Id);
                    }
                });
            }
            fillLevel1();
            level1.value = map[deptId] ? deptId : "";
            fillLevel2(level1.value);
            level2.value = level1.value && map[subId] ? subId : "";
            fillLevel3(level1.value, level2.value);
            level3.value = level1.value && map[roomId] ? roomId : "";
            include.checked = !(hInclude && !hInclude.disabled && hInclude.value === "false");
            refreshInclude();
        }

        function navigate() {
            var params = new URLSearchParams();
            Array.prototype.forEach.call(form.elements, function (el) {
                if (!el || !el.name || el.disabled) {
                    return;
                }
                var type = (el.type || "").toLowerCase();
                if (type === "submit" || type === "button" || type === "file" || type === "reset") {
                    return;
                }
                if ((type === "checkbox" || type === "radio") && !el.checked) {
                    return;
                }
                if ((el.tagName || "").toLowerCase() === "select" && el.multiple) {
                    Array.prototype.forEach.call(el.selectedOptions || [], function (opt) {
                        params.append(el.name, opt.value);
                    });
                    return;
                }
                params.append(el.name, el.value == null ? "" : el.value);
            });
            // Keep the current sort; start again at page 1.
            var current = new URLSearchParams(window.location.search);
            ["sort", "direction"].forEach(function (name) {
                if (current.get(name) && !params.has(name)) {
                    params.set(name, current.get(name));
                }
            });
            params.set("page", "1");
            var base = (form.getAttribute("action") || window.location.pathname).split("?")[0];
            window.location.assign(base + "?" + params.toString());
        }

        function apply() {
            var deptId = level1.value;
            var subId = deptId ? level2.value : "";
            var roomId = deptId ? level3.value : "";
            setHidden(hDept, deptId);
            setHidden(hSub, subId);
            setHidden(hRoom, roomId);
            setHidden(hInclude, deptId ? (roomId || include.checked ? "true" : "false") : "");
            navigate();
        }

        function clearAll() {
            setHidden(hDept, "");
            setHidden(hSub, "");
            setHidden(hRoom, "");
            setHidden(hInclude, "");
            navigate();
        }

        level1.addEventListener("change", function () {
            fillLevel2(level1.value);
            fillLevel3(level1.value, "");
            refreshInclude();
        });
        level2.addEventListener("change", function () {
            fillLevel3(level1.value, level2.value);
            refreshInclude();
        });
        level3.addEventListener("change", function () {
            var picked = level3.options[level3.selectedIndex];
            var sub = picked ? picked.getAttribute("data-sub") : null;
            if (level3.value && sub && level2.value !== sub) {
                var roomId = level3.value;
                level2.value = sub;
                fillLevel3(level1.value, sub);
                level3.value = roomId;
            }
            refreshInclude();
        });
        include.addEventListener("change", refreshInclude);

        openBtn.addEventListener("click", function () {
            preselect();
            if (window.bootstrap && window.bootstrap.Modal) {
                window.bootstrap.Modal.getOrCreateInstance(modalEl).show();
            }
        });

        modalEl.querySelectorAll("[data-am-unit-filter-apply]").forEach(function (btn) {
            btn.addEventListener("click", apply);
        });
        modalEl.querySelectorAll("[data-am-unit-filter-clear]").forEach(function (btn) {
            btn.addEventListener("click", clearAll);
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
