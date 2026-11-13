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


// 2026-11-13 07:05 EAT (QA keep-tag): fake DOM + timers. A scan (keys then Enter inside the 300 ms pause) must not open
// the list afterwards, and focusing the box again must not bring back an older list.
function fakeEl(tag) {
    var el = { tagName: tag, children: [], attrs: {}, listeners: {}, parentElement: null, value: "", textContent: "",
        classList: { set: {}, add: function (c) { this.set[c] = 1; }, remove: function (c) { delete this.set[c]; }, contains: function (c) { return !!this.set[c]; } },
        getAttribute: function (n) { return Object.prototype.hasOwnProperty.call(this.attrs, n) ? this.attrs[n] : null; },
        setAttribute: function (n, v) { this.attrs[n] = String(v); },
        addEventListener: function (n, fn) { (this.listeners[n] = this.listeners[n] || []).push(fn); },
        fire: function (n, ev) { (this.listeners[n] || []).forEach(function (fn) { fn(ev || {}); }); },
        appendChild: function (c) { c.parentElement = this; this.children.push(c); return c; },
        removeChild: function (c) { this.children.splice(this.children.indexOf(c), 1); return c; },
        contains: function (x) { while (x) { if (x === this) { return true; } x = x.parentElement; } return false; } };
    Object.defineProperty(el, "firstChild", { get: function () { return el.children[0] || null; } });
    Object.defineProperty(el, "className", { get: function () { return Object.keys(el.classList.set).join(" "); }, set: function (v) { el.classList.set = {}; String(v).split(/\s+/).filter(Boolean).forEach(function (c) { el.classList.set[c] = 1; }); } });
    return el;
}
function harness() {
    var doc = fakeEl("#document"); doc.createElement = fakeEl;
    var form = fakeEl("form"), host = fakeEl("div"), input = fakeEl("input");
    form.appendChild(host); host.appendChild(input); input.ownerDocument = doc; input.form = form;
    input.setAttribute("data-am-asset-suggest", "/A1/Search/Suggest");
    var timers = [], pending = [];
    var saved = { setTimeout: global.setTimeout, clearTimeout: global.clearTimeout, fetch: global.fetch };
    global.setTimeout = function (fn) { timers.push(fn); return timers.length; };
    global.clearTimeout = function (id) { timers[id - 1] = null; };
    global.fetch = function (url) { return new Promise(function (resolve) { pending.push({ url: url, resolve: resolve }); }); };
    suggest.bind(input);
    var menu = host.children[1];
    return {
        input: input, menu: menu, form: form, pending: pending,
        type: function (text) { input.value = text; input.fire("input"); },
        runTimers: function () { var list = timers; timers = []; list.forEach(function (fn) { if (fn) { fn(); } }); },
        answer: function (i, items) { pending[i].resolve({ ok: true, json: function () { return { items: items, total: items.length }; } }); },
        open: function () { return !menu.classList.contains("d-none"); },
        restore: function () { global.setTimeout = saved.setTimeout; global.clearTimeout = saved.clearTimeout; global.fetch = saved.fetch; }
    };
}
var asyncTests = [];
function testAsync(name, fn) { asyncTests.push({ name: name, fn: fn }); }
function flush() { return new Promise(function (r) { saved0.setImmediate(r); }); }
var saved0 = { setImmediate: setImmediate };
var item = [{ tag: "ENT-ART-023", name: "Foldable chair", department: "Art room", url: "/A1/Assets/Details/1" }];

testAsync("typing still shows suggestions after the pause", async function () {
    var h = harness();
    try {
        h.type("ENT-ART"); h.runTimers(); assert.strictEqual(h.pending.length, 1);
        h.answer(0, item); await flush(); await flush();
        assert.ok(h.open(), "list opens"); assert.strictEqual(h.menu.children.length, 1);
    } finally { h.restore(); }
});

testAsync("scan (keys then Enter inside the pause) never opens the list afterwards", async function () {
    var h = harness();
    try {
        h.type("ENT-ART-023"); h.input.fire("keydown", { key: "Enter" });
        h.runTimers(); await flush(); await flush();
        assert.strictEqual(h.pending.length, 0, "waiting request cancelled before it is sent");
        assert.ok(!h.open(), "list stays closed");
    } finally { h.restore(); }
});

testAsync("an answer already on its way when Enter is pressed is ignored, and focus does not bring back an old list", async function () {
    var h = harness();
    try {
        h.type("ENT-ART"); h.runTimers(); h.answer(0, item); await flush(); await flush(); assert.ok(h.open());
        h.type("ENT-ART-023"); h.runTimers(); assert.strictEqual(h.pending.length, 2);
        h.input.fire("keydown", { key: "Enter" }); assert.ok(!h.open(), "Enter closes the list");
        h.answer(1, item); await flush(); await flush();
        assert.ok(!h.open(), "late answer ignored");
        h.input.fire("focus"); assert.ok(!h.open(), "focus shows no stale list"); assert.strictEqual(h.menu.children.length, 0);
    } finally { h.restore(); }
});

testAsync("clicking Look up (form submit) also cancels a waiting request", async function () {
    var h = harness();
    try {
        h.type("5LPM6K4H22"); h.form.fire("submit", {}); h.runTimers(); await flush();
        assert.strictEqual(h.pending.length, 0); assert.ok(!h.open());
    } finally { h.restore(); }
});

(async function () {
for (var k = 0; k < asyncTests.length; k++) {
    try { await asyncTests[k].fn(); results.push({ name: asyncTests[k].name, ok: true }); }
    catch (e) { results.push({ name: asyncTests[k].name, ok: false, error: e && e.stack ? e.stack : String(e) }); }
}
var failed = results.filter(function (r) { return !r.ok; });
results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error)); });
console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
process.exitCode = failed.length ? 1 : 0;
})();
