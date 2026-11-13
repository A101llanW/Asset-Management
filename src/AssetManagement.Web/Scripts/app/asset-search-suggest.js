/* 2026-11-12 14:12 EAT (Allan): live asset search for the header "Search assets" boxes and the Lookup page box.
   300 ms after the last key a GET to Search/Suggest lists up to 8 matching assets under the box (current company and
   the user's department scope, tag / serial / name / department / custodian; tags match with or without hyphens, so
   ACADEMEXAMINAT154 or EXAMINAT15 finds ACADEM-EXAMINAT-154). Enter without picking a suggestion still submits the form
   as before (scanners keep working) and cancels a waiting suggestion request; Esc closes the list. Only the newest response is shown. Read only. */
(function (root, factory) {
    "use strict";
    var api = factory();
    if (typeof module === "object" && module.exports) {
        module.exports = api;
    } else {
        root.AmAssetSearchSuggest = api;
        if (root.document) {
            var start = function () { api.bindAll(root.document); };
            if (root.document.readyState === "loading") {
                root.document.addEventListener("DOMContentLoaded", start);
            } else {
                start();
            }
        }
    }
}(typeof window !== "undefined" ? window : this, function () {
    "use strict";

    var DEBOUNCE_MS = 300;
    var MIN_LENGTH = 2;

    function shouldSearch(term) {
        return String(term || "").trim().length >= MIN_LENGTH;
    }

    function buildUrl(base, term) {
        return base + (base.indexOf("?") >= 0 ? "&" : "?") + "q=" + encodeURIComponent(String(term || "").trim());
    }

    function text(doc, tag, cls, value) {
        var el = doc.createElement(tag);
        if (cls) {
            el.className = cls;
        }
        el.textContent = value == null ? "" : String(value);
        return el;
    }

    function bind(input) {
        if (!input || input.getAttribute("data-am-asset-suggest-ready") === "1") {
            return;
        }
        var url = input.getAttribute("data-am-asset-suggest");
        if (!url) {
            return;
        }
        input.setAttribute("data-am-asset-suggest-ready", "1");
        var doc = input.ownerDocument;
        var host = input.parentElement;
        host.classList.add("am-asset-suggest-host");
        var menu = doc.createElement("div");
        menu.className = "am-asset-suggest d-none";
        menu.setAttribute("role", "listbox");
        host.appendChild(menu);
        input.setAttribute("aria-autocomplete", "list");
        input.setAttribute("autocomplete", "off");

        var timer = null;
        var seq = 0;

        function hide() {
            menu.classList.add("d-none");
        }

        function render(data, term) {
            while (menu.firstChild) {
                menu.removeChild(menu.firstChild);
            }
            var items = (data && data.items) || [];
            if (!items.length) {
                menu.appendChild(text(doc, "div", "am-asset-suggest__empty", "No assets match \"" + term + "\""));
            }
            items.forEach(function (item) {
                var a = doc.createElement("a");
                a.className = "am-asset-suggest__item";
                a.setAttribute("role", "option");
                a.href = item.url || "#";
                a.appendChild(text(doc, "span", "am-asset-suggest__tag", item.tag));
                a.appendChild(text(doc, "span", "am-asset-suggest__name", item.name));
                a.appendChild(text(doc, "span", "am-asset-suggest__meta", item.department || ""));
                menu.appendChild(a);
            });
            if (data && data.total > items.length) {
                menu.appendChild(text(doc, "div", "am-asset-suggest__more", "Press Enter to see all " + data.total + " results"));
            }
            menu.classList.remove("d-none");
        }

        function run() {
            var term = input.value;
            if (!shouldSearch(term)) {
                seq++;
                hide();
                return;
            }
            var mine = ++seq;
            fetch(buildUrl(url, term), { credentials: "same-origin", headers: { Accept: "application/json", "X-Requested-With": "XMLHttpRequest" } })
                .then(function (r) { if (!r.ok) { throw new Error("HTTP " + r.status); } return r.json(); })
                .then(function (data) { if (mine === seq) { render(data, term.trim()); } })
                .catch(function () { if (mine === seq) { hide(); } });
        }

        input.addEventListener("input", function () {
            if (timer) {
                clearTimeout(timer);
            }
            timer = setTimeout(function () { timer = null; run(); }, DEBOUNCE_MS);
        });
        // 2026-11-13 07:05 EAT (QA keep-tag): Lookup now keeps the scanned code in the box, so a suggestion request still
        // waiting when Enter is pressed (scanners type and press Enter within the 300 ms pause) used to open the list over
        // the "Asset found - scan next code" line. Enter or submitting the form cancels the waiting request and empties the
        // list, so focusing the box again does not bring back a list for an older code.
        function cancel() {
            if (timer) {
                clearTimeout(timer);
                timer = null;
            }
            seq++;
            while (menu.firstChild) {
                menu.removeChild(menu.firstChild);
            }
            hide();
        }

        input.addEventListener("keydown", function (event) {
            if (event.key === "Escape") {
                hide();
            } else if (event.key === "Enter") {
                cancel();
            }
        });
        if (input.form && input.form.addEventListener) {
            input.form.addEventListener("submit", cancel);
        }
        input.addEventListener("focus", function () {
            if (menu.firstChild && shouldSearch(input.value)) {
                menu.classList.remove("d-none");
            }
        });
        doc.addEventListener("click", function (event) {
            if (!host.contains(event.target)) {
                hide();
            }
        });
    }

    function bindAll(doc) {
        Array.prototype.forEach.call(doc.querySelectorAll("input[data-am-asset-suggest]"), bind);
    }

    return { bind: bind, bindAll: bindAll, shouldSearch: shouldSearch, buildUrl: buildUrl, DEBOUNCE_MS: DEBOUNCE_MS, MIN_LENGTH: MIN_LENGTH };
}));
