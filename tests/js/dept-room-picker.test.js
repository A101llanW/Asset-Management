/* 2026-11-12 (Allan 12:58 EAT): node tests for the linked Department + Room type-ahead boxes (dept-room-picker.js),
   used by Bulk Label Print and the Asset Register.
   Run: node tests/js/dept-room-picker.test.js   (no packages needed; run by NUnit DepartmentRoomPickerTests too)
   Pure logic only: no DOM, no network, no printer. Data has the shape DepartmentRoomPicker.Build sends (Test-WF-like). */
"use strict";

var assert = require("assert");
var path = require("path");

var repo = path.resolve(__dirname, "..", "..");
var picker = require(path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "dept-room-picker.js"));

var DATA = {
    Departments: [
        { Id: 1456, Name: "Academics", Path: "Academics", Kind: "Department", Depth: 0, ParentId: null },
        { Id: 1484, Name: "Science", Path: "Academics > Science", Kind: "Sub-department", Depth: 1, ParentId: 1456 },
        { Id: 1490, Name: "Physics", Path: "Academics > Science > Physics", Kind: "Sub-department", Depth: 2, ParentId: 1484 },
        { Id: 250, Name: "Administration", Path: "Administration", Kind: "Department", Depth: 0, ParentId: null },
        { Id: 247, Name: "Finance", Path: "Administration > Finance", Kind: "Sub-department", Depth: 1, ParentId: 250 },
        { Id: 305, Name: "Year 7", Path: "Year 7", Kind: "Year", Depth: 0, ParentId: null }
    ],
    Rooms: [
        { Id: 254, Name: "Biology Lab", Path: "Academics > Science > Biology Lab", DepartmentId: 1484, AncestorIds: [1484, 1456] },
        { Id: 1491, Name: "Physics Lab", Path: "Academics > Science > Physics > Physics Lab", DepartmentId: 1490, AncestorIds: [1490, 1484, 1456] },
        { Id: 1517, Name: "Examinations", Path: "Academics > Examinations", DepartmentId: 1456, AncestorIds: [1456] },
        { Id: 248, Name: "Bursar office", Path: "Administration > Finance > Bursar office", DepartmentId: 247, AncestorIds: [247, 250] },
        { Id: 275, Name: "7A", Path: "Year 7 > 7A", DepartmentId: 305, AncestorIds: [1456, 305] },
        { Id: 274, Name: "wellness", Path: "wellness", DepartmentId: null, AncestorIds: [] }
    ]
};

var results = [];
function test(name, fn) {
    try {
        fn();
        results.push({ name: name, ok: true });
    } catch (e) {
        results.push({ name: name, ok: false, error: e && e.stack ? e.stack : String(e) });
    }
}

function ids(items) {
    return items.map(function (x) { return Number(x.id); });
}

var index = picker.createIndex(DATA);

test("department box lists departments in tree order with depth, and no rooms", function () {
    var list = picker.suggestDepartments(index, "");
    assert.deepStrictEqual(ids(list), [1456, 1484, 1490, 250, 247, 305]);
    assert.strictEqual(list[2].depth, 2);
    assert.ok(list.every(function (d) { return d.kind !== "Room"; }));
});

test("department search matches name or path, keeps tree order", function () {
    assert.deepStrictEqual(ids(picker.suggestDepartments(index, "sci")), [1484, 1490], "Physics path contains Science");
    assert.deepStrictEqual(ids(picker.suggestDepartments(index, "FIN")), [247]);
    assert.deepStrictEqual(ids(picker.suggestDepartments(index, "zzz")), []);
});

test("room box with no department lists every room", function () {
    var s = picker.createState(index);
    assert.strictEqual(picker.suggestRooms(index, s, "").length, 6);
});

test("picking a department limits the room list to its rooms (any depth below it)", function () {
    var s = picker.createState(index);
    picker.selectDepartment(s, index, { Id: 1456 });
    assert.deepStrictEqual(ids(picker.suggestRooms(index, s, "")), [254, 1491, 1517, 275]);
    picker.selectDepartment(s, index, { Id: 1484 });
    assert.deepStrictEqual(ids(picker.suggestRooms(index, s, "")), [254, 1491]);
    picker.selectDepartment(s, index, { Id: 247 });
    assert.deepStrictEqual(ids(picker.suggestRooms(index, s, "")), [248]);
    picker.selectDepartment(s, index, { Id: 305 });
    assert.deepStrictEqual(ids(picker.suggestRooms(index, s, "")), [275], "homerooms room under its Year");
});

test("room search is limited to the department too", function () {
    var s = picker.createState(index);
    picker.selectDepartment(s, index, { Id: 1484 });
    assert.deepStrictEqual(ids(picker.suggestRooms(index, s, "lab")), [254, 1491]);
    assert.deepStrictEqual(ids(picker.suggestRooms(index, s, "bursar")), [], "another department's room is not offered");
});

test("room picked first fills its department (like Type fills Category)", function () {
    var s = picker.createState(index);
    picker.selectRoom(s, index, { Id: 254 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "1484", roomId: "254" });
    assert.strictEqual(s.department.name, "Science");
    var y = picker.createState(index);
    picker.selectRoom(y, index, { Id: 275 });
    assert.strictEqual(y.department.id, "305", "homerooms room fills its Year");
});

test("room inside the chosen (parent) department keeps that department", function () {
    var s = picker.createState(index);
    picker.selectDepartment(s, index, { Id: 1456 });
    picker.selectRoom(s, index, { Id: 1491 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "1456", roomId: "1491" });
});

test("room outside the chosen department switches the department to the room's", function () {
    var s = picker.createState(index);
    picker.selectDepartment(s, index, { Id: 250 });
    picker.selectRoom(s, index, { Id: 254 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "1484", roomId: "254" });
});

test("room with no department leaves the department empty", function () {
    var s = picker.createState(index);
    picker.selectRoom(s, index, { Id: 274 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: null, roomId: "274" });
});

test("picking another department drops a room that is not under it; a parent keeps it", function () {
    var s = picker.createState(index);
    picker.selectRoom(s, index, { Id: 1491 });
    picker.selectDepartment(s, index, { Id: 1456 });
    assert.strictEqual(s.room.id, "1491", "Academics is above Physics Lab");
    picker.selectDepartment(s, index, { Id: 250 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "250", roomId: null });
});

test("room is single choice: a second pick replaces the first", function () {
    var s = picker.createState(index);
    picker.selectRoom(s, index, { Id: 254 });
    picker.selectRoom(s, index, { Id: 1491 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "1484", roomId: "1491" });
});

test("clearing: department clears both; room clears only the room (Room empty = whole department)", function () {
    var s = picker.createState(index);
    picker.selectRoom(s, index, { Id: 254 });
    picker.clear(s, "room");
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "1484", roomId: null });
    picker.selectRoom(s, index, { Id: 254 });
    picker.clear(s, "department");
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: null, roomId: null });
});

test("ids not in the company's options are ignored (scoping)", function () {
    var s = picker.createState(index, 9999, 8888);
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: null, roomId: null });
    picker.selectDepartment(s, index, { Id: 1484 });
    picker.selectRoom(s, index, { Id: 8888 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "1484", roomId: null });
});

test("initial state from the server keeps department and room (deep link)", function () {
    var s = picker.createState(index, "1456", "1517");
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "1456", roomId: "1517" });
    var roomOnly = picker.createState(index, null, "248");
    assert.deepStrictEqual(picker.filterParams(roomOnly), { departmentId: "247", roomId: "248" });
});

// 2026-11-12 14:05 EAT (Allan): classes are rooms. Years are in the Department box, their classes in the Room box.
var YEARCLASS = {
    Departments: [
        { Id: 1456, Name: "Academics", Path: "Academics", Kind: "Department", Depth: 0, ParentId: null },
        { Id: 801, Name: "Year 8", Path: "Year 8", Kind: "Year", Depth: 0, ParentId: null },
        { Id: 901, Name: "Year 9", Path: "Academics > Year 9", Kind: "Year", Depth: 1, ParentId: 1456 }
    ],
    Rooms: [
        { Id: 811, Name: "8A", Path: "Year 8 > 8A", Kind: "Class", DepartmentId: 801, AncestorIds: [801] },
        { Id: 812, Name: "8B", Path: "Year 8 > 8B", Kind: "Class", DepartmentId: 801, AncestorIds: [801] },
        { Id: 813, Name: "8A store", Path: "Year 8 > 8A > 8A store", Kind: "Room", DepartmentId: 801, AncestorIds: [811, 801] },
        { Id: 911, Name: "9A", Path: "Academics > Year 9 > 9A", Kind: "Class", DepartmentId: 901, AncestorIds: [901, 1456] }
    ]
};
var yc = picker.createIndex(YEARCLASS);

test("classes are rooms: Department box has Years (indented where they sit), no classes", function () {
    var list = picker.suggestDepartments(yc, "");
    assert.deepStrictEqual(ids(list), [1456, 801, 901]);
    assert.strictEqual(list[2].depth, 1, "Year 9 sits under Academics");
    assert.ok(list.every(function (d) { return d.kind !== "Class" && d.kind !== "Room"; }));
});

test("classes are rooms: a Year lists its classes (and rooms under them) in the Room box", function () {
    var s = picker.createState(yc);
    picker.selectDepartment(s, yc, { Id: 801 });
    assert.deepStrictEqual(ids(picker.suggestRooms(yc, s, "")), [811, 812, 813]);
    assert.strictEqual(picker.suggestRooms(yc, s, "")[0].kind, "Class");
    picker.selectDepartment(s, yc, { Id: 1456 });
    assert.deepStrictEqual(ids(picker.suggestRooms(yc, s, "")), [911], "a parent department lists the classes of its Years");
});

test("classes are rooms: class picked first fills its Year; Room empty = whole Year", function () {
    var s = picker.createState(yc);
    picker.selectRoom(s, yc, { Id: 812 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "801", roomId: "812" });
    picker.clear(s, "room");
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "801", roomId: null });
    picker.selectRoom(s, yc, { Id: 911 });
    assert.deepStrictEqual(picker.filterParams(s), { departmentId: "901", roomId: "911" }, "a class of another Year switches the Year");
});

test("the module has no network or printer calls", function () {
    var src = require("fs").readFileSync(path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "dept-room-picker.js"), "utf8");
    ["fetch(", "XMLHttpRequest", "9100", "BrowserPrint", ".send("].forEach(function (bad) {
        assert.ok(src.indexOf(bad) < 0, "must not contain " + bad);
    });
});

var failed = results.filter(function (r) { return !r.ok; });
results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error)); });
console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
process.exitCode = failed.length ? 1 : 0;
