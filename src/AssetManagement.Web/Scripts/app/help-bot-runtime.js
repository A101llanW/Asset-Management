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
        if (/[\u0000-\u001f\u007f]/.test(url) || url.indexOf("\\") >= 0) {
            return false;
        }
        var trimmed = url.replace(/^\s+|\s+$/g, "");
        if (!trimmed || trimmed.indexOf("//") === 0 || trimmed.indexOf("//") >= 0) {
            return false;
        }
        if (trimmed.indexOf("/\\") >= 0 || trimmed.indexOf("/\\/") >= 0) {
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
        if (t.indexOf("how do") >= 0 || t.indexOf("how to") >= 0 || t.indexOf("what can i") >= 0) {
            return false;
        }
        if (/\bcreate\s+\d/.test(t)) {
            return true;
        }
        var parts = "where is|find asset|search for|lookup|how many|status of|show me asset|locate|add asset|register|assign|transfer".split("|");
        for (var i = 0; i < parts.length; i++) {
            if (t.indexOf(parts[i]) >= 0) {
                return true;
            }
        }
        return false;
    }

    function isStreamStopped(err, userStopped) {
        return !!userStopped || (!!err && err.name === "AbortError");
    }

    function parseSseBlock(block) {
        if (!block || block.charAt(0) === ":") {
            return null;
        }
        var lines = block.split("\n");
        var name = "message";
        var dataLines = [];
        var j;
        for (j = 0; j < lines.length; j++) {
            if (lines[j].indexOf("event:") === 0) {
                name = lines[j].slice(6).replace(/^\s+/, "");
            } else if (lines[j].indexOf("data:") === 0) {
                dataLines.push(lines[j].slice(5).replace(/^\s+/, ""));
            }
        }
        if (!dataLines.length) {
            return null;
        }
        try {
            return { event: name, data: JSON.parse(dataLines.join("\n")) };
        } catch (e) {
            return { event: name, data: null };
        }
    }

    function splitSseText(combined) {
        var normalized = (combined || "").replace(/\r\n/g, "\n");
        var parts = normalized.split("\n\n");
        var rest = parts.pop() || "";
        var events = [];
        var i;
        for (i = 0; i < parts.length; i++) {
            var ev = parseSseBlock(parts[i]);
            if (ev) {
                events.push(ev);
            }
        }
        return { events: events, rest: rest };
    }

    function parseSseChunk(buffer, chunk) {
        return splitSseText((buffer || "") + (chunk || ""));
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
        isStreamStopped: isStreamStopped,
        createDeltaBatcher: createDeltaBatcher,
        createMessageWindow: createMessageWindow,
        createConfirmLock: createConfirmLock,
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