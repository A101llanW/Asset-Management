/* eslint-env browser */
(function (root) {
    "use strict";

    // 2026-11-13 (Allan, approved 12:56 EAT): "Create similar" rows table, like Receive Assets.
    // - Quantity 1-100; one row per copy with its own department/room, purchase date, cost and optional serial.
    // - "Set all rows to..." for room, purchase date and cost.
    // - Each row's warranty starts on its own purchase date; end = start + length - 1 day (same rule as WarrantyTermRules.cs).
    // - Tag preview per row from the room's tag initials (server preview, nothing reserved); the final number is given on save.
    // - Type/sub-type change: depreciation switches to the new sub-type's defaults (Q20).
    // Pure functions below have no DOM or network so tests/js can run them. No label output from this page (Q18).

    var MAX = 100;

    function pad2(n) { return (n < 10 ? "0" : "") + n; }

    function parseDate(value) {
        var m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(value || "").trim());
        if (!m) { return null; }
        var y = +m[1], mo = +m[2], d = +m[3];
        var date = new Date(Date.UTC(y, mo - 1, d));
        if (date.getUTCFullYear() !== y || date.getUTCMonth() !== mo - 1 || date.getUTCDate() !== d) { return null; }
        return date;
    }

    function formatIso(date) {
        return date.getUTCFullYear() + "-" + pad2(date.getUTCMonth() + 1) + "-" + pad2(date.getUTCDate());
    }

    var MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    function formatDisplay(iso) {
        var d = parseDate(iso);
        return d ? d.getUTCDate() + " " + MONTHS[d.getUTCMonth()] + " " + d.getUTCFullYear() : "";
    }

    function daysInMonth(y, m) { return new Date(Date.UTC(y, m + 1, 0)).getUTCDate(); }

    // end = start + length - 1 day; a month shift that lands past a shorter month's end ends on that month's last day.
    function warrantyEnd(startIso, length, unit) {
        var start = parseDate(startIso);
        var n = parseInt(length, 10);
        if (!start || !(n > 0)) { return ""; }
        if (String(unit || "").toLowerCase() === "days") {
            return formatIso(new Date(start.getTime() + (n - 1) * 86400000));
        }
        var y = start.getUTCFullYear(), m = start.getUTCMonth() + n, d = start.getUTCDate();
        var ty = y + Math.floor(m / 12), tm = ((m % 12) + 12) % 12;
        var dim = daysInMonth(ty, tm);
        if (d > dim) { return formatIso(new Date(Date.UTC(ty, tm, dim))); }
        return formatIso(new Date(Date.UTC(ty, tm, d) - 86400000));
    }

    function clampQuantity(value) {
        var n = parseInt(value, 10);
        if (!(n >= 1)) { return 1; }
        return n > MAX ? MAX : n;
    }

    function blankRow(defaults) {
        defaults = defaults || {};
        return {
            departmentId: defaults.departmentId ? String(defaults.departmentId) : "",
            purchaseDate: defaults.purchaseDate || "",
            cost: defaults.cost === undefined || defaults.cost === null ? "" : String(defaults.cost),
            serial: "",
            warrantyLength: defaults.warrantyLength === undefined || defaults.warrantyLength === null ? "" : String(defaults.warrantyLength),
            warrantyUnit: defaults.warrantyUnit || "months"
        };
    }

    function resizeRows(rows, quantity, defaults) {
        var q = clampQuantity(quantity);
        var out = (rows || []).slice(0, q).map(function (r) { return Object.assign({}, r); });
        while (out.length < q) { out.push(blankRow(defaults)); }
        return out;
    }

    // Shrinking asks first when a dropped row has a serial or a date/cost changed from the batch defaults.
    function needsShrinkConfirm(rows, quantity, defaults) {
        var q = clampQuantity(quantity);
        defaults = defaults || {};
        return (rows || []).slice(q).some(function (r) {
            return (r.serial && String(r.serial).trim() !== "")
                || (r.purchaseDate || "") !== (defaults.purchaseDate || "")
                || String(r.cost === undefined || r.cost === null ? "" : r.cost) !== String(defaults.cost === undefined || defaults.cost === null ? "" : defaults.cost);
        });
    }

    function setAll(rows, field, value) {
        return (rows || []).map(function (r) {
            var copy = Object.assign({}, r);
            copy[field] = value === undefined || value === null ? "" : String(value);
            return copy;
        });
    }

    function pad3(n) { var s = String(Math.max(1, n)); while (s.length < 3) { s = "0" + s; } return s; }

    // previews: { "<departmentId>": { structured, prefix, next } }. Rows sharing a prefix get consecutive numbers.
    function previewTags(rows, previews) {
        var counters = {};
        return (rows || []).map(function (r) {
            var p = previews && r.departmentId ? previews[String(r.departmentId)] : null;
            if (!r.departmentId) { return ""; }
            if (!p) { return "\u2026"; }
            if (!p.structured) { return "random tag on save"; }
            if (counters[p.prefix] === undefined) { counters[p.prefix] = p.next > 0 ? p.next : 1; }
            var tag = p.prefix + "-" + pad3(counters[p.prefix]);
            counters[p.prefix] += 1;
            return tag;
        });
    }

    // Indices of rows whose serial is used on another row (trimmed, case-insensitive).
    function duplicateSerialRows(rows) {
        var seen = {}, dup = {};
        (rows || []).forEach(function (r, i) {
            var s = String(r.serial || "").trim().toLowerCase();
            if (!s) { return; }
            if (seen[s] !== undefined) { dup[seen[s]] = true; dup[i] = true; } else { seen[s] = i; }
        });
        return Object.keys(dup).map(Number).sort(function (a, b) { return a - b; });
    }

    var api = {
        MAX: MAX,
        warrantyEnd: warrantyEnd,
        formatDisplay: formatDisplay,
        clampQuantity: clampQuantity,
        resizeRows: resizeRows,
        needsShrinkConfirm: needsShrinkConfirm,
        setAll: setAll,
        previewTags: previewTags,
        duplicateSerialRows: duplicateSerialRows,
        blankRow: blankRow
    };

    if (typeof module !== "undefined" && module.exports) { module.exports = api; }
    if (!root || !root.document) { return; }
    root.AmCreateSimilar = api;

    // ---------------- DOM ----------------
    function init() {
        var doc = root.document;
        var form = doc.getElementById("cs-form");
        if (!form) { return; }
        var byId = function (id) { return doc.getElementById(id); };
        var dataEl = byId("cs-data");
        var data = {};
        try { data = JSON.parse(dataEl ? dataEl.textContent : "{}") || {}; } catch (e) { data = {}; }
        var body = byId("cs-rows");
        var template = byId("cs-room-template");
        var qty = byId("Quantity");
        var perRow = byId("WarrantyPerRow");
        var previewUrl = form.getAttribute("data-am-preview-url") || "";
        var previews = {};
        var rows = (data.rows || []).map(function (r) {
            return {
                departmentId: r.departmentId ? String(r.departmentId) : "",
                purchaseDate: r.purchaseDate || "",
                cost: r.cost === null || r.cost === undefined ? "" : String(r.cost),
                serial: r.serial || "",
                warrantyLength: r.warrantyLength === null || r.warrantyLength === undefined ? "" : String(r.warrantyLength),
                warrantyUnit: r.warrantyUnit || "months"
            };
        });
        var rowErrors = data.rowErrors || {};

        function defaults() {
            return {
                departmentId: (byId("cs-setall-room") || {}).value || data.sourceDepartmentId || "",
                purchaseDate: (byId("DefaultPurchaseDate") || {}).value || "",
                cost: (byId("DefaultAcquisitionCost") || {}).value || "",
                warrantyLength: (byId("WarrantyLength") || {}).value || "",
                warrantyUnit: (byId("WarrantyUnit") || {}).value || "months"
            };
        }

        function esc(s) {
            return String(s === null || s === undefined ? "" : s).replace(/[&<>"']/g, function (c) {
                return { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[c];
            });
        }

        function rowWarranty(r) {
            if (perRow && perRow.checked) { return { length: r.warrantyLength, unit: r.warrantyUnit }; }
            return { length: (byId("WarrantyLength") || {}).value, unit: (byId("WarrantyUnit") || {}).value };
        }

        function render() {
            var tags = previewTags(rows, previews);
            var dups = duplicateSerialRows(rows);
            var showPerRow = perRow && perRow.checked;
            var html = "";
            rows.forEach(function (r, i) {
                var n = "Rows[" + i + "].";
                var w = rowWarranty(r);
                var end = warrantyEnd(r.purchaseDate || (byId("DefaultPurchaseDate") || {}).value, w.length, w.unit);
                var errs = rowErrors[String(i + 1)] || [];
                var dup = dups.indexOf(i) >= 0;
                html += '<tr data-cs-row="' + i + '"' + (errs.length ? ' class="table-danger"' : "") + ">" +
                    '<td class="text-muted">' + (i + 1) + "</td>" +
                    '<td><code data-cs-tag="' + i + '">' + esc(tags[i]) + "</code></td>" +
                    '<td data-cs-room-cell="' + i + '"></td>' +
                    '<td><input type="date" class="form-control form-control-sm" name="' + n + 'PurchaseDate" data-cs-field="purchaseDate" value="' + esc(r.purchaseDate) + '" /></td>' +
                    '<td><input type="number" min="0" step="0.01" class="form-control form-control-sm" name="' + n + 'AcquisitionCost" data-cs-field="cost" value="' + esc(r.cost) + '" /></td>' +
                    '<td><input type="text" maxlength="120" class="form-control form-control-sm' + (dup ? " is-invalid" : "") + '" name="' + n + 'SerialNumber" data-cs-field="serial" value="' + esc(r.serial) + '" placeholder="optional" autocomplete="off" />' +
                    (dup ? '<div class="invalid-feedback">Same serial as another row.</div>' : "") + "</td>" +
                    (showPerRow
                        ? '<td><div class="input-group input-group-sm"><input type="number" min="0" class="form-control" name="' + n + 'WarrantyLength" data-cs-field="warrantyLength" value="' + esc(r.warrantyLength) + '" />' +
                          '<select class="form-select" name="' + n + 'WarrantyUnit" data-cs-field="warrantyUnit"><option value="months"' + (r.warrantyUnit !== "days" ? " selected" : "") + '>months</option><option value="days"' + (r.warrantyUnit === "days" ? " selected" : "") + ">days</option></select></div></td>"
                        : "") +
                    '<td class="small text-muted text-nowrap" data-cs-end="' + i + '">' + (end ? "to " + esc(formatDisplay(end)) : "none") + "</td>" +
                    '<td><button type="button" class="btn btn-sm btn-outline-secondary" data-cs-remove="' + i + '" aria-label="Remove row ' + (i + 1) + '"' + (rows.length <= 1 ? " disabled" : "") + ">&times;</button></td>" +
                    "</tr>" +
                    (errs.length ? '<tr class="table-danger"><td></td><td colspan="8" class="small text-danger">' + errs.map(esc).join("<br>") + "</td></tr>" : "");
            });
            body.innerHTML = html;
            rows.forEach(function (r, i) {
                var cell = body.querySelector('[data-cs-room-cell="' + i + '"]');
                var select = template.content ? template.content.querySelector("select").cloneNode(true) : template.querySelector("select").cloneNode(true);
                select.name = "Rows[" + i + "].DepartmentId";
                select.id = "Rows_" + i + "__DepartmentId";
                select.setAttribute("data-cs-field", "departmentId");
                select.value = r.departmentId || "";
                if (r.departmentId && select.value !== String(r.departmentId)) { select.value = ""; r.departmentId = ""; }
                cell.appendChild(select);
            });
            var th = byId("cs-perrow-head");
            if (th) { th.classList.toggle("d-none", !showPerRow); }
            var submit = byId("cs-submit");
            if (submit) { submit.textContent = "Create " + rows.length + (rows.length === 1 ? " asset" : " assets"); }
            if (qty) { qty.value = rows.length; }
        }

        function refreshPreviews() {
            var ids = rows.map(function (r) { return r.departmentId; }).filter(function (x, i, a) { return x && a.indexOf(x) === i && !previews[x]; });
            if (!ids.length || !previewUrl || !root.fetch) { render(); return; }
            root.fetch(previewUrl + (previewUrl.indexOf("?") >= 0 ? "&" : "?") + "departmentIds=" + encodeURIComponent(ids.join(",")), { credentials: "same-origin", headers: { "Accept": "application/json" } })
                .then(function (res) { return res.ok ? res.json() : null; })
                .then(function (json) {
                    ((json && json.items) || []).forEach(function (p) { previews[String(p.departmentId)] = p; });
                    render();
                })
                .catch(function () { render(); });
        }

        body.addEventListener("change", function (e) {
            var tr = e.target.closest("[data-cs-row]");
            var field = e.target.getAttribute("data-cs-field");
            if (!tr || !field) { return; }
            var i = +tr.getAttribute("data-cs-row");
            rows[i][field] = e.target.value;
            if (field === "departmentId") { refreshPreviews(); } else { render(); }
        });
        body.addEventListener("keydown", function (e) {
            // Scanner-friendly: Enter in a serial box jumps to the next row's serial instead of submitting the form.
            if (e.key !== "Enter" || e.target.getAttribute("data-cs-field") !== "serial") { return; }
            e.preventDefault();
            var tr = e.target.closest("[data-cs-row]");
            var i = +tr.getAttribute("data-cs-row");
            rows[i].serial = e.target.value;
            render();
            var next = body.querySelector('[data-cs-row="' + (i + 1) + '"] [data-cs-field="serial"]');
            if (next) { next.focus(); }
        });
        body.addEventListener("click", function (e) {
            var btn = e.target.closest("[data-cs-remove]");
            if (!btn || rows.length <= 1) { return; }
            rows.splice(+btn.getAttribute("data-cs-remove"), 1);
            rowErrors = {};
            render();
        });

        function applyQuantity() {
            var q = clampQuantity(qty.value);
            if (q < rows.length && needsShrinkConfirm(rows, q, defaults())
                && !root.confirm("Removing rows " + (q + 1) + "-" + rows.length + " drops serials or dates/costs you typed. Continue?")) {
                qty.value = rows.length;
                return;
            }
            rows = resizeRows(rows, q, defaults());
            rowErrors = {};
            refreshPreviews();
        }
        if (qty) { qty.addEventListener("change", applyQuantity); }
        var qtyBtn = byId("cs-apply-qty");
        if (qtyBtn) { qtyBtn.addEventListener("click", applyQuantity); }

        function bindSetAll(buttonId, inputId, field, after) {
            var btn = byId(buttonId);
            if (!btn) { return; }
            btn.addEventListener("click", function () {
                var input = byId(inputId);
                rows = setAll(rows, field, input ? input.value : "");
                if (after) { after(); } else { render(); }
            });
        }
        bindSetAll("cs-setall-room-btn", "cs-setall-room", "departmentId", refreshPreviews);
        bindSetAll("cs-setall-date-btn", "DefaultPurchaseDate", "purchaseDate");
        bindSetAll("cs-setall-cost-btn", "DefaultAcquisitionCost", "cost");

        ["WarrantyLength", "WarrantyUnit", "DefaultPurchaseDate"].forEach(function (id) {
            var el = byId(id);
            if (el) { el.addEventListener("change", render); }
        });
        if (perRow) {
            perRow.addEventListener("change", function () {
                if (perRow.checked) {
                    var d = defaults();
                    rows = rows.map(function (r) {
                        return Object.assign({}, r, { warrantyLength: r.warrantyLength || d.warrantyLength, warrantyUnit: r.warrantyUnit || d.warrantyUnit });
                    });
                }
                render();
            });
        }
        var clearW = byId("cs-warranty-clear");
        if (clearW) {
            clearW.addEventListener("click", function () {
                var len = byId("WarrantyLength");
                if (len) { len.value = ""; }
                rows = setAll(rows, "warrantyLength", "");
                render();
            });
        }

        // Q20: when the type or sub-type changes, depreciation switches to the new sub-type's defaults.
        var subInput = byId("AssetSubTypeId");
        var typeInput = byId("AssetTypeId");
        var deprFor = byId("DepreciationSubTypeId");
        var lastSub = subInput ? subInput.value : "";
        var lastType = typeInput ? typeInput.value : "";
        function resetDepreciation(subId) {
            var method = byId("DepreciationMethod");
            if (method) { method.value = "1"; }
            ["UseCustomDepreciationLife", "UseCustomDepreciationRate"].forEach(function (id) { var el = byId(id); if (el) { el.checked = false; } });
            ["DepreciationLifeMonths", "DepreciationRatePercent"].forEach(function (id) { var el = byId(id); if (el) { el.value = ""; } });
            if (deprFor) { deprFor.value = subId || ""; }
            var note = byId("cs-depr-note");
            if (note) {
                var name = (byId("asset-subtype-display") || {}).textContent || "the new sub-type";
                note.textContent = "Depreciation updated for " + name.trim() + ": straight line, life and rate from its type/category defaults. Salvage value is kept.";
                note.classList.remove("d-none");
            }
        }
        root.setInterval(function () {
            if (!subInput || !typeInput) { return; }
            if (subInput.value !== lastSub || typeInput.value !== lastType) {
                var typeChanged = typeInput.value !== lastType;
                lastSub = subInput.value;
                lastType = typeInput.value;
                if (typeChanged || (deprFor && deprFor.value !== subInput.value)) { resetDepreciation(subInput.value); }
            }
        }, 400);

        form.addEventListener("submit", function () {
            var submit = byId("cs-submit");
            if (submit) {
                submit.disabled = true;
                submit.textContent = "Creating\u2026";
            }
        });

        refreshPreviews();
    }

    if (root.document.readyState === "loading") {
        root.document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})(typeof window !== "undefined" ? window : this);
