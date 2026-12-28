/* 2026-11-13 (Allan, approved 12:56 EAT): Create similar rows table. Pure functions only: no DOM, no network, no printer.
   Run: node tests/js/create-similar.test.js (also run by NUnit QaFindingsBatchTests). */
"use strict";
var assert = require("assert");
var path = require("path");
var fs = require("fs");
var repo = path.resolve(__dirname, "..", "..");
var file = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "create-similar.js");
var source = fs.readFileSync(file, "utf8");
var cs = require(file);
var results = [];

function test(name, fn) {
    try { fn(); results.push({ name: name, ok: true }); } catch (e) { results.push({ name: name, ok: false, error: e && e.message }); }
}

test("warranty end = start + length - 1 day (months)", function () {
    assert.strictEqual(cs.warrantyEnd("2026-01-01", 12, "months"), "2026-12-31");
    assert.strictEqual(cs.warrantyEnd("2026-03-15", 12, "months"), "2027-03-14");
    assert.strictEqual(cs.warrantyEnd("2026-01-01", 1, "months"), "2026-01-31");
});

test("warranty end in days", function () {
    assert.strictEqual(cs.warrantyEnd("2026-01-01", 90, "days"), "2026-03-31");
    assert.strictEqual(cs.warrantyEnd("2026-01-01", 1, "days"), "2026-01-01");
});

test("warranty end: leap year and short months clamp to the month end", function () {
    assert.strictEqual(cs.warrantyEnd("2024-02-29", 12, "months"), "2025-02-28");
    assert.strictEqual(cs.warrantyEnd("2026-01-31", 1, "months"), "2026-02-28");
    assert.strictEqual(cs.warrantyEnd("2024-01-31", 1, "months"), "2024-02-29");
    assert.strictEqual(cs.warrantyEnd("2026-02-28", 12, "months"), "2027-02-27");
});

test("no warranty when blank, 0 or bad date", function () {
    assert.strictEqual(cs.warrantyEnd("2026-01-01", "", "months"), "");
    assert.strictEqual(cs.warrantyEnd("2026-01-01", 0, "months"), "");
    assert.strictEqual(cs.warrantyEnd("", 12, "months"), "");
    assert.strictEqual(cs.warrantyEnd("2026-02-30", 12, "months"), "");
});

test("quantity is clamped to 1-100", function () {
    assert.strictEqual(cs.clampQuantity(0), 1);
    assert.strictEqual(cs.clampQuantity("abc"), 1);
    assert.strictEqual(cs.clampQuantity(101), 100);
    assert.strictEqual(cs.clampQuantity("7"), 7);
    assert.strictEqual(cs.MAX, 100);
});

test("resizing keeps typed rows and adds rows with the batch defaults", function () {
    var rows = [{ departmentId: "251", purchaseDate: "2026-01-01", cost: "10", serial: "A", warrantyLength: "", warrantyUnit: "months" }];
    var out = cs.resizeRows(rows, 3, { departmentId: 247, purchaseDate: "2026-02-02", cost: 5 });
    assert.strictEqual(out.length, 3);
    assert.strictEqual(out[0].serial, "A");
    assert.deepStrictEqual(out[2], { departmentId: "247", purchaseDate: "2026-02-02", cost: "5", serial: "", warrantyLength: "", warrantyUnit: "months" });
    assert.strictEqual(cs.resizeRows(out, 1, {}).length, 1);
    assert.strictEqual(cs.resizeRows([], 500, {}).length, 100);
});

test("new rows start with a blank cost (Not set), never 0", function () {
    assert.strictEqual(cs.blankRow({}).cost, "");
    assert.strictEqual(cs.blankRow({ cost: null }).cost, "");
    assert.strictEqual(cs.blankRow({ cost: "" }).cost, "");
    assert.strictEqual(cs.blankRow({ cost: "0" }).cost, "0");
    var blank = cs.resizeRows([], 2, {});
    assert.strictEqual(cs.needsShrinkConfirm(blank, 1, {}), false);
    blank[1].cost = "0";
    assert.strictEqual(cs.needsShrinkConfirm(blank, 1, {}), true, "a typed 0 differs from blank");
});

test("shrinking asks only when dropped rows have typed values", function () {
    var d = { purchaseDate: "2026-02-02", cost: "0" };
    var plain = cs.resizeRows([], 3, d);
    assert.strictEqual(cs.needsShrinkConfirm(plain, 1, d), false);
    plain[2].serial = "SN-9";
    assert.strictEqual(cs.needsShrinkConfirm(plain, 2, d), true);
    var dated = cs.resizeRows([], 3, d);
    dated[1].purchaseDate = "2025-01-01";
    assert.strictEqual(cs.needsShrinkConfirm(dated, 1, d), true);
    assert.strictEqual(cs.needsShrinkConfirm(dated, 2, d), false);
});

test("set all rows (room, date, cost) without changing serials", function () {
    var rows = cs.resizeRows([], 3, { purchaseDate: "2026-01-01" });
    rows[1].serial = "X";
    var out = cs.setAll(rows, "departmentId", 254);
    assert.ok(out.every(function (r) { return r.departmentId === "254"; }));
    assert.strictEqual(out[1].serial, "X");
    assert.strictEqual(rows[0].departmentId, "", "original rows untouched");
    assert.ok(cs.setAll(out, "cost", "1500").every(function (r) { return r.cost === "1500"; }));
});

test("tag preview: consecutive numbers per prefix, blank without a room, random when structured tags are off", function () {
    var rows = [{ departmentId: "251" }, { departmentId: "251" }, { departmentId: "254" }, { departmentId: "" }, { departmentId: "999" }, { departmentId: "247" }];
    var previews = {
        "251": { structured: true, prefix: "ENT-ART", next: 24 },
        "254": { structured: true, prefix: "ENT-ART", next: 24 },
        "247": { structured: false }
    };
    assert.deepStrictEqual(cs.previewTags(rows, previews), ["ENT-ART-024", "ENT-ART-025", "ENT-ART-026", "", "\u2026", "random tag on save"]);
    assert.deepStrictEqual(cs.previewTags([{ departmentId: "1" }], { "1": { structured: true, prefix: "AD", next: 1000 } }), ["AD-1000"]);
});

test("duplicate serials are found (trimmed, any case)", function () {
    var rows = [{ serial: "SN-4471" }, { serial: "" }, { serial: "x" }, { serial: " sn-4471 " }, { serial: "X" }];
    assert.deepStrictEqual(cs.duplicateSerialRows(rows), [0, 2, 3, 4]);
    assert.deepStrictEqual(cs.duplicateSerialRows([{ serial: "" }, { serial: "" }]), []);
});

test("display date", function () {
    assert.strictEqual(cs.formatDisplay("2026-12-31"), "31 Dec 2026");
});

test("no printing and no room-picker changes from this page", function () {
    assert.ok(source.indexOf("9100") < 0 && source.indexOf("9101") < 0 && source.indexOf("BrowserPrint") < 0, "no printer access");
    assert.ok(source.toLowerCase().indexOf("print") < 0, "no print calls");
    assert.ok(source.indexOf("dept-room-picker") < 0);
});

var failed = results.filter(function (r) { return !r.ok; });
results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error)); });
console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
process.exitCode = failed.length ? 1 : 0;
