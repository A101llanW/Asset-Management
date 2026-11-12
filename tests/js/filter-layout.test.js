/* 2026-11-12 15:28 EAT (Allan): node tests for the shared filter layout (filter-layout.js: More filters count badge /
   auto-open) and the Check printer status pill (label-printer-check.js pill / renderPill). No network.
   Run: node tests/js/filter-layout.test.js (also run by NUnit LabelPrintLayoutTests). */
"use strict";
var assert = require("assert");
var path = require("path");
var fs = require("fs");
var repo = path.resolve(__dirname, "..", "..");
var app = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app");
var layout = require(path.join(app, "filter-layout.js"));
var check = require(path.join(app, "label-printer-check.js"));

var results = [];
function test(name, fn) {
    try { fn(); results.push({ name: name, ok: true }); } catch (e) { results.push({ name: name, ok: false, error: e && e.stack ? e.stack : String(e) }); }
}

test("More filters: nothing set = 0 (defaults do not count)", function () {
    assert.strictEqual(layout.countActive([
        { value: "", defaultValue: "" },
        { value: "created|desc", defaultValue: "created|desc" },
        { value: "50", defaultValue: "50" },
        { checkbox: true, checked: false }
    ]), 0);
    assert.strictEqual(layout.badgeText(0), "");
});

test("More filters: each set field counts; From + To count once", function () {
    assert.strictEqual(layout.countActive([
        { value: "12", defaultValue: "" },
        { value: "InStore", defaultValue: "" },
        { value: "tag|asc", defaultValue: "created|desc" },
        { value: "2026-11-01", defaultValue: "", group: "date" },
        { value: "2026-11-12", defaultValue: "", group: "date" },
        { value: "20", defaultValue: "50" },
        { checkbox: true, checked: true }
    ]), 6);
    assert.strictEqual(layout.badgeText(3), "3");
});

test("More filters: a PO from the URL (rendered selected) counts, so the section opens", function () {
    assert.strictEqual(layout.countActive([{ value: "7", defaultValue: "" }, { value: "100", defaultValue: "100" }]), 1);
});

test("status pill: green Connected / red Not found / amber Offline / grey Not set up", function () {
    var connected = check.pill(check.classify([{ name: "ZD421", connection: "usb" }], ""));
    assert.deepStrictEqual([connected.tone, connected.text, connected.detail], ["ok", "Connected", "ZD421"]);
    var notFound = check.pill(check.classify([{ name: "Other" }], "ZD421"));
    assert.deepStrictEqual([notFound.tone, notFound.text, notFound.detail], ["bad", "Not found", "ZD421 not listed"]);
    var offline = check.pill(check.classify(null, "", "timed out"));
    assert.deepStrictEqual([offline.tone, offline.text], ["warn", "Offline"]);
    assert.ok(offline.title.indexOf("did not answer") >= 0, "the long message is the tooltip");
    assert.strictEqual(check.pill({ state: "NotConfigured", message: "x" }).text, "Not set up");
    assert.strictEqual(check.pill(null, true).text, "Checking...");
    [connected, notFound, offline].forEach(function (p) { assert.ok(p.detail.length <= 40, "short detail: " + p.detail); });
});

test("status pill: rendered as text (never HTML from the result)", function () {
    var created = [];
    function el(tag) {
        var node = { tag: tag, children: [], attrs: {}, className: "", textContent: "", ownerDocument: doc,
            appendChild: function (c) { this.children.push(c); return c; },
            removeChild: function (c) { this.children.splice(this.children.indexOf(c), 1); },
            setAttribute: function (k, v) { this.attrs[k] = String(v); } };
        Object.defineProperty(node, "firstChild", { get: function () { return this.children[0] || null; } });
        created.push(node);
        return node;
    }
    var doc = { createElement: el, createTextNode: function (t) { return { text: t }; } };
    var node = el("span");
    node.appendChild({ text: "old" });
    var view = check.renderPill(node, check.classify(null, "", "<img src=x>"));
    assert.strictEqual(view.tone, "warn");
    assert.strictEqual(node.children.length, 2);
    assert.ok(node.children[0].className.indexOf("am-printer-pill--warn") >= 0);
    assert.strictEqual(node.attrs["data-am-printer-check-state"], "Offline");
    assert.ok(node.attrs.title.indexOf("<img src=x>") >= 0, "message kept as plain tooltip text");
    var src = fs.readFileSync(path.join(app, "label-printer-check.js"), "utf8");
    assert.ok(src.indexOf("innerHTML") < 0, "no innerHTML");
});

test("layout script is display only (no network, no posts)", function () {
    var src = fs.readFileSync(path.join(app, "filter-layout.js"), "utf8");
    ["fetch(", "XMLHttpRequest", ".submit(", "9100", "innerHTML"].forEach(function (bad) {
        assert.ok(src.indexOf(bad) < 0, "must not contain " + bad);
    });
});

var failed = results.filter(function (r) { return !r.ok; });
results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error)); });
console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
process.exitCode = failed.length ? 1 : 0;
