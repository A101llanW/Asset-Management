/* 2026-11-12: node tests for Bulk Label Print type-ahead cascade and Check printer.
   Run: node tests/js/label-print-typeahead.test.js   (no packages needed; run by NUnit LabelPrintJsTests too)
   NO PRINTER IS USED: Check printer is given a fake Browser Print (fake status provider) and, for the vendored SDK test,
   a fake XMLHttpRequest. Every device send/read and every fetch is counted and must stay at zero. */
"use strict";

var assert = require("assert");
var fs = require("fs");
var path = require("path");
var vm = require("vm");

var repo = path.resolve(__dirname, "..", "..");
var appDir = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app");
var vendorDir = path.join(repo, "src", "AssetManagement.Web", "Scripts", "vendor");

var cascade = require(path.join(appDir, "classification-cascade.js"));
var printerCheck = require(path.join(appDir, "label-printer-check.js"));

var results = [];
var pending = [];

function test(name, fn) {
    pending.push({ name: name, fn: fn });
}

// ---------- cascade ----------

var ICT = { Id: 1, Name: "ICT" };
var FURN = { Id: 2, Name: "Furniture" };
var LAPTOP = { Id: 10, Name: "Laptop", CategoryId: 1, CategoryName: "ICT" };
var DESK = { Id: 20, Name: "Desk", CategoryId: 2, CategoryName: "Furniture" };
var DELL = { Id: 100, Name: "Dell 5420", TypeId: 10, TypeName: "Laptop", CategoryId: 1, CategoryName: "ICT" };

test("category limits type and sub-type suggestions", function () {
    var s = cascade.createState();
    cascade.selectCategory(s, ICT);
    assert.deepStrictEqual(cascade.suggestParams(s, "category"), {});
    assert.deepStrictEqual(cascade.suggestParams(s, "type"), { categoryId: "1" });
    assert.deepStrictEqual(cascade.suggestParams(s, "subType"), { categoryId: "1" });
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: "1", assetTypeId: null, assetSubTypeId: null });
});

test("type fills its category and limits sub-types", function () {
    var s = cascade.createState();
    cascade.selectType(s, LAPTOP);
    assert.strictEqual(s.category.id, "1");
    assert.strictEqual(s.category.name, "ICT");
    assert.deepStrictEqual(cascade.suggestParams(s, "subType"), { categoryId: "1", assetTypeId: "10" });
});

test("sub-type fills its type and category", function () {
    var s = cascade.createState();
    cascade.selectSubType(s, DELL);
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: "1", assetTypeId: "10", assetSubTypeId: "100" });
    assert.strictEqual(s.type.name, "Laptop");
    assert.strictEqual(s.category.name, "ICT");
});

test("clearing a parent resets its children", function () {
    var s = cascade.createState();
    cascade.selectSubType(s, DELL);
    cascade.clear(s, "type");
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: "1", assetTypeId: null, assetSubTypeId: null });
    cascade.selectSubType(s, DELL);
    cascade.clear(s, "category");
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: null, assetTypeId: null, assetSubTypeId: null });
    cascade.selectSubType(s, DELL);
    cascade.clear(s, "subType");
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: "1", assetTypeId: "10", assetSubTypeId: null });
});

test("picking another category drops a type and sub-type from the old one; same category keeps them", function () {
    var s = cascade.createState();
    cascade.selectSubType(s, DELL);
    cascade.selectCategory(s, ICT);
    assert.strictEqual(s.subType.id, "100", "same category keeps children");
    cascade.selectCategory(s, FURN);
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: "2", assetTypeId: null, assetSubTypeId: null });
});

test("picking another type drops the old sub-type and moves the category", function () {
    var s = cascade.createState();
    cascade.selectSubType(s, DELL);
    cascade.selectType(s, DESK);
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: "2", assetTypeId: "20", assetSubTypeId: null });
});

test("camelCase JSON items work too", function () {
    var s = cascade.createState();
    cascade.selectSubType(s, { id: 5, name: "X", typeId: 6, typeName: "T", categoryId: 7, categoryName: "C" });
    assert.deepStrictEqual(cascade.filterParams(s), { categoryId: "7", assetTypeId: "6", assetSubTypeId: "5" });
});

// ---------- Check printer with a fake status provider ----------

function makeTrap() {
    var trap = { sends: 0, reads: 0, fetches: 0, xhrs: 0, listCalls: 0 };
    trap.device = function (name, connection) {
        return {
            name: name,
            connection: connection || "usb",
            send: function () { trap.sends++; throw new Error("send must never be called by Check printer"); },
            sendUrl: function () { trap.sends++; throw new Error("sendUrl must never be called by Check printer"); },
            sendThenRead: function () { trap.sends++; throw new Error("sendThenRead must never be called by Check printer"); },
            read: function () { trap.reads++; throw new Error("read must never be called by Check printer"); }
        };
    };
    return trap;
}

function installNetworkTraps(trap) {
    var savedFetch = global.fetch;
    var savedXhr = global.XMLHttpRequest;
    global.fetch = function () { trap.fetches++; return Promise.reject(new Error("fetch must not be called")); };
    global.XMLHttpRequest = function () { trap.xhrs++; throw new Error("XMLHttpRequest must not be called"); };
    return function restore() {
        global.fetch = savedFetch;
        global.XMLHttpRequest = savedXhr;
    };
}

function fakeBrowserPrint(trap, behaviour) {
    return {
        getLocalDevices: function (success, error, type) {
            trap.listCalls++;
            assert.strictEqual(type, "printer");
            behaviour(success, error);
        }
    };
}

function assertNothingSent(trap) {
    assert.strictEqual(trap.sends, 0, "no ZPL / command / job may be sent");
    assert.strictEqual(trap.reads, 0, "no printer read");
    assert.strictEqual(trap.fetches, 0, "no fetch (no server print or log call)");
    assert.strictEqual(trap.xhrs, 0, "no XHR");
}

test("Connected when Browser Print lists the configured ZD421 - and nothing is sent", function () {
    var trap = makeTrap();
    var restore = installNetworkTraps(trap);
    var bp = fakeBrowserPrint(trap, function (ok) { ok([trap.device("ZDesigner ZD421-203dpi ZPL", "usb")]); });
    return printerCheck.check({ browserPrint: bp, deviceName: "ZD421" }).then(function (r) {
        restore();
        assert.strictEqual(r.state, "Connected");
        assert.ok(/ZD421/.test(r.printerName));
        assert.strictEqual(trap.listCalls, 1);
        assertNothingSent(trap);
    }, function (e) { restore(); throw e; });
});

test("Not found when the list is empty or lacks the configured printer", function () {
    var trap = makeTrap();
    var restore = installNetworkTraps(trap);
    var empty = fakeBrowserPrint(trap, function (ok) { ok([]); });
    var other = fakeBrowserPrint(trap, function (ok) { ok({ printer: [trap.device("GK420d")] }); });
    return printerCheck.check({ browserPrint: empty, deviceName: "ZD421" }).then(function (r1) {
        assert.strictEqual(r1.state, "NotFound");
        return printerCheck.check({ browserPrint: other, deviceName: "ZD421" });
    }).then(function (r2) {
        restore();
        assert.strictEqual(r2.state, "NotFound");
        assert.ok(/GK420d/.test(r2.message));
        assertNothingSent(trap);
    }, function (e) { restore(); throw e; });
});

test("Offline when Browser Print errors, times out or the SDK is missing", function () {
    var trap = makeTrap();
    var restore = installNetworkTraps(trap);
    var failing = fakeBrowserPrint(trap, function (ok, err) { err("connection refused"); });
    var silent = fakeBrowserPrint(trap, function () { /* never answers */ });
    return printerCheck.check({ browserPrint: failing, deviceName: "ZD421" }).then(function (r1) {
        assert.strictEqual(r1.state, "Offline");
        return printerCheck.check({ browserPrint: silent, deviceName: "ZD421", timeoutMs: 30 });
    }).then(function (r2) {
        assert.strictEqual(r2.state, "Offline");
        return printerCheck.check({ loadBrowserPrint: function () { return Promise.reject(new Error("blocked")); } });
    }).then(function (r3) {
        restore();
        assert.strictEqual(r3.state, "Offline");
        assertNothingSent(trap);
    }, function (e) { restore(); throw e; });
});

test("No device name: any listed printer counts as Connected", function () {
    var trap = makeTrap();
    var bp = fakeBrowserPrint(trap, function (ok) { ok([trap.device("ZD421")]); });
    return printerCheck.check({ browserPrint: bp, deviceName: "" }).then(function (r) {
        assert.strictEqual(r.state, "Connected");
        assertNothingSent(trap);
    });
});

// ---------- Real vendored Zebra SDK against a fake XMLHttpRequest: exactly one GET /available ----------

test("vendored BrowserPrint SDK: Check printer makes exactly one GET http://127.0.0.1:9100/available and no write/read", function () {
    var requests = [];
    function FakeXhr() {
        this.withCredentials = false;
        this.readyState = 0;
        this.status = 0;
    }
    FakeXhr.DONE = 4;
    FakeXhr.prototype.open = function (method, url) { this.method = method; this.url = url; };
    FakeXhr.prototype.send = function (body) {
        var self = this;
        requests.push({ method: self.method, url: self.url, body: body });
        setTimeout(function () {
            self.readyState = 4;
            self.status = 200;
            self.responseText = JSON.stringify({ printer: [{ name: "ZDesigner ZD421-203dpi ZPL", connection: "usb", deviceType: "printer", uid: "u1", provider: "com.zebra.ds.webdriver.desktop.provider.DefaultDeviceProvider", manufacturer: "Zebra Technologies" }] });
            self.onreadystatechange();
        }, 0);
    };
    var sandbox = {
        XMLHttpRequest: FakeXhr,
        navigator: { userAgent: "Mozilla/5.0 Edg/130" },
        location: { protocol: "http:" },
        console: console,
        JSON: JSON,
        setTimeout: setTimeout
    };
    sandbox.window = sandbox;
    vm.createContext(sandbox);
    var sdk = fs.readFileSync(path.join(vendorDir, "BrowserPrint-2.0.0.75.min.js"), "utf8");
    vm.runInContext(sdk + "\nthis.BrowserPrint = BrowserPrint;", sandbox);
    assert.ok(sandbox.BrowserPrint && typeof sandbox.BrowserPrint.getLocalDevices === "function");

    return printerCheck.check({ browserPrint: sandbox.BrowserPrint, deviceName: "ZD421" }).then(function (r) {
        assert.strictEqual(r.state, "Connected");
        assert.strictEqual(requests.length, 1, "exactly one request");
        assert.strictEqual(requests[0].method, "GET");
        assert.strictEqual(requests[0].url, "http://127.0.0.1:9100/available");
        assert.ok(requests[0].body === undefined || requests[0].body === null, "GET has no body (no ZPL)");
        requests.forEach(function (q) {
            assert.ok(!/\/(write|read)$/.test(q.url), "no /write or /read call");
        });
    });
});

// ---------- runner ----------

(function run(index) {
    if (index >= pending.length) {
        var failed = results.filter(function (r) { return !r.ok; });
        results.forEach(function (r) { console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error)); });
        console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
        process.exitCode = failed.length ? 1 : 0;
        return;
    }
    var t = pending[index];
    Promise.resolve()
        .then(t.fn)
        .then(function () { results.push({ name: t.name, ok: true }); },
              function (e) { results.push({ name: t.name, ok: false, error: e && e.stack ? e.stack : String(e) }); })
        .then(function () { run(index + 1); });
})(0);
