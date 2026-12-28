/* eslint-env browser */
(function (global) {
    "use strict";

    var DELTA_MAX_BYTES = 8192;
    var DEFAULT_MAX_ARTICLES = 24;
    var DEFAULT_KEEP = 20;

    function doc() {
        if (typeof document !== "undefined") {
            return document;
        }
        return global.document;
    }

    function isSafeStaticHref(url) {
        if (!url || typeof url !== "string") {
            return false;
        }
        var trimmed = url.replace(/^\s+|\s+$/g, "");
        if (!trimmed || trimmed.indexOf("//") === 0) {
            return false;
        }
        var lower = trimmed.toLowerCase();
        if (lower.indexOf("javascript:") === 0 || lower.indexOf("data:") === 0 || lower.indexOf("vbscript:") === 0) {
            return false;
        }
        return trimmed.charAt(0) === "/";
    }

    function looksLikeLiveLookup(text) {
        var t = (text || "").toLowerCase();
        var terms = ["where is", "find asset", "search for", "lookup", "how many", "status of", "show me asset", "locate"];
        for (var i = 0; i < terms.length; i++) {
            if (t.indexOf(terms[i]) >= 0) {
                return true;
            }
        }
        return false;
    }

    function parseSseChunk(buffer, chunk) {
        var combined = (buffer || "") + (chunk || "");
        var parts = combined.split("\n\n");
        var rest = parts.pop() || "";
        var events = [];
        var i;
        var j;
        for (i = 0; i < parts.length; i++) {
            var block = parts[i];
            if (!block || block.charAt(0) === ":") {
                continue;
            }
            var lines = block.split("\n");
            var name = "message";
            var dataLines = [];
            for (j = 0; j < lines.length; j++) {
                if (lines[j].indexOf("event:") === 0) {
                    name = lines[j].slice(6).replace(/^\s+/, "");
                } else if (lines[j].indexOf("data:") === 0) {
                    dataLines.push(lines[j].slice(5).replace(/^\s+/, ""));
                }
            }
            if (dataLines.length) {
                try {
                    events.push({ event: name, data: JSON.parse(dataLines.join("\n")) });
                } catch (e) {
                    events.push({ event: name, data: null });
                }
            }
        }
        return { events: events, rest: rest };
    }

    function createDeltaBatcher(options) {
        var queue = "";
        var scheduled = false;
        var maxBytes = options.maxBytes || DELTA_MAX_BYTES;
        var schedule = options.schedule || function (fn) {
            if (global.requestAnimationFrame) {
                global.requestAnimationFrame(fn);
            } else {
                fn();
            }
        };
        var flush = options.flush || function () { };

        function runFlush() {
            scheduled = false;
            if (!queue) {
                return;
            }
            var chunk = queue;
            queue = "";
            flush(chunk);
        }

        return {
            push: function (text) {
                if (!text) {
                    return;
                }
                queue += text;
                if (queue.length >= maxBytes) {
                    runFlush();
                    return;
                }
                if (!scheduled) {
                    scheduled = true;
                    schedule(runFlush);
                }
            },
            flushNow: runFlush
        };
    }

    function createMessageWindow(options) {
        var container = options.container;
        var maxArticles = options.maxArticles || DEFAULT_MAX_ARTICLES;
        var keep = options.keep || DEFAULT_KEEP;
        var sentinel = null;

        function articles() {
            if (!container || !container.querySelectorAll) {
                return [];
            }
            return container.querySelectorAll("article.am-helpbot-message");
        }

        return {
            trim: function () {
                var nodes = articles();
                if (nodes.length <= maxArticles) {
                    return;
                }
                if (!sentinel) {
                    sentinel = doc().createElement("div");
                    sentinel.className = "am-helpbot-message am-helpbot-message-system";
                    sentinel.setAttribute("data-am-helpbot-sentinel", "1");
                    var p = doc().createElement("p");
                    p.textContent = "Earlier messages hidden";
                    sentinel.appendChild(p);
                }
                if (sentinel.parentNode !== container) {
                    container.insertBefore(sentinel, container.firstChild);
                }
                var removeCount = nodes.length - keep;
                for (var i = 0; i < removeCount; i++) {
                    if (nodes[i] && nodes[i].parentNode === container) {
                        container.removeChild(nodes[i]);
                    }
                }
            },
            count: function () {
                return articles().length;
            }
        };
    }

    function createConfirmLock() {
        var locked = false;
        return {
            tryLock: function () {
                if (locked) {
                    return false;
                }
                locked = true;
                return true;
            },
            unlock: function () {
                locked = false;
            },
            isLocked: function () {
                return locked;
            }
        };
    }

    function createTurnController(options) {
        var active = null;
        var idleMs = options.idleMs || 12000;
        var firstEventMs = options.firstEventMs || 8000;
        var turnMs = options.turnMs || 45000;
        var onTimeout = options.onTimeout || function () { };
        var timers = [];
        var st = global.setTimeout ? global.setTimeout.bind(global) : function (fn) { fn(); return 0; };
        var ct = global.clearTimeout ? global.clearTimeout.bind(global) : function () { };

        function clearTimers() {
            for (var i = 0; i < timers.length; i++) {
                ct(timers[i]);
            }
            timers = [];
        }

        function begin() {
            if (active) {
                active.abort();
            }
            clearTimers();
            var ctrl = typeof global.AbortController !== "undefined" ? new global.AbortController() : null;
            var sawEvent = false;
            var state = {
                abort: function () {
                    if (ctrl) {
                        ctrl.abort();
                    }
                    clearTimers();
                    active = null;
                },
                signal: ctrl ? ctrl.signal : null,
                noteEvent: function () {
                    sawEvent = true;
                    clearTimers();
                    timers.push(st(function () {
                        onTimeout("idle");
                    }, idleMs));
                }
            };
            active = state;
            timers.push(st(function () {
                if (!sawEvent) {
                    onTimeout("first");
                }
            }, firstEventMs));
            timers.push(st(function () {
                onTimeout("turn");
            }, turnMs));
            return state;
        }

        return {
            begin: begin,
            end: function () {
                if (active) {
                    active.abort();
                } else {
                    clearTimers();
                }
            },
            getActive: function () {
                return active;
            }
        };
    }

    function renderTextBlock(parent, text) {
        var lines = (text || "").split("\n");
        var i;
        for (i = 0; i < lines.length; i++) {
            if (!lines[i]) {
                continue;
            }
            var p = doc().createElement("p");
            p.textContent = lines[i];
            parent.appendChild(p);
        }
    }

    function renderStaticActions(parent, actions, allowHref) {
        if (!actions || !actions.length) {
            return;
        }
        var wrap = doc().createElement("div");
        wrap.className = "am-helpbot-actions";
        for (var i = 0; i < actions.length; i++) {
            if (!allowHref(actions[i].url)) {
                continue;
            }
            var a = doc().createElement("a");
            a.className = "am-helpbot-action";
            a.href = actions[i].url;
            a.textContent = actions[i].label;
            wrap.appendChild(a);
        }
        if (wrap.childNodes.length) {
            parent.appendChild(wrap);
        }
    }

    function renderConfirmCard(parent, payload, handlers, lock) {
        var box = doc().createElement("div");
        box.className = "am-helpbot-confirm";
        var title = doc().createElement("div");
        title.className = "am-helpbot-confirm-title";
        title.textContent = payload.title || "Confirm action";
        box.appendChild(title);
        var lines = payload.lines || [];
        var i;
        for (i = 0; i < lines.length; i++) {
            var line = doc().createElement("p");
            line.textContent = lines[i];
            box.appendChild(line);
        }
        var actions = doc().createElement("div");
        actions.className = "am-helpbot-confirm-actions";
        var confirmBtn = doc().createElement("button");
        confirmBtn.type = "button";
        confirmBtn.className = "btn btn-primary";
        confirmBtn.textContent = payload.confirmLabel || "Confirm";
        var cancelBtn = doc().createElement("button");
        cancelBtn.type = "button";
        cancelBtn.className = "btn btn-outline-secondary";
        cancelBtn.textContent = payload.cancelLabel || "Cancel";
        confirmBtn.addEventListener("click", function () {
            if (!lock.tryLock()) {
                return;
            }
            confirmBtn.disabled = true;
            cancelBtn.disabled = true;
            handlers.onConfirm(function () {
                lock.unlock();
                confirmBtn.disabled = false;
                cancelBtn.disabled = false;
            });
        });
        cancelBtn.addEventListener("click", function () {
            handlers.onCancel();
        });
        actions.appendChild(confirmBtn);
        actions.appendChild(cancelBtn);
        box.appendChild(actions);
        parent.appendChild(box);
    }

    function renderClarifyChips(parent, options, onPick) {
        if (!options || !options.length) {
            return;
        }
        var wrap = doc().createElement("div");
        wrap.className = "am-helpbot-prompts";
        for (var i = 0; i < options.length; i++) {
            var btn = doc().createElement("button");
            btn.type = "button";
            btn.className = "am-helpbot-chip";
            btn.textContent = options[i].label || options[i];
            (function (value) {
                btn.addEventListener("click", function () {
                    onPick(value);
                });
            })(options[i].value || options[i].label || options[i]);
            wrap.appendChild(btn);
        }
        parent.appendChild(wrap);
    }

    var api = {
        isSafeStaticHref: isSafeStaticHref,
        looksLikeLiveLookup: looksLikeLiveLookup,
        parseSseChunk: parseSseChunk,
        createDeltaBatcher: createDeltaBatcher,
        createMessageWindow: createMessageWindow,
        createConfirmLock: createConfirmLock,
        createTurnController: createTurnController,
        renderTextBlock: renderTextBlock,
        renderConfirmCard: renderConfirmCard,
        renderClarifyChips: renderClarifyChips,
        renderStaticActions: renderStaticActions,
        DELTA_MAX_BYTES: DELTA_MAX_BYTES,
        DEFAULT_MAX_ARTICLES: DEFAULT_MAX_ARTICLES
    };

    if (typeof module !== "undefined" && module.exports) {
        module.exports = api;
    }
    global.AmHelpBotRuntime = api;
})(typeof window !== "undefined" ? window : this);