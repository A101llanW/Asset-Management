/* 2026-11-12 15:28 EAT (Allan): shared filter layout for Bulk Label Print and the Asset register.
   "More filters" is a collapsible section, closed by default. Its toggle shows a count badge of the fields inside that
   are set (value differs from the field's default), and it opens on page load when any of them is set (values from the
   URL are rendered into the fields by the server, or set by the page's own script before this runs).
   Markup:
     [data-am-more-filters]                       the section
       [data-am-more-filters-toggle]              button (aria-expanded / aria-controls)
         [data-am-more-filters-count]             badge (hidden when 0)
       [data-am-more-filters-body]                collapsible body
         [data-am-more-filter]                    a counted field (select / input / checkbox)
           data-am-more-default="..."             default value (empty when absent; for a checkbox "true"/"false")
           data-am-more-group="date"              fields in one group count once (From + To)
   Display only: no network, no form posts. */
(function (root, factory) {
    "use strict";
    var api = factory();
    if (typeof module === "object" && module.exports) {
        module.exports = api;
    } else {
        root.AmFilterLayout = api;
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

    // Pure: [{ value, defaultValue, group, checkbox, checked }] -> number of set fields (a group counts once).
    function countActive(fields) {
        var seen = {};
        var count = 0;
        (fields || []).forEach(function (f) {
            if (!f) {
                return;
            }
            var active;
            if (f.checkbox) {
                active = !!f.checked !== (String(f.defaultValue || "false").toLowerCase() === "true");
            } else {
                active = String(f.value == null ? "" : f.value).trim() !== String(f.defaultValue == null ? "" : f.defaultValue).trim();
            }
            if (!active) {
                return;
            }
            if (f.group) {
                if (seen[f.group]) {
                    return;
                }
                seen[f.group] = true;
            }
            count++;
        });
        return count;
    }

    function badgeText(count) {
        return count > 0 ? String(count) : "";
    }

    function readFields(section) {
        return Array.prototype.map.call(section.querySelectorAll("[data-am-more-filter]"), function (el) {
            var type = (el.type || "").toLowerCase();
            return {
                value: el.value,
                defaultValue: el.getAttribute("data-am-more-default") || "",
                group: el.getAttribute("data-am-more-group") || "",
                checkbox: type === "checkbox",
                checked: !!el.checked
            };
        });
    }

    function bind(section) {
        if (!section || section.getAttribute("data-am-more-filters-ready") === "1") {
            return null;
        }
        section.setAttribute("data-am-more-filters-ready", "1");
        var toggle = section.querySelector("[data-am-more-filters-toggle]");
        var body = section.querySelector("[data-am-more-filters-body]");
        var badge = section.querySelector("[data-am-more-filters-count]");

        function setOpen(open) {
            if (!body || !toggle) {
                return;
            }
            body.classList.toggle("d-none", !open);
            toggle.setAttribute("aria-expanded", open ? "true" : "false");
            section.classList.toggle("is-open", !!open);
        }

        function refresh() {
            var count = countActive(readFields(section));
            if (badge) {
                badge.textContent = badgeText(count);
                badge.classList.toggle("d-none", count === 0);
                badge.setAttribute("aria-label", count + " more filter" + (count === 1 ? "" : "s") + " set");
            }
            return count;
        }

        if (toggle) {
            toggle.addEventListener("click", function () {
                setOpen(toggle.getAttribute("aria-expanded") !== "true");
            });
        }
        ["input", "change"].forEach(function (name) {
            section.addEventListener(name, refresh);
        });
        // Preset buttons (Today / 7 days / Clear) set dates from script; re-count after any click inside.
        section.addEventListener("click", function () { setTimeout(refresh, 0); });

        var initial = refresh();
        setOpen(initial > 0 || section.getAttribute("data-am-more-filters-open") === "true");
        return { refresh: refresh, setOpen: setOpen };
    }

    function bindAll(doc) {
        Array.prototype.forEach.call(doc.querySelectorAll("[data-am-more-filters]"), bind);
    }

    return { countActive: countActive, badgeText: badgeText, bind: bind, bindAll: bindAll };
}));
