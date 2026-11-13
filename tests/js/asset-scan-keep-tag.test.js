/* 2026-11-13 06:51 EAT (QA on e06dad6): Scan/Lookup keeps the looked-up code in the box, focused and fully selected, so
   the next scan replaces it. Run: node tests/js/asset-scan-keep-tag.test.js (also run by NUnit QaFindingsBatchTests).
   Fake DOM + fake fetch, no network, no printer. */
"use strict";
var assert = require("assert");
var path = require("path");
var fs = require("fs");
var vm = require("vm");
var repo = path.resolve(__dirname, "..", "..");
var file = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "asset-scan.js");
var source = fs.readFileSync(file, "utf8");

function makeElement(id) {
    var el = {
        id: id, value: "", textContent: "", innerHTML: "", className: "", listeners: {},
        selectionStart: 0, selectionEnd: 0, focused: false, classList: { add: function () {}, remove: function () {} },
        addEventListener: function (type, fn) { (el.listeners[type] = el.listeners[type] || []).push(fn); },
        dispatch: function (type, event) { (el.listeners[type] || []).forEach(function (fn) { fn(event); }); },
        focus: function () { el.focused = true; },
        select: function () { el.selectionStart = 0; el.selectionEnd = el.value.length; },
        querySelector: function () { return null; },
        scrollIntoView: function () {}
    };
    return el;
}

function setup(responder, options) {
    var input = makeElement("code");
    input.value = (options && options.initialValue) || "";
    var form = makeElement("form");
    var host = makeElement("host");
    var status = makeElement("status");
    var pending = [];
    var nav = { href: "/A1/AssetScan/Lookup" };
    var document = {
        querySelector: function (sel) {
            return { "#am-scan-form": form, "#code": input, "#am-scan-result-host": host, "#am-scan-status": status }[sel] || null;
        },
        querySelectorAll: function () { return []; },
        createElement: function () {
            var d = { _t: "" };
            Object.defineProperty(d, "textContent", { set: function (v) { d._t = String(v); }, get: function () { return d._t; } });
            Object.defineProperty(d, "innerHTML", { get: function () { return d._t.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;"); } });
            return d;
        }
    };
    var win = { location: nav, matchMedia: function () { return { matches: false }; } };
    var fetch = function (url) {
        return new Promise(function (resolve) {
            pending.push({ url: url, resolve: function () { resolve({ ok: true, json: function () { return Promise.resolve(responder(url)); } }); } });
        });
    };
    var sandbox = { window: win, document: document, fetch: fetch, URL: URL, encodeURIComponent: encodeURIComponent, console: console };
    vm.runInNewContext(source, sandbox);
    win.AmAssetScan.init(Object.assign({
        formSelector: "#am-scan-form", inputSelector: "#code", resultHostSelector: "#am-scan-result-host",
        statusSelector: "#am-scan-status", lookupJsonUrl: "/A1/AssetScan/LookupJson", fullResultsUrl: "/A1/AssetScan/Lookup",
        hasInitialResult: false, detailsFirst: true
    }, options || {}, { initialValue: undefined }));
    return { input: input, host: host, status: status, pending: pending, nav: nav };
}

// Keyboard wedge scanner: each character replaces a full selection, otherwise appends; then Enter.
function typeChar(input, ch) {
    if (input.selectionStart === 0 && input.selectionEnd === input.value.length && input.value.length > 0) {
        input.value = ch;
    } else {
        input.value += ch;
    }
    input.selectionStart = input.selectionEnd = input.value.length;
}
function scan(input, text) {
    for (var i = 0; i < text.length; i++) { typeChar(input, text[i]); }
    input.dispatch("keydown", { key: "Enter", preventDefault: function () {} });
}
function flush() { return new Promise(function (r) { setImmediate(r); }); }
async function answer(ctx, index) { ctx.pending[index].resolve(); await flush(); await flush(); }

var found = function (url) { return { Found: true, AssetTag: decodeURIComponent(url.split("code=")[1]), AssetName: "Foldable chair" }; };

var results = [];
async function test(name, fn) {
    try { await fn(); results.push({ name: name, ok: true }); } catch (e) { results.push({ name: name, ok: false, error: e && e.stack ? e.stack : String(e) }); }
}

(async function () {
    await test("found tag stays in the box, focused and fully selected; card + 'scan next code' shown", async function () {
        var ctx = setup(found);
        scan(ctx.input, "ENT-ART-023");
        await answer(ctx, 0);
        assert.strictEqual(ctx.input.value, "ENT-ART-023");
        assert.strictEqual(ctx.input.focused, true);
        assert.strictEqual(ctx.input.selectionStart, 0);
        assert.strictEqual(ctx.input.selectionEnd, "ENT-ART-023".length);
        assert.ok(/scan next code/.test(ctx.status.textContent), ctx.status.textContent);
        assert.ok(ctx.host.innerHTML.length > 0);
        assert.strictEqual(ctx.nav.href, "/A1/AssetScan/Lookup", "no navigation for an exact scan");
    });

    await test("a second scan replaces the selected text (no ENT-ART-023ENT-ART-024)", async function () {
        var ctx = setup(found);
        scan(ctx.input, "ENT-ART-023");
        await answer(ctx, 0);
        scan(ctx.input, "ENT-ART-024");
        assert.strictEqual(ctx.input.value, "ENT-ART-024");
        assert.ok(/code=ENT-ART-024$/.test(ctx.pending[1].url), ctx.pending[1].url);
        await answer(ctx, 1);
        assert.strictEqual(ctx.input.value, "ENT-ART-024");
        assert.strictEqual(ctx.input.selectionEnd, "ENT-ART-024".length);
    });

    await test("not found: the code stays selected and the status asks to scan again", async function () {
        var ctx = setup(function () { return { Found: false, Message: "No assets matched \"ZZ-NOPE-1\"." }; });
        scan(ctx.input, "ZZ-NOPE-1");
        await answer(ctx, 0);
        assert.strictEqual(ctx.input.value, "ZZ-NOPE-1");
        assert.strictEqual(ctx.input.selectionEnd, "ZZ-NOPE-1".length);
        assert.ok(/No match/.test(ctx.status.textContent), ctx.status.textContent);
    });

    await test("next scan started before the answer: its keystrokes are kept, the late answer is ignored", async function () {
        var ctx = setup(found);
        scan(ctx.input, "ENT-ART-023");
        ctx.input.select();                     // the user's selection from the previous round
        scan(ctx.input, "ENT-ART-025");          // second scan while the first lookup is still running
        await answer(ctx, 0);                    // late answer for ENT-ART-023
        assert.strictEqual(ctx.input.value, "ENT-ART-025", "first answer must not touch the box");
        await answer(ctx, 1);
        assert.strictEqual(ctx.input.value, "ENT-ART-025");
        assert.strictEqual(ctx.input.selectionEnd, "ENT-ART-025".length);
        assert.ok(/ENT-ART-025|Foldable/.test(ctx.host.innerHTML));
    });

    await test("box changed while waiting (typing, no Enter yet): focus kept, text not selected", async function () {
        var ctx = setup(found);
        scan(ctx.input, "ENT-ART-023");
        ctx.input.value = "ENT-A"; ctx.input.selectionStart = ctx.input.selectionEnd = 5;
        await answer(ctx, 0);
        assert.strictEqual(ctx.input.value, "ENT-A");
        assert.strictEqual(ctx.input.selectionStart, 5, "typing is not selected/overwritten");
    });

    await test("a word search ('chair') still opens the full results page", async function () {
        var ctx = setup(function () { return { Found: false, SearchResults: { TotalCount: 25, Assets: [{ AssetTag: "5LPM6K4H22", AssetName: "Foldable chair" }] } }; });
        scan(ctx.input, "chair");
        await answer(ctx, 0);
        assert.strictEqual(ctx.nav.href, "/A1/AssetScan/Lookup?q=chair");
    });

    await test("page opened with a found code (QR / promoted result): the code stays and is selected", async function () {
        var ctx = setup(found, { hasInitialResult: true, initialValue: "ENT-ART-023" });
        assert.strictEqual(ctx.input.value, "ENT-ART-023");
        assert.strictEqual(ctx.input.focused, true);
        assert.strictEqual(ctx.input.selectionEnd, "ENT-ART-023".length);
    });

    await test("the scan script still never clears the box", function () {
        assert.ok(source.indexOf("input.value = \"\"") < 0 && source.indexOf("input.value = ''") < 0);
        assert.ok(source.indexOf("9100") < 0 && source.indexOf("BrowserPrint") < 0, "no printer access");
    });

    var failed = results.filter(function (r) { return !r.ok; });
    results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error)); });
    console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
    process.exitCode = failed.length ? 1 : 0;
})();
