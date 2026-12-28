/* eslint-env browser */
/*
 * Requisition wizard (New requisition page) and word-bank item search.
 * - The page stays one normal form with the same field names; this script only shows it one step at a time:
 *   1 Where it goes, 2 What you need, 3 Why and when, 4 Check and submit. Without this script every step shows at once.
 * - Next checks the fields of the current step only. Back always works. The step bar jumps back to any step,
 *   and forward only while every step before it is complete. Enter in a field never submits early.
 * - The server still validates everything on submit; if it sends the form back with errors, the wizard opens
 *   on the first step that has an error.
 * - "Find an item" searches this organisation's own asset categories (the catalog JSON already on the page)
 *   by name and by the word bank (RequisitionWordBank.cs renders the entries; the matching rules below mirror it).
 *   Picking a result fills the next empty item line (name, category, type, sub-type).
 * Pure functions are exported for node tests: node tests/js/requisition-wizard.test.js
 */
(function (factory) {
    "use strict";
    var api = factory();
    if (typeof module === "object" && module.exports) {
        module.exports = api;
    }
    if (typeof window !== "undefined" && typeof document !== "undefined") {
        window.AmRequisitionWordBank = api;
        if (document.readyState === "loading") {
            document.addEventListener("DOMContentLoaded", api.boot);
        } else {
            api.boot();
        }
    }
}(function () {
    "use strict";

    // ---------- word bank (mirror of RequisitionWordBank.cs) ----------
    function normalize(text) {
        return String(text == null ? "" : text)
            .toLowerCase()
            .replace(/['\u2018\u2019]/g, "")
            .replace(/[^a-z0-9]+/g, " ")
            .trim();
    }

    function singular(word) {
        word = word || "";
        if (word.length <= 3 || word.charAt(word.length - 1) !== "s" || /ss$/.test(word)) {
            return word;
        }
        if (/(ches|shes|xes)$/.test(word)) {
            return word.slice(0, -2);
        }
        return word.slice(0, -1);
    }

    function words(text) {
        var n = normalize(text);
        return n ? n.split(" ").map(singular) : [];
    }

    function key(text) {
        return words(text).join(" ");
    }

    function buildBank(entries) {
        var map = {};
        (entries || []).forEach(function (row) {
            if (row && row.length) {
                map["k:" + key(row[0])] = row.slice(1);
            }
        });
        return map;
    }

    function relatedWords(bank, typed) {
        return (bank && bank["k:" + key(typed)]) || [];
    }

    function containsWords(nameWords, phrase) {
        if (!phrase.length || phrase.length > nameWords.length) {
            return false;
        }
        for (var start = 0; start + phrase.length <= nameWords.length; start++) {
            var all = true;
            for (var i = 0; i < phrase.length; i++) {
                if (nameWords[start + i] !== phrase[i]) {
                    all = false;
                    break;
                }
            }
            if (all) {
                return true;
            }
        }
        return false;
    }

    function relatedHit(bank, typed, nameWords) {
        return relatedWords(bank, typed).some(function (r) {
            return containsWords(nameWords, words(r));
        });
    }

    function isDirectMatch(query, name) {
        var q = normalize(query);
        return q.length > 0 && normalize(name).indexOf(q) >= 0;
    }

    function matches(bank, query, name) {
        var q = normalize(query);
        if (!q) {
            return false;
        }
        var n = normalize(name);
        if (n.indexOf(q) >= 0) {
            return true;
        }
        var nameWords = words(name);
        if (relatedHit(bank, q, nameWords)) {
            return true;
        }
        return q.split(" ").every(function (t) {
            return n.indexOf(t) >= 0 || n.indexOf(singular(t)) >= 0 || relatedHit(bank, t, nameWords);
        });
    }

    function byId(list, id) {
        for (var i = 0; i < list.length; i++) {
            if (String(list[i].id) === String(id)) {
                return list[i];
            }
        }
        return null;
    }

    /* Catalog search: one result per sub-type. Order: sub-type name contains the text, type name contains it,
       sub-type found by the word bank, type found by the word bank; catalog order inside each group. */
    function searchCatalog(bank, query, catalog, limit) {
        catalog = catalog || {};
        var cats = catalog.categories || [];
        var types = catalog.types || [];
        var subs = catalog.subTypes || [];
        if (!normalize(query)) {
            return [];
        }
        var buckets = [[], [], [], []];
        subs.forEach(function (s) {
            var t = byId(types, s.parentId);
            if (!t) {
                return;
            }
            var c = byId(cats, t.parentId);
            var item = { subTypeId: s.id, typeId: t.id, categoryId: c ? c.id : null, name: s.name, typeName: t.name, categoryName: c ? c.name : "" };
            if (isDirectMatch(query, s.name)) {
                buckets[0].push(item);
            } else if (isDirectMatch(query, t.name)) {
                buckets[1].push(item);
            } else if (matches(bank, query, s.name)) {
                buckets[2].push(item);
            } else if (matches(bank, query, t.name)) {
                buckets[3].push(item);
            }
        });
        var all = buckets[0].concat(buckets[1], buckets[2], buckets[3]);
        return typeof limit === "number" && limit > 0 ? all.slice(0, limit) : all;
    }

    // ---------- page ----------
    function boot() {
        var form = document.getElementById("purchase-request-form");
        if (!form || form.__amWizard) {
            return;
        }
        var steps = Array.prototype.slice.call(form.querySelectorAll("[data-am-wiz-step]"));
        var nav = document.getElementById("am-req-wizard-nav");
        var controls = document.getElementById("am-req-wizard-controls");
        if (steps.length < 2 || !nav || !controls) {
            return;
        }
        form.__amWizard = true;
        form.classList.add("am-wiz-on");
        // Hidden steps cannot show the browser's own messages, so the wizard checks every step itself on submit.
        form.noValidate = true;
        nav.classList.remove("d-none");
        controls.classList.remove("d-none");

        var backBtn = controls.querySelector("[data-am-wiz-back]");
        var nextBtn = controls.querySelector("[data-am-wiz-next]");
        var counter = controls.querySelector("[data-am-wiz-count]");
        var actions = form.querySelector(".am-form-actions");
        // The wizard has its own Back button, so the page's leave link reads Cancel while the wizard runs.
        var leave = actions ? actions.querySelector("a.btn") : null;
        if (leave) {
            leave.textContent = "Cancel";
        }
        var navButtons = Array.prototype.slice.call(nav.querySelectorAll("[data-am-wiz-go]"));
        var current = 0;
        var last = steps.length - 1;

        function isShown(el) {
            return !!(el.offsetWidth || el.offsetHeight || el.getClientRects().length);
        }

        function fail(el, message) {
            if (message && el.setCustomValidity) {
                el.setCustomValidity(message);
            }
            if (el.reportValidity) {
                el.reportValidity();
            } else if (el.focus) {
                el.focus();
            }
            if (message && el.setCustomValidity) {
                var clear = function () {
                    el.setCustomValidity("");
                    el.removeEventListener("change", clear);
                    el.removeEventListener("input", clear);
                };
                el.addEventListener("change", clear);
                el.addEventListener("input", clear);
            }
            return false;
        }

        // Returns the first field of a step that blocks Next (and a message for the custom checks), or null.
        function firstProblem(index) {
            var step = steps[index];
            step.classList.add("am-wiz-checking");
            try {
                var fields = step.querySelectorAll("input, select, textarea");
                for (var i = 0; i < fields.length; i++) {
                    var el = fields[i];
                    if (el.disabled || el.type === "hidden" || !el.willValidate || !isShown(el)) {
                        continue;
                    }
                    if (!el.checkValidity()) {
                        return { el: el };
                    }
                }
                // Person target: the person list has no "required" attribute (it is disabled for a room), so check it here.
                var personKind = step.querySelector("#target-kind-person");
                var person = step.querySelector("#TargetUserId");
                if (personKind && personKind.checked && person && !person.value) {
                    return { el: person, message: "Choose the person this requisition is for." };
                }
                var noRouting = step.querySelector("#target-person-no-routing");
                if (personKind && personKind.checked && person && noRouting && !noRouting.classList.contains("d-none")) {
                    return { el: person, message: noRouting.textContent.trim() };
                }
                return null;
            } finally {
                step.classList.remove("am-wiz-checking");
            }
        }

        // True when the step is complete; otherwise opens that step and points at the field.
        function checkStep(index) {
            var p = firstProblem(index);
            if (!p) {
                return true;
            }
            if (index !== current) {
                show(index);
            }
            return fail(p.el, p.message);
        }

        function show(index) {
            current = Math.max(0, Math.min(last, index));
            steps.forEach(function (s, i) {
                s.classList.toggle("am-wiz-active", i === current);
                s.setAttribute("aria-hidden", i === current ? "false" : "true");
            });
            navButtons.forEach(function (b) {
                var i = parseInt(b.getAttribute("data-am-wiz-go"), 10) - 1;
                var li = b.parentNode;
                li.classList.toggle("am-wiz-current", i === current);
                li.classList.toggle("am-wiz-done", i < current);
                if (i === current) {
                    b.setAttribute("aria-current", "step");
                } else {
                    b.removeAttribute("aria-current");
                }
            });
            backBtn.disabled = current === 0;
            nextBtn.classList.toggle("d-none", current === last);
            if (actions) {
                actions.classList.toggle("d-none", current !== last);
            }
            if (counter) {
                counter.textContent = "Step " + (current + 1) + " of " + steps.length;
            }
            if (current === last) {
                buildReview();
            }
        }

        function go(index, scroll) {
            if (index > current) {
                for (var i = current; i < index; i++) {
                    if (!checkStep(i)) {
                        return false;
                    }
                }
            }
            show(index);
            if (scroll !== false && nav.scrollIntoView) {
                nav.scrollIntoView({ block: "start", behavior: "smooth" });
            }
            return true;
        }

        backBtn.addEventListener("click", function () { go(current - 1); });
        nextBtn.addEventListener("click", function () { go(current + 1); });
        form.addEventListener("click", function (e) {
            var t = e.target && e.target.closest ? e.target.closest("[data-am-wiz-go]") : null;
            if (t) {
                e.preventDefault();
                go(parseInt(t.getAttribute("data-am-wiz-go"), 10) - 1);
            }
        });
        nav.addEventListener("click", function (e) {
            var t = e.target && e.target.closest ? e.target.closest("[data-am-wiz-go]") : null;
            if (t) {
                e.preventDefault();
                go(parseInt(t.getAttribute("data-am-wiz-go"), 10) - 1);
            }
        });

        // Enter in a one-line field before the last step means Next, never an early submit.
        form.addEventListener("keydown", function (e) {
            var t = e.target;
            if (e.key !== "Enter" || current === last || !t || t.tagName !== "INPUT" || t.type === "submit" || t.type === "button" || t.type === "file" || e.defaultPrevented) {
                return;
            }
            e.preventDefault();
            go(current + 1);
        });

        document.addEventListener("submit", function (e) {
            if (e.target !== form) {
                return;
            }
            if (current !== last) {
                e.preventDefault();
                e.stopPropagation();
                go(current + 1);
                return;
            }
            for (var i = 0; i <= last; i++) {
                if (firstProblem(i)) {
                    e.preventDefault();
                    e.stopPropagation();
                    checkStep(i);
                    return;
                }
            }
        }, true);

        // ---------- check-and-submit summary ----------
        function text(tag, value, cls) {
            var el = document.createElement(tag);
            el.textContent = value;
            if (cls) {
                el.className = cls;
            }
            return el;
        }

        function selectedText(select) {
            if (!select || select.disabled || select.selectedIndex < 0 || !select.value) {
                return "";
            }
            return select.options[select.selectedIndex].text;
        }

        function section(title, stepNo, body) {
            var wrap = document.createElement("div");
            wrap.className = "am-wiz-review-section border rounded p-2 mb-2";
            var head = document.createElement("div");
            head.className = "d-flex justify-content-between align-items-center";
            head.appendChild(text("strong", title));
            var change = text("button", "Change", "btn btn-link btn-sm p-0");
            change.type = "button";
            change.setAttribute("data-am-wiz-go", String(stepNo));
            head.appendChild(change);
            wrap.appendChild(head);
            body.forEach(function (n) { wrap.appendChild(n); });
            return wrap;
        }

        function buildReview() {
            var box = document.getElementById("am-req-wizard-review");
            if (!box) {
                return;
            }
            box.innerHTML = "";
            var target = [];
            var room = document.getElementById("target-kind-room");
            var personKind = document.getElementById("target-kind-person");
            if (room && room.checked) {
                var dept = document.getElementById("DepartmentId");
                var display = document.getElementById("department-display");
                target.push(text("div", "Room: " + (selectedText(dept) || (display ? display.value : "") || "Not chosen")));
            } else if (personKind && personKind.checked) {
                target.push(text("div", "Person: " + (selectedText(document.getElementById("TargetUserId")) || "Not chosen")));
                var placement = form.querySelector("input.am-target-placement:checked");
                if (placement && placement.labels && placement.labels[0]) {
                    target.push(text("div", placement.labels[0].textContent.replace(/\s+/g, " ").trim(), "small text-muted"));
                }
            } else {
                target.push(text("div", "Not chosen", "text-danger"));
            }
            box.appendChild(section("Where it goes", 1, target));

            var items = [];
            var list = document.createElement("ol");
            list.className = "mb-0 ps-3";
            Array.prototype.forEach.call(form.querySelectorAll(".purchase-line-item"), function (row) {
                var name = row.querySelector(".am-line-item-name");
                var qty = row.querySelector(".am-line-quantity");
                var desc = row.querySelector(".am-line-description");
                var tag = row.querySelector(".am-line-target-display");
                var li = document.createElement("li");
                var line = (name && name.value.trim()) || (tag && tag.value) || "(no name)";
                li.appendChild(text("span", (qty ? qty.value : "1") + " \u00d7 " + line, "fw-semibold"));
                var path = [];
                var block = row.querySelector(".am-line-classification");
                if (block && block.classList.contains("am-line-classification-from-asset")) {
                    ["am-line-asset-category", "am-line-asset-type", "am-line-asset-subtype"].forEach(function (c) {
                        var i = block.querySelector("." + c);
                        if (i && i.value) { path.push(i.value); }
                    });
                } else if (block) {
                    ["am-pick-category", "am-pick-type", "am-pick-subtype"].forEach(function (c) {
                        var v = selectedText(block.querySelector("." + c));
                        if (v) { path.push(v); }
                    });
                }
                if (path.length) {
                    li.appendChild(text("div", path.join(" \u203a "), "small text-muted"));
                }
                if (desc && desc.value.trim()) {
                    li.appendChild(text("div", desc.value.trim(), "small"));
                }
                list.appendChild(li);
            });
            items.push(list);
            box.appendChild(section("What you need", 2, items));

            var why = [];
            var date = form.querySelector("input[name='RequiredDate']");
            why.push(text("div", "Date required: " + (date && date.value ? date.value : "Not urgent (no date)")));
            var just = form.querySelector("textarea[name='Justification']");
            why.push(text("div", "Why: " + (just && just.value.trim() ? just.value.trim() : "Not given")));
            var notes = form.querySelector("textarea[name='Notes']");
            if (notes && notes.value.trim()) {
                why.push(text("div", "More detail: " + notes.value.trim()));
            }
            var file = form.querySelector("input[type='file'][name='attachment']");
            why.push(text("div", "Attachment: " + (file && file.files && file.files.length ? file.files[0].name : "None")));
            box.appendChild(section("Why and when", 3, why));

            var path = document.getElementById("purchase-approval-path-summary");
            if (path && path.textContent.trim()) {
                box.appendChild(text("div", "Approval path: " + path.textContent.trim(), "small text-muted"));
            }
        }

        // ---------- start step ----------
        var start = 0;
        var firstError = form.querySelector(".field-validation-error, .input-validation-error, .validation-summary-errors li");
        if (firstError) {
            steps.forEach(function (s, i) {
                if (start === 0 && s.contains(firstError)) {
                    start = i;
                }
            });
        }
        show(start);

        bootFinder(form);
    }

    function bootFinder(form) {
        var finder = document.getElementById("am-req-find");
        var input = document.getElementById("am-req-find-input");
        var results = document.getElementById("am-req-find-results");
        var status = document.getElementById("am-req-find-status");
        var container = document.getElementById("purchase-line-items");
        if (!finder || !input || !results || !container) {
            return;
        }
        var bank;
        var catalog;
        try {
            bank = buildBank(JSON.parse(finder.getAttribute("data-am-word-bank") || "[]"));
        } catch (e) {
            bank = {};
        }
        try {
            catalog = JSON.parse(container.getAttribute("data-am-catalog") || "{}");
        } catch (e2) {
            catalog = {};
        }
        var latest = [];

        function say(message) {
            if (status) {
                status.textContent = message;
            }
        }

        function render() {
            results.innerHTML = "";
            var q = input.value;
            if (!normalize(q)) {
                latest = [];
                say("");
                return;
            }
            latest = searchCatalog(bank, q, catalog, 30);
            if (!latest.length) {
                say("No match in your asset categories. You can still type the item name on a line below.");
                return;
            }
            say(latest.length + (latest.length === 30 ? "+" : "") + " match" + (latest.length === 1 ? "" : "es") + ". Pick one to fill the next empty line.");
            latest.forEach(function (r, i) {
                var b = document.createElement("button");
                b.type = "button";
                b.className = "list-group-item list-group-item-action am-wiz-find-result";
                b.setAttribute("data-am-find-index", String(i));
                var strong = document.createElement("strong");
                strong.textContent = r.name;
                var small = document.createElement("small");
                small.className = "text-muted ms-2";
                small.textContent = (r.categoryName ? r.categoryName + " \u203a " : "") + r.typeName;
                b.appendChild(strong);
                b.appendChild(small);
                results.appendChild(b);
            });
        }

        function setSelect(select, value) {
            if (!select || select.disabled || value == null) {
                return;
            }
            var has = Array.prototype.some.call(select.options, function (o) { return o.value === String(value); });
            if (!has) {
                return;
            }
            select.value = String(value);
            select.dispatchEvent(new Event("change", { bubbles: true }));
        }

        function freeRow() {
            var rows = container.querySelectorAll(".purchase-line-item");
            for (var i = 0; i < rows.length; i++) {
                var name = rows[i].querySelector(".am-line-item-name");
                var tag = rows[i].querySelector(".am-line-target-id");
                if (name && !name.value.trim() && !(tag && tag.value)) {
                    return rows[i];
                }
            }
            return null;
        }

        function fill(row, r) {
            var name = row.querySelector(".am-line-item-name");
            if (name && !name.value.trim()) {
                name.value = r.name;
                name.dispatchEvent(new Event("input", { bubbles: true }));
                name.dispatchEvent(new Event("change", { bubbles: true }));
            }
            var block = row.querySelector(".am-line-classification");
            if (block) {
                setSelect(block.querySelector(".am-pick-category"), r.categoryId);
                setSelect(block.querySelector(".am-pick-type"), r.typeId);
                setSelect(block.querySelector(".am-pick-subtype"), r.subTypeId);
            }
            var rows = Array.prototype.slice.call(container.querySelectorAll(".purchase-line-item"));
            say("Added \"" + r.name + "\" to line " + (rows.indexOf(row) + 1) + ". Check the quantity and say what you need it for.");
            row.classList.add("am-wiz-flash");
            setTimeout(function () { row.classList.remove("am-wiz-flash"); }, 1500);
            var qty = row.querySelector(".am-line-quantity");
            if (qty) {
                qty.focus();
                if (qty.select) { qty.select(); }
            }
        }

        function pick(r) {
            var row = freeRow();
            if (row) {
                fill(row, r);
                return;
            }
            var add = document.getElementById("add-purchase-line-item");
            if (!add) {
                return;
            }
            add.click();
            // The classification script adds the new line's pickers from a MutationObserver; wait one tick.
            setTimeout(function () {
                var again = freeRow();
                if (again) {
                    fill(again, r);
                }
            }, 0);
        }

        var timer = null;
        input.addEventListener("input", function () {
            clearTimeout(timer);
            timer = setTimeout(render, 120);
        });
        input.addEventListener("keydown", function (e) {
            if (e.key === "Enter") {
                e.preventDefault();
                render();
                if (latest.length) {
                    pick(latest[0]);
                }
            }
        });
        results.addEventListener("click", function (e) {
            var b = e.target && e.target.closest ? e.target.closest("[data-am-find-index]") : null;
            if (b) {
                pick(latest[parseInt(b.getAttribute("data-am-find-index"), 10)]);
            }
        });
    }

    return {
        normalize: normalize,
        singular: singular,
        buildBank: buildBank,
        relatedWords: relatedWords,
        isDirectMatch: isDirectMatch,
        matches: matches,
        searchCatalog: searchCatalog,
        boot: boot
    };
}));
