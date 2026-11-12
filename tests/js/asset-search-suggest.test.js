/* 2026-11-12 14:12 EAT (Allan): node tests for asset-search-suggest.js (live header / Lookup asset suggestions).
   Run: node tests/js/asset-search-suggest.test.js (also run by NUnit AssetTagSearchTests). Pure logic, no network. */
"use strict";
var assert = require("assert");
var path = require("path");
var fs = require("fs");
var repo = path.resolve(__dirname, "..", "..");
var file = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "asset-search-suggest.js");
var suggest = require(file);

var results = [];
function test(name, fn) {
    try { fn(); results.push({ name: name, ok: true }); } catch (e) { results.push({ name: name, ok: false, error: e && e.stack ? e.stack : String(e) }); }
}

test("searches from 2 characters, after a 300 ms pause", function () {
    assert.strictEqual(suggest.shouldSearch(""), false);
    assert.strictEqual(suggest.shouldSearch(" a "), false);
    assert.strictEqual(suggest.shouldSearch("ac"), true);
    assert.strictEqual(suggest.DEBOUNCE_MS, 300);
});

test("hyphen-less and hyphenated tags are sent as typed (the server ignores hyphens)", function () {
    assert.strictEqual(suggest.buildUrl("/A1/Search/Suggest", " ACADEMEXAMINAT154 "), "/A1/Search/Suggest?q=ACADEMEXAMINAT154");
    assert.strictEqual(suggest.buildUrl("/A1/Search/Suggest?x=1", "ACADEM-EXAMINAT-154"), "/A1/Search/Suggest?x=1&q=ACADEM-EXAMINAT-154");
    assert.strictEqual(suggest.buildUrl("/s", "a&b"), "/s?q=a%26b");
});

test("read only: GET fetch, no printer, no form posts", function () {
    var src = fs.readFileSync(file, "utf8");
    ["9100", "BrowserPrint", "method: \"POST\"", ".submit(", "XMLHttpRequest()"].forEach(function (bad) {
        assert.ok(src.indexOf(bad) < 0, "must not contain " + bad);
    });
    assert.ok(src.indexOf("textContent") >= 0 && src.indexOf("innerHTML") < 0, "results are written as text, never HTML");
});

var failed = results.filter(function (r) { return !r.ok; });
results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error)); });
console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
process.exitCode = failed.length ? 1 : 0;
