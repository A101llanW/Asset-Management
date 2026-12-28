/* HelpBot client: XSS, SSE batching, DOM cap, confirm lock, fallback (T21-T26). */
"use strict";

var assert = require("assert");
var path = require("path");
var fs = require("fs");

var repo = path.resolve(__dirname, "..", "..");
var runtimePath = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "help-bot-runtime.js");
var bootPath = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "help-bot-boot.js");
var guidePath = path.join(repo, "src", "AssetManagement.Web", "Scripts", "app", "help-bot.js");

var runtime = require(runtimePath);
var guideMod = require(guidePath);
var bootSource = fs.readFileSync(bootPath, "utf8");
var runtimeSource = fs.readFileSync(runtimePath, "utf8");
var guideSource = fs.readFileSync(guidePath, "utf8");

var results = [];

function test(name, fn) {
    try {
        fn();
        results.push({ name: name, ok: true });
    } catch (e) {
        results.push({ name: name, ok: false, error: e && e.message });
    }
}

function fakeDocument() {
    var nodes = [];
    function el(tag) {
        return {
            tagName: tag.toUpperCase(),
            className: "",
            textContent: "",
            childNodes: [],
            attributes: {},
            parentNode: null,
            setAttribute: function (k, v) {
                this.attributes[k] = v;
            },
            getAttribute: function (k) {
                return this.attributes[k];
            },
            appendChild: function (child) {
                child.parentNode = this;
                this.childNodes.push(child);
                return child;
            },
            removeChild: function (child) {
                var i = this.childNodes.indexOf(child);
                if (i >= 0) {
                    this.childNodes.splice(i, 1);
                }
            },
            querySelector: function () {
                return null;
            },
            querySelectorAll: function (sel) {
                if (sel === "article.am-helpbot-message") {
                    return this.childNodes.filter(function (n) {
                        return n.tagName === "ARTICLE" && n.className.indexOf("am-helpbot-message") >= 0;
                    });
                }
                return [];
            },
            insertBefore: function (child, ref) {
                child.parentNode = this;
                var idx = ref ? this.childNodes.indexOf(ref) : 0;
                this.childNodes.splice(idx, 0, child);
            },
            firstChild: null,
            addEventListener: function () { }
        };
    }
    return {
        createElement: function (tag) {
            var node = el(tag);
            nodes.push(node);
            return node;
        },
        allNodes: nodes
    };
}

test("T21: tool summary XSS is text only", function () {
    var doc = fakeDocument();
    var prev = global.document;
    global.document = doc;
    var parent = doc.createElement("div");
    var payload = "<img src=x onerror=alert(1)>";
    try {
        runtime.renderTextBlock(parent, payload);
    } finally {
        global.document = prev;
    }
    assert.strictEqual(parent.childNodes[0].textContent, payload);
    assert.ok(doc.allNodes.every(function (n) {
        return n.tagName !== "IMG";
    }));
});

test("T22: model delta XSS is text only", function () {
    var doc = fakeDocument();
    var prev = global.document;
    global.document = doc;
    var parent = doc.createElement("article");
    var payload = "<script>alert(1)</script>";
    try {
        runtime.renderTextBlock(parent, payload);
    } finally {
        global.document = prev;
    }
    assert.strictEqual(parent.childNodes[0].textContent, payload);
    assert.ok(!doc.allNodes.some(function (n) {
        return n.tagName === "SCRIPT";
    }));
});

test("T23: javascript and data URLs rejected", function () {
    assert.strictEqual(runtime.isSafeStaticHref("javascript:alert(1)"), false);
    assert.strictEqual(runtime.isSafeStaticHref("data:text/html,evil"), false);
    assert.strictEqual(runtime.isSafeStaticHref("//evil.example/path"), false);
    assert.strictEqual(runtime.isSafeStaticHref("/nanosoft/A46138179/Assets"), true);
});

test("T23c: backslash and slash-backslash path bypasses rejected", function () {
    assert.strictEqual(runtime.isSafeStaticHref("/\\evil.com"), false);
    assert.strictEqual(runtime.isSafeStaticHref("/\\/evil.com"), false);
    assert.strictEqual(runtime.isSafeStaticHref("/Assets\t/evil"), false);
    assert.strictEqual(runtime.isSafeStaticHref("/Assets\n/evil"), false);
});

test("T23b: renderStaticActions skips unsafe href", function () {
    var doc = fakeDocument();
    var parent = doc.createElement("div");
    var g = global;
    var prev = global.document;
    global.document = doc;
    try {
        runtime.renderStaticActions(parent, [
            { label: "Bad", url: "javascript:alert(1)" },
            { label: "Good", url: "/Assets" }
        ], runtime.isSafeStaticHref);
        assert.strictEqual(parent.childNodes.length, 1);
        assert.strictEqual(parent.childNodes[0].childNodes.length, 1);
        assert.strictEqual(parent.childNodes[0].childNodes[0].textContent, "Good");
    } finally {
        global.document = prev;
    }
});

test("T24: confirm token not written to DOM", function () {
    var doc = fakeDocument();
    var parent = doc.createElement("article");
    var prev = global.document;
    global.document = doc;
    try {
        runtime.renderConfirmCard(parent, {
            title: "Return asset?",
            lines: ["Asset AST-1"]
        }, {
            onConfirm: function () { },
            onCancel: function () { }
        }, runtime.createConfirmLock());
        var leaked = false;
        for (var ni = 0; ni < doc.allNodes.length; ni++) {
            var tc = doc.allNodes[ni].textContent || "";
            var ah = doc.allNodes[ni].attributes || {};
            if (tc.indexOf("tok_live_abc") >= 0 || ah["data-token"] || ah["data-plan-id"]) {
                leaked = true;
            }
        }
        assert.strictEqual(leaked, false);
    } finally {
        global.document = prev;
    }
});

test("T24b: SSE parser ignores tool_calls payload fields for render", function () {
    var chunk = "event: tool_result\ndata: {\"summary\":\"ok\",\"tool_calls\":[{\"x\":1}],\"PayloadJson\":\"secret\",\"TokenHash\":\"hh\"}\n\n";
    var parsed = runtime.parseSseChunk("", chunk);
    assert.strictEqual(parsed.events.length, 1);
    assert.strictEqual(parsed.events[0].data.summary, "ok");
});

test("delta batcher coalesces until rAF", function () {
    var flushCount = 0;
    var text = "";
    var pending;
    var batcher = runtime.createDeltaBatcher({
        schedule: function (fn) {
            pending = fn;
        },
        flush: function (chunk) {
            flushCount++;
            text += chunk;
        }
    });
    for (var i = 0; i < 40; i++) {
        batcher.push("a");
    }
    assert.strictEqual(flushCount, 0);
    assert.ok(pending);
    pending();
    assert.strictEqual(flushCount, 1);
    assert.strictEqual(text.length, 40);
});

test("delta batcher flushes at byte cap", function () {
    var flushCount = 0;
    var batcher = runtime.createDeltaBatcher({
        maxBytes: 10,
        schedule: function () { },
        flush: function () {
            flushCount++;
        }
    });
    batcher.push("01234567890extra");
    assert.strictEqual(flushCount, 1);
});

test("DOM cap trims old articles", function () {
    var doc = fakeDocument();
    var prev = global.document;
    global.document = doc;
    var container = doc.createElement("div");
    var cap = runtime.createMessageWindow({ container: container, maxArticles: 24, keep: 20 });
    var i;
    for (i = 0; i < 30; i++) {
        var article = doc.createElement("article");
        article.className = "am-helpbot-message am-helpbot-message-bot";
        container.appendChild(article);
    }
    cap.trim();
    try {
        assert.ok(cap.count() <= 24);
        assert.ok(container.childNodes.some(function (n) {
            return n.getAttribute && n.getAttribute("data-am-helpbot-sentinel") === "1";
        }));
    } finally {
        global.document = prev;
    }
});

test("confirm lock prevents double tap", function () {
    var lock = runtime.createConfirmLock();
    assert.strictEqual(lock.tryLock(), true);
    assert.strictEqual(lock.tryLock(), false);
    lock.unlock();
    assert.strictEqual(lock.tryLock(), true);
});

test("T25: looksLikeLiveLookup detects inventory questions", function () {
    assert.strictEqual(runtime.looksLikeLiveLookup("where is asset AST-1"), true);
    assert.strictEqual(runtime.looksLikeLiveLookup("how do I assign an asset"), false);
});

test("create intent routes to live assistant", function () {
    assert.strictEqual(runtime.looksLikeLiveLookup("create 2 rooms"), true);
    assert.strictEqual(runtime.looksLikeLiveLookup("add asset in IT"), true);
    assert.strictEqual(runtime.looksLikeLiveLookup("register laptop"), true);
    assert.strictEqual(runtime.looksLikeLiveLookup("assign AST-12 to Mike"), true);
    assert.strictEqual(runtime.looksLikeLiveLookup("transfer asset to finance"), true);
    assert.strictEqual(runtime.looksLikeLiveLookup("how do I create an asset"), false);
});

test("SSE parser handles CRLF delimiters", function () {
    var chunk = "event: delta\r\ndata: {\"text\":\"x\"}\r\n\r\nevent: delta\r\ndata: {\"text\":\"y\"}\r\n\r\n";
    var parsed = runtime.parseSseChunk("", chunk);
    assert.strictEqual(parsed.events.length, 2);
    assert.strictEqual(parsed.events[0].data.text, "x");
});

test("SSE flush parses trailing event without blank line", function () {
    var tail = runtime.parseSseChunk("event: done\ndata: {\"ok\":true}", "\n\n");
    assert.strictEqual(tail.events.length, 1);
    assert.strictEqual(tail.events[0].event, "done");
    assert.strictEqual(tail.events[0].data.ok, true);
});

test("Stop abort does not classify as offline failure", function () {
    assert.strictEqual(runtime.isStreamStopped({ name: "AbortError" }, false), true);
    assert.strictEqual(runtime.isStreamStopped(null, true), true);
    assert.strictEqual(runtime.isStreamStopped(new Error("network"), false), false);
});

test("T26: turn controller swaps active turn", function () {
    var prevSt = global.setTimeout;
    var prevCt = global.clearTimeout;
    global.setTimeout = function () {
        return 0;
    };
    global.clearTimeout = function () { };
    try {
        var ctrl = guideMod.createTurnController({ onTimeout: function () { } });
        var t1 = ctrl.begin();
        var t2 = ctrl.begin();
        assert.notStrictEqual(t1, t2);
        assert.ok(ctrl.getActive() === t2);
    } finally {
        global.setTimeout = prevSt;
        global.clearTimeout = prevCt;
    }
});

test("clarify chip uses textContent for XSS label", function () {
    var doc = fakeDocument();
    var parent = doc.createElement("div");
    var prev = global.document;
    global.document = doc;
    try {
        runtime.renderClarifyChips(parent, [{ label: "<b>x</b>" }], function () { });
        var btn = parent.childNodes[0].childNodes[0];
        assert.strictEqual(btn.textContent, "<b>x</b>");
        assert.ok(btn.className.indexOf("am-helpbot-chip") >= 0);
    } finally {
        global.document = prev;
    }
});

test("guide filters unsafe static URLs", function () {
    var fakeRoot = {
        getAttribute: function () {
            return "/ok";
        }
    };
    var guide = guideMod.createGuide(fakeRoot);
    var res = guide.getProcessResponse("");
    assert.ok(res.actions.every(function (a) {
        return runtime.isSafeStaticHref(a.url);
    }));
});

test("source scan: no banned patterns in HelpBot scripts", function () {
    var combined = bootSource + runtimeSource + guideSource;
    var banned = ["innerHTML", "insertAdjacentHTML", "9100", "9101", "9102", "BrowserPrint", "window.print", "data-plan-id", "data-token"];
    for (var i = 0; i < banned.length; i++) {
        assert.ok(combined.indexOf(banned[i]) < 0, "found " + banned[i]);
    }
});

test("boot loader does not reference stream POST", function () {
    assert.ok(bootSource.indexOf("Assistant/Stream") < 0);
    assert.ok(bootSource.indexOf("help-bot-runtime") >= 0 || bootSource.indexOf("data-runtime-src") >= 0);
});

var failed = results.filter(function (r) {
    return !r.ok;
});
results.forEach(function (r) {
    console.log((r.ok ? "PASS " : "FAIL ") + r.name + (r.ok ? "" : " :: " + r.error));
});
console.log("JS TESTS total=" + results.length + " passed=" + (results.length - failed.length) + " failed=" + failed.length);
process.exitCode = failed.length ? 1 : 0;