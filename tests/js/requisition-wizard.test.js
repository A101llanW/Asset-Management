/* Requisition wizard word-bank search. Pure functions only: no DOM, no network.
   Run: node tests/js/requisition-wizard.test.js */
"use strict";
var assert = require("assert");
var path = require("path");
var repo = path.resolve(__dirname, "..", "..");
var wb = require(path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "requisition-wizard.js"));
var results = [];

function test(name, fn) {
    try { fn(); results.push({ name: name, ok: true }); } catch (e) { results.push({ name: name, ok: false, error: e && e.message }); }
}

// Same starter entries the server renders (subset), as [word, also finds...].
var bank = wb.buildBank([
    ["seat", "chair", "foldable chair", "folding chair", "stool", "bench", "armchair", "couch", "sofa", "seating"],
    ["laptop", "notebook", "notebook computer", "chromebook", "macbook"],
    ["foldable", "folding", "folderable", "folderble", "collapsible"],
    ["folding", "foldable", "folderable", "folderble", "collapsible"],
    ["ac", "air conditioner", "aircon"],
    ["air conditioner", "ac", "aircon"]
]);

var catalog = {
    categories: [{ id: 1, name: "Furniture" }, { id: 2, name: "IT Equipment" }],
    types: [{ id: 10, name: "Chairs", parentId: 1 }, { id: 11, name: "Stools", parentId: 1 }, { id: 20, name: "Laptops", parentId: 2 }, { id: 21, name: "Boards", parentId: 1 }],
    subTypes: [
        { id: 100, name: "Black foldable chair", parentId: 10 },
        { id: 101, name: "Folding chair", parentId: 10 },
        { id: 102, name: "Office chair", parentId: 10 },
        { id: 110, name: "Plastic stool", parentId: 11 },
        { id: 200, name: "Dell Latitude", parentId: 20 },
        { id: 210, name: "Whiteboard", parentId: 21 }
    ]
};

test("seat finds foldable chairs", function () {
    var names = wb.searchCatalog(bank, "seat", catalog).map(function (r) { return r.name; });
    assert.ok(names.indexOf("Black foldable chair") >= 0);
    assert.ok(names.indexOf("Folding chair") >= 0);
    assert.ok(names.indexOf("Plastic stool") >= 0);
    assert.ok(names.indexOf("Whiteboard") < 0);
});

test("a result carries its category, type and sub-type ids", function () {
    var r = wb.searchCatalog(bank, "foldable", catalog)[0];
    assert.strictEqual(r.subTypeId, 100);
    assert.strictEqual(r.typeId, 10);
    assert.strictEqual(r.categoryId, 1);
    assert.strictEqual(r.typeName, "Chairs");
});

test("case-insensitive and plural", function () {
    assert.ok(wb.matches(bank, "SEATS", "Folding Chair"));
    assert.ok(wb.matches(bank, "chairs", "Office chair"));
});

test("plain name hits come before word-bank hits", function () {
    var names = wb.searchCatalog(bank, "folding", catalog).map(function (r) { return r.name; });
    assert.deepStrictEqual(names.slice(0, 2), ["Folding chair", "Black foldable chair"]);
});

test("type name search: laptop finds sub-types under Laptops", function () {
    var names = wb.searchCatalog(bank, "laptop", catalog).map(function (r) { return r.name; });
    assert.deepStrictEqual(names, ["Dell Latitude"]);
});

test("word-bank words match whole words only", function () {
    assert.ok(!wb.matches(bank, "air conditioner", "Black chair"));
    assert.ok(wb.matches(bank, "air conditioner", "Split AC unit"));
});

test("several words must all match", function () {
    assert.ok(wb.matches(bank, "foldable seat", "Folding chair"));
    assert.ok(!wb.matches(bank, "foldable seat", "Office chair"));
});

test("empty query and limit", function () {
    assert.deepStrictEqual(wb.searchCatalog(bank, "  ", catalog), []);
    assert.strictEqual(wb.searchCatalog(bank, "chair", catalog, 2).length, 2);
});

test("normalize matches the C# rules", function () {
    assert.strictEqual(wb.normalize("Teacher\u2019s  chair!"), "teachers chair");
    assert.strictEqual(wb.singular("benches"), "bench");
    assert.strictEqual(wb.singular("glass"), "glass");
    assert.strictEqual(wb.singular("ups"), "ups");
});

var failed = results.filter(function (r) { return !r.ok; });
results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " - " + r.error)); });
console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
process.exit(failed.length ? 1 : 0);
