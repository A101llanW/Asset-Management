(function (root) {
    "use strict";

    // 2026-11-12 (Allan 12:58 EAT): linked Department + Room type-ahead boxes for Bulk Label Print and the Asset Register.
    // Replaces the Department dropdown that mixed rooms in with departments.
    // - Department box: every non-room unit in tree order, indented by depth (like the Departments screen).
    // - Room box: only rooms of the chosen department (any depth below it, including homerooms shown under a Year);
    //   all rooms when no department is chosen. Single choice. Room empty = the whole department.
    // - 2026-11-12 14:05 EAT: classes are rooms. Years are in the Department box and their classes in the Room box
    //   (the server puts DepartmentKind Class and Room in Rooms); picking a class first fills its Year.
    // - Picking a room first fills in its department (same idea as Type filling Category).
    // - Picking another department drops a room that is not under it; clearing the department clears the room.
    // Options come from the server (DepartmentRoomPicker.Build: this user's company and scope only):
    //   { Departments: [{ Id, Name, Path, Kind, Depth, ParentId }], Rooms: [{ Id, Name, Path, Kind, DepartmentId, AncestorIds }] }
    // The pure functions below have no DOM or network so tests/js can run them; bind() wires them to AmTypeahead.

    var DEFAULT_TAKE = 300;

    function str(value) {
        return value === null || value === undefined || value === "" ? null : String(value);
    }

    function pick(raw, key) {
        if (!raw) {
            return undefined;
        }
        if (raw[key] !== undefined) {
            return raw[key];
        }
        return raw[key.charAt(0).toLowerCase() + key.slice(1)];
    }

    function createIndex(data) {
        var index = { departments: [], rooms: [], deptById: {}, roomById: {} };
        (pick(data, "Departments") || []).forEach(function (raw) {
            var id = str(pick(raw, "Id"));
            if (!id || index.deptById[id]) {
                return;
            }
            var item = {
                id: id,
                name: pick(raw, "Name") || "",
                path: pick(raw, "Path") || pick(raw, "Name") || "",
                kind: pick(raw, "Kind") || "",
                depth: parseInt(pick(raw, "Depth"), 10) || 0,
                parentId: str(pick(raw, "ParentId"))
            };
            index.departments.push(item);
            index.deptById[id] = item;
        });
        (pick(data, "Rooms") || []).forEach(function (raw) {
            var id = str(pick(raw, "Id"));
            if (!id || index.roomById[id]) {
                return;
            }
            var item = {
                id: id,
                name: pick(raw, "Name") || "",
                path: pick(raw, "Path") || pick(raw, "Name") || "",
                kind: pick(raw, "Kind") || "Room",
                departmentId: str(pick(raw, "DepartmentId")),
                ancestorIds: (pick(raw, "AncestorIds") || []).map(str).filter(function (x) { return !!x; })
            };
            index.rooms.push(item);
            index.roomById[id] = item;
        });
        return index;
    }

    function matches(item, query) {
        var q = (query || "").trim().toLowerCase();
        if (!q) {
            return true;
        }
        return (item.name || "").toLowerCase().indexOf(q) >= 0 || (item.path || "").toLowerCase().indexOf(q) >= 0;
    }

    function roomIsUnder(room, departmentId) {
        if (!room) {
            return false;
        }
        var id = str(departmentId);
        return !id || room.ancestorIds.indexOf(id) >= 0;
    }

    // Department suggestions in tree order (sub-departments right under their parent).
    function suggestDepartments(index, query, take) {
        return index.departments.filter(function (d) { return matches(d, query); }).slice(0, take || DEFAULT_TAKE);
    }

    // Room suggestions: only rooms under the chosen department (all rooms when none is chosen).
    function suggestRooms(index, state, query, take) {
        var departmentId = state && state.department ? state.department.id : null;
        return index.rooms
            .filter(function (r) { return roomIsUnder(r, departmentId) && matches(r, query); })
            .slice(0, take || DEFAULT_TAKE);
    }

    function idOf(raw) {
        if (!raw) {
            return null;
        }
        return str(raw.id !== undefined ? raw.id : pick(raw, "Id"));
    }

    function selectDepartment(state, index, raw) {
        var department = index.deptById[idOf(raw)] || null;
        if (!department) {
            return clear(state, "department");
        }
        state.department = department;
        if (state.room && !roomIsUnder(state.room, department.id)) {
            state.room = null;
        }
        return state;
    }

    function selectRoom(state, index, raw) {
        var room = index.roomById[idOf(raw)] || null;
        if (!room) {
            return clear(state, "room");
        }
        state.room = room;
        // Room first (or a room outside the chosen department): fill in the room's own department.
        // A room inside the chosen department keeps that department (the user may have picked a parent on purpose).
        if (!state.department || !roomIsUnder(room, state.department.id)) {
            state.department = room.departmentId ? (index.deptById[room.departmentId] || null) : null;
        }
        return state;
    }

    function clear(state, level) {
        if (level === "department") {
            state.department = null;
            state.room = null;
        } else if (level === "room") {
            state.room = null;
        }
        return state;
    }

    function createState(index, departmentId, roomId) {
        var state = { department: null, room: null };
        if (departmentId && index.deptById[str(departmentId)]) {
            selectDepartment(state, index, { id: departmentId });
        }
        if (roomId && index.roomById[str(roomId)]) {
            selectRoom(state, index, { id: roomId });
        }
        return state;
    }

    // Ids sent with the asset search / written to the form.
    function filterParams(state) {
        return {
            departmentId: state && state.department ? state.department.id : null,
            roomId: state && state.room ? state.room.id : null
        };
    }

    function stateKey(state) {
        var f = filterParams(state);
        return (f.departmentId || "") + "|" + (f.roomId || "");
    }

    function parentPath(item) {
        var path = item && item.path ? String(item.path) : "";
        var cut = path.lastIndexOf(" > ");
        return cut > 0 ? path.substring(0, cut) : "";
    }

    // ---- DOM wiring (browser only) ----

    function parseData(text) {
        try {
            return JSON.parse(text || "{}");
        } catch (e) {
            return {};
        }
    }

    // options: { container: element with data-am-deptroom, onChange: function (state) {} }
    function bind(options) {
        var doc = root.document;
        var container = options && options.container;
        if (!doc || !container || !root.AmTypeahead) {
            return null;
        }
        var prefix = container.getAttribute("data-am-deptroom");
        var dataEl = doc.querySelector('script[data-am-deptroom-data="' + prefix + '"]');
        var roomCol = doc.querySelector('[data-am-deptroom-room-col="' + prefix + '"]');
        var index = createIndex(parseData(dataEl ? dataEl.textContent : ""));
        var state = createState(index,
            container.getAttribute("data-am-deptroom-selected-department"),
            container.getAttribute("data-am-deptroom-selected-room"));
        var pickers = {};

        // Focusing a box that shows its picked value lists everything again (not just that one name).
        function effectiveQuery(query, selected) {
            return selected && query === selected.name ? "" : query;
        }

        function sync() {
            if (pickers.department) {
                pickers.department.setValue(state.department);
            }
            if (pickers.room) {
                pickers.room.setValue(state.room);
            }
        }

        function apply(mutator) {
            var before = stateKey(state);
            mutator();
            sync();
            if (stateKey(state) !== before && typeof options.onChange === "function") {
                options.onChange(state);
            }
        }

        var deptInput = container.querySelector("[data-am-deptroom-dept-text]");
        var lastDeptQuery = "";
        pickers.department = root.AmTypeahead.attach({
            input: deptInput,
            menu: container.querySelector("[data-am-deptroom-dept-menu]"),
            take: DEFAULT_TAKE,
            source: function (query, take) {
                lastDeptQuery = effectiveQuery(query, state.department);
                return suggestDepartments(index, lastDeptQuery, take);
            },
            indent: function (item) { return lastDeptQuery ? 0 : item.depth; },
            describe: function (item) { return lastDeptQuery ? (parentPath(item) ? "in " + parentPath(item) : item.kind) : item.kind; },
            onSelect: function (item) { apply(function () { selectDepartment(state, index, item); }); },
            onClear: function () { apply(function () { clear(state, "department"); }); }
        });

        pickers.room = roomCol ? root.AmTypeahead.attach({
            input: roomCol.querySelector("[data-am-deptroom-room-text]"),
            menu: roomCol.querySelector("[data-am-deptroom-room-menu]"),
            take: DEFAULT_TAKE,
            source: function (query, take) { return suggestRooms(index, state, effectiveQuery(query, state.room), take); },
            describe: function (item) {
                var department = item.departmentId ? index.deptById[item.departmentId] : null;
                return department ? "in " + department.path : "";
            },
            onSelect: function (item) { apply(function () { selectRoom(state, index, item); }); },
            onClear: function () { apply(function () { clear(state, "room"); }); }
        }) : null;

        [container, roomCol].forEach(function (scope) {
            if (!scope) {
                return;
            }
            Array.prototype.forEach.call(scope.querySelectorAll("[data-am-deptroom-clear]"), function (button) {
                button.addEventListener("click", function () {
                    var level = button.getAttribute("data-am-deptroom-clear");
                    apply(function () { clear(state, level); });
                });
            });
        });

        sync();
        return {
            index: index,
            getState: function () { return state; },
            filterParams: function () { return filterParams(state); }
        };
    }

    var api = {
        createIndex: createIndex,
        createState: createState,
        suggestDepartments: suggestDepartments,
        suggestRooms: suggestRooms,
        selectDepartment: selectDepartment,
        selectRoom: selectRoom,
        clear: clear,
        filterParams: filterParams,
        roomIsUnder: roomIsUnder,
        bind: bind
    };

    if (typeof module !== "undefined" && module.exports) {
        module.exports = api;
    }
    if (root) {
        root.AmDeptRoomPicker = api;
    }
})(typeof window !== "undefined" ? window : this);
