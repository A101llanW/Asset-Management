(function (window) {
    "use strict";

    var config = {};
    var queue = [];
    var candidates = [];
    var collapsedDays = {};
    var isPrinting = false;
    var printSession = null;
    var panelEventsBound = false;
    // rel1022a: where the current queue came from (a register batch to reuse, or an earlier batch being reprinted).
    var queueContext = null;
    // 2026-11-12: auto-load (no Load button), 300 ms search debounce, paging, stale-response guard.
    var SEARCH_DEBOUNCE_MS = 300;
    var candidateSeq = 0;
    var candidateController = null;
    var candidatePage = 1;
    var candidateTotal = 0;
    var candidateHasMore = false;
    var candidateTake = 50;
    var searchTimer = null;
    // 2026-11-12: Category > Type > Sub-type type-ahead pickers (AmTypeahead + AmClassificationCascade).
    var classState = null;
    var typeaheads = {};
    // 2026-11-12 (Allan 12:58 EAT): linked Department + Room type-ahead boxes (AmDeptRoomPicker).
    var deptRoom = null;

    function escapeHtml(text) {
        if (!text) {
            return "";
        }

        var div = document.createElement("div");
        div.textContent = text;
        return div.innerHTML;
    }

    function getPanel() {
        return document.querySelector("[data-am-scan-batch-panel]");
    }

    function readConfigFromPanel(panel) {
        if (!panel) {
            return { enabled: false };
        }

        return {
            enabled: true,
            printCandidatesUrl: panel.getAttribute("data-print-candidates-url"),
            labelPrintConfigUrlTemplate: panel.getAttribute("data-label-print-config-url-template"),
            labelZplUrlTemplate: panel.getAttribute("data-label-zpl-url-template"),
            recordPrintUrl: panel.getAttribute("data-print-log-record-url"),
            createBatchUrl: panel.getAttribute("data-print-log-create-batch-url"),
            completeBatchUrl: panel.getAttribute("data-print-log-complete-batch-url"),
            initialBatch: parseJsonAttribute(panel, "data-am-print-initial-batch"),
            classificationSuggestUrl: panel.getAttribute("data-classification-suggest-url"),
            defaultCodeType: panel.getAttribute("data-am-scan-batch-default-code-type") || "Qr",
            printerEnabled: panel.getAttribute("data-am-printer-enabled") === "true",
            printerMode: panel.getAttribute("data-am-printer-mode") || "",
            printerDeviceName: panel.getAttribute("data-am-printer-device-name") || ""
        };
    }

    function parseJsonAttribute(node, name) {
        var raw = node ? node.getAttribute(name) : null;
        if (!raw) {
            return null;
        }
        try {
            return JSON.parse(raw);
        } catch (e) {
            return null;
        }
    }

    // ---- rel1022a: print log (never blocks printing; the server never contacts the printer) ----

    function warnLog(message) {
        if (window.console && window.console.warn) {
            window.console.warn(message);
        }
    }

    function selectedText(selector) {
        var select = document.querySelector(selector);
        if (select && (select.tagName || "").toLowerCase() === "input") {
            // Type-ahead pickers keep the id in a hidden input and the picked name in data-am-name.
            return select.value ? (select.getAttribute("data-am-name") || "").trim() : "";
        }
        if (!select || !select.value || select.selectedIndex < 0) {
            return "";
        }
        return (select.options[select.selectedIndex].text || "").trim();
    }

    function inputValue(selector) {
        var input = document.querySelector(selector);
        return input && input.value ? String(input.value).trim() : "";
    }

    // Human-readable filter used for the queue, stored on the batch ("group/filter used").
    function describeFilters() {
        var parts = [];
        var add = function (label, value) { if (value) { parts.push(label + ": " + value); } };
        add("Purchase order", selectedText("[data-am-scan-batch-po]"));
        add("Department", selectedText("[data-am-scan-batch-dept]"));
        add("Room", selectedText("[data-am-scan-batch-room]"));
        add("Status", selectedText("[data-am-scan-batch-status]"));
        add("Category", selectedText("[data-am-scan-batch-category]"));
        add("Type", selectedText("[data-am-scan-batch-type]"));
        add("Sub-type", selectedText("[data-am-scan-batch-subtype]"));
        add("Search", inputValue("[data-am-scan-batch-search]"));
        var from = inputValue("[data-am-scan-batch-from]");
        var to = inputValue("[data-am-scan-batch-to]");
        if (from || to) {
            parts.push((selectedText("[data-am-scan-batch-date-field]") || "Date") + ": " + (from || "...") + " to " + (to || "..."));
        }
        return parts.join("; ");
    }

    function describeGroup() {
        return selectedText("[data-am-scan-batch-subtype]")
            || selectedText("[data-am-scan-batch-type]")
            || selectedText("[data-am-scan-batch-category]")
            || selectedText("[data-am-scan-batch-po]")
            || selectedText("[data-am-scan-batch-room]")
            || selectedText("[data-am-scan-batch-dept]")
            || "Bulk label print";
    }

    function queueMatchesBatch(items, batch) {
        if (!batch || !batch.itemIds) {
            return false;
        }
        for (var i = 0; i < items.length; i++) {
            if (!batch.itemIds[String(items[i].id)]) {
                return false;
            }
        }
        return items.length > 0;
    }

    // Resolves to { id, isReprint } or null. A failure is logged to the console only; printing goes on.
    function ensurePrintBatch(items, codeType, templateId) {
        if (!window.AmLabelPrintLog || !config.createBatchUrl) {
            return Promise.resolve(null);
        }

        var context = queueContext;
        if (context && context.batchId && queueMatchesBatch(items, context)) {
            return Promise.resolve({ id: context.batchId, isReprint: !!context.isReprint });
        }

        var groupLabel = context && context.groupLabel ? context.groupLabel : describeGroup();
        var filter = context && context.filterDescription ? context.filterDescription : describeFilters();
        return window.AmLabelPrintLog.post(config.createBatchUrl, {
            assetIds: items.map(function (item) { return item.id; }),
            groupLabel: groupLabel,
            filterDescription: filter,
            reprintOfBatchId: context && context.reprintOfBatchId ? context.reprintOfBatchId : "",
            templateId: templateId || "",
            codeType: codeType || ""
        }, getPanel()).then(function (body) {
            return body && body.batch ? { id: body.batch.id, isReprint: !!body.batch.isReprint } : null;
        }).catch(function (error) {
            warnLog("Print batch was not logged: " + (error && error.message ? error.message : error));
            return null;
        });
    }

    function recordPrinted(session, item) {
        if (!session || !window.AmLabelPrintLog || !config.recordPrintUrl) {
            return;
        }
        (session.batchPromise || Promise.resolve(null)).then(function (batch) {
            return window.AmLabelPrintLog.post(config.recordPrintUrl, {
                assetIds: [item.id],
                batchId: batch ? batch.id : "",
                source: "Bulk",
                mode: "Zebra",
                templateId: session.templateId || "",
                codeType: session.codeType || "",
                reprint: batch && batch.isReprint ? "true" : ""
            }, getPanel());
        }).catch(function (error) {
            warnLog("Label print was not logged for " + item.tag + ": " + (error && error.message ? error.message : error));
        });
    }

    function completePrintBatch(session, stoppedEarly, printedCount) {
        if (!session || !session.batchPromise) {
            return;
        }
        session.batchPromise.then(function (batch) {
            if (!batch) {
                return null;
            }
            if (!printedCount) {
                // Nothing came out (printer not ready, stopped at once): retrying reuses this batch record.
                var itemIds = {};
                session.items.forEach(function (item) { itemIds[String(item.id)] = true; });
                queueContext = {
                    batchId: batch.id,
                    isReprint: batch.isReprint,
                    itemIds: itemIds,
                    groupLabel: queueContext && queueContext.groupLabel,
                    filterDescription: queueContext && queueContext.filterDescription
                };
            }
            if (!window.AmLabelPrintLog || !config.completeBatchUrl) {
                return null;
            }
            return window.AmLabelPrintLog.post(config.completeBatchUrl, {
                batchId: batch.id,
                stoppedEarly: stoppedEarly ? "true" : "false"
            }, getPanel());
        }).catch(function (error) {
            warnLog("Print batch completion was not logged: " + (error && error.message ? error.message : error));
        });
    }

    // Loads a batch (from the register, or "Reprint group" in the batch log) into the queue. Never auto-prints.
    function loadBatch(batch, options) {
        if (!batch || isPrinting) {
            return false;
        }
        var reprint = !!(options && options.reprint);
        while (queue.length) {
            removeFromQueue(queue[0].id);
        }
        var itemIds = {};
        (batch.items || []).forEach(function (item) {
            itemIds[String(item.id)] = true;
            addToQueue({ id: item.id, tag: item.tag, name: item.name });
        });
        queueContext = reprint
            ? { reprintOfBatchId: batch.id, groupLabel: batch.groupLabel, filterDescription: batch.filterDescription }
            : { batchId: batch.id, isReprint: !!batch.isReprint, itemIds: itemIds, groupLabel: batch.groupLabel, filterDescription: batch.filterDescription };
        syncActionButtons();
        return true;
    }

    // 2026-11-12: no Code type picker; the panel carries the default (Qr, LabelPrintSupport.BulkPrintDefaultCodeType).
    function getCodeType() {
        return (config && config.defaultCodeType) || "Qr";
    }

    // Saved Label designer template chosen on the panel ("" = active layout).
    function getTemplateId() {
        var panel = getPanel();
        var select = panel ? panel.querySelector("[data-am-scan-batch-template]") : null;
        return select && select.value ? select.value : "";
    }

    function appendTemplateId(url, templateId) {
        if (!url || !templateId) {
            return url;
        }

        return url + (url.indexOf("?") >= 0 ? "&" : "?") + "templateId=" + encodeURIComponent(templateId);
    }

    function buildZplUrl(baseUrl, codeType, templateId) {
        if (window.AssetLabelZebra && typeof window.AssetLabelZebra.buildZplUrl === "function") {
            return window.AssetLabelZebra.buildZplUrl(baseUrl, codeType, templateId);
        }

        if (!baseUrl) {
            return baseUrl;
        }

        var separator = baseUrl.indexOf("?") >= 0 ? "&" : "?";
        return appendTemplateId(baseUrl + separator + "codeType=" + encodeURIComponent(codeType || "Qr"), templateId);
    }

    function resolveUrlTemplate(template, assetId) {
        if (!template) {
            return null;
        }

        return template.replace("__id__", String(assetId));
    }

    function findInQueue(assetId) {
        for (var i = 0; i < queue.length; i++) {
            if (String(queue[i].id) === String(assetId)) {
                return queue[i];
            }
        }

        return null;
    }

    function syncCountBadge() {
        var badge = document.querySelector("[data-am-scan-batch-count]");
        if (badge) {
            badge.textContent = queue.length + " queued";
        }
        // 2026-11-12 15:28 EAT: "Clear queue (N)" in the queue button group.
        var clearCount = document.querySelector("[data-am-scan-batch-clear-count]");
        if (clearCount) {
            clearCount.textContent = String(queue.length);
        }
    }

    function syncPrintControls() {
        var panel = getPanel();
        if (!panel) {
            return;
        }

        var pauseBtn = panel.querySelector("[data-am-scan-batch-pause]");
        var resumeBtn = panel.querySelector("[data-am-scan-batch-resume]");
        var stopBtn = panel.querySelector("[data-am-scan-batch-stop]");
        var isPaused = printSession && printSession.paused;

        if (pauseBtn) {
            pauseBtn.classList.toggle("d-none", !isPrinting || isPaused);
        }
        if (resumeBtn) {
            resumeBtn.classList.toggle("d-none", !isPrinting || !isPaused);
        }
        if (stopBtn) {
            stopBtn.classList.toggle("d-none", !isPrinting);
        }
    }

    function syncActionButtons() {
        var panel = getPanel();
        if (!panel) {
            return;
        }

        var hasCandidates = candidates.length > 0;
        var hasQueue = queue.length > 0;
        var selectAllBtn = panel.querySelector("[data-am-scan-batch-select-all]");
        var addAllBtn = panel.querySelector("[data-am-scan-batch-add-all]");
        var addSelectedBtn = panel.querySelector("[data-am-scan-batch-add-selected]");
        var printSelectedQrBtn = panel.querySelector("[data-am-scan-batch-print-selected-qr]");
        var printBtn = panel.querySelector("[data-am-scan-batch-run-print]");
        var clearBtn = panel.querySelector("[data-am-scan-batch-clear]");

        if (selectAllBtn) {
            selectAllBtn.disabled = !hasCandidates || isPrinting;
        }
        if (addAllBtn) {
            addAllBtn.disabled = !hasCandidates || isPrinting;
        }
        if (addSelectedBtn) {
            addSelectedBtn.disabled = !hasCandidates || isPrinting;
        }
        if (printSelectedQrBtn) {
            printSelectedQrBtn.disabled = !hasCandidates || isPrinting;
        }
        if (printBtn) {
            printBtn.disabled = !hasQueue || isPrinting;
        }
        if (clearBtn) {
            clearBtn.disabled = !hasQueue || isPrinting;
        }

        syncPrintControls();
    }

    function renderQueue() {
        var list = document.querySelector("[data-am-scan-batch-queue]");
        if (!list) {
            return;
        }

        if (!queue.length) {
            list.innerHTML = '<li class="text-muted small" data-am-scan-batch-queue-empty>No labels queued yet.</li>';
            syncCountBadge();
            syncActionButtons();
            return;
        }

        list.innerHTML = queue.map(function (item) {
            return (
                '<li class="d-flex align-items-center justify-content-between gap-2 py-1 border-bottom border-light">' +
                '<span class="small"><span class="am-tag-pill am-tag-pill--sm me-1">' + escapeHtml(item.tag) + "</span>" +
                escapeHtml(item.name) + "</span>" +
                '<button type="button" class="btn btn-sm btn-link text-danger p-0" data-am-scan-batch-remove="' + item.id + '" aria-label="Remove from queue">&times;</button>' +
                "</li>"
            );
        }).join("");

        syncCountBadge();
        syncActionButtons();
    }

    function hasActiveCandidateFilter() {
        var selectors = ["[data-am-scan-batch-dept]", "[data-am-scan-batch-room]", "[data-am-scan-batch-category]", "[data-am-scan-batch-type]",
            "[data-am-scan-batch-subtype]", "[data-am-scan-batch-status]", "[data-am-scan-batch-search]", "[data-am-scan-batch-po]",
            "[data-am-scan-batch-from]", "[data-am-scan-batch-to]"];
        for (var i = 0; i < selectors.length; i++) {
            var el = document.querySelector(selectors[i]);
            if (el && el.value && String(el.value).trim()) {
                return true;
            }
        }
        return false;
    }

    function escapeAttr(value) {
        return String(value == null ? "" : value).replace(/&/g, "&amp;").replace(/"/g, "&quot;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
    }

    function renderCandidates() {
        var host = document.querySelector("[data-am-scan-batch-candidates]");
        if (!host) {
            return;
        }

        if (!candidates.length) {
            // 2026-11-12 16:11 EAT (Allan): "No assets match these filters" + Clear filters when a filter or search is set;
            // "No assets yet" only when nothing is filtered. Clear filters reloads the page without any query (no print).
            if (hasActiveCandidateFilter()) {
                host.innerHTML = '<div class="am-scan-batch-empty" data-am-scan-batch-empty="filtered"><p class="fw-semibold mb-1">No assets match these filters</p>'
                    + '<p class="text-muted small mb-2">Nothing matches the current search and filters.</p>'
                    + '<a class="btn btn-sm btn-outline-primary" data-am-scan-batch-clear-filters href="' + escapeAttr(window.location.pathname) + '">Clear filters</a></div>';
            } else {
                host.innerHTML = '<div class="am-scan-batch-empty" data-am-scan-batch-empty="none"><p class="fw-semibold mb-1">No assets yet</p>'
                    + '<p class="text-muted small mb-0">Start by creating your first asset record; it will show here for label printing.</p></div>';
            }
            syncActionButtons();
            return;
        }

        // rel1014a: group by registration day (EAT), keeping the server order (newest first by default).
        var groups = [];
        var groupIndex = {};
        candidates.forEach(function (asset) {
            var key = asset.dayKey || "unknown";
            if (!Object.prototype.hasOwnProperty.call(groupIndex, key)) {
                groupIndex[key] = groups.length;
                groups.push({ key: key, label: asset.dayLabel || (key === "unknown" ? "Entry date unknown" : key), items: [] });
            }
            groups[groupIndex[key]].items.push(asset);
        });

        var bodies = groups.map(function (group) {
            var collapsed = !!collapsedDays[group.key];
            var safeKey = escapeHtml(group.key);
            var header =
                '<tr class="am-scan-batch-day-header bg-light" data-am-scan-batch-day-header="' + safeKey + '">' +
                '<td class="ps-3"><input type="checkbox" class="form-check-input" data-am-scan-batch-day-select="' + safeKey + '" aria-label="Select all assets registered on ' + escapeHtml(group.label) + '" /></td>' +
                '<td colspan="8"><button type="button" class="btn btn-sm btn-link p-0 text-decoration-none fw-semibold" data-am-scan-batch-day-toggle="' + safeKey + '" aria-expanded="' + (collapsed ? "false" : "true") + '">' +
                '<span class="am-scan-batch-day-caret" aria-hidden="true">' + (collapsed ? "&#9656;" : "&#9662;") + '</span> Registered ' + escapeHtml(group.label) +
                '</button> <span class="text-muted small">(' + group.items.length + (group.items.length === 1 ? " asset" : " assets") + ')</span></td></tr>';
            return '<tbody data-am-scan-batch-day-group="' + safeKey + '">' + header + group.items.map(function (asset) { return renderCandidateRow(asset, group.key, collapsed); }).join("") + "</tbody>";
        }).join("");

        host.innerHTML =
            '<div class="table-responsive"><table class="table table-hover align-middle mb-0">' +
            '<thead><tr class="bg-light" style="font-size:0.82rem;">' +
            '<th class="ps-3"><input type="checkbox" class="form-check-input" data-am-scan-batch-candidate-master aria-label="Select all loaded" /></th>' +
            "<th>Tag</th><th>Name</th><th>Department</th><th>Status</th><th>Entered</th><th>Last assigned</th><th>Last activity</th><th class=\"pe-3 text-end\">Action</th>" +
            "</tr></thead>" + bodies + "</table></div>";

        syncSelectionStates();
        syncActionButtons();
    }

    function renderCandidateRow(asset, dayKey, collapsed) {
            var inQueue = !!findInQueue(asset.id);
            return (
                '<tr class="border-bottom border-light' + (collapsed ? " d-none" : "") + '" data-am-scan-batch-day-row="' + escapeHtml(dayKey) + '">' +
                '<td class="ps-3"><input type="checkbox" class="form-check-input" data-am-scan-batch-candidate-id="' + asset.id + '" data-am-scan-batch-day="' + escapeHtml(dayKey) + '"' +
                (inQueue ? " checked disabled" : "") + " /></td>" +
                '<td><span class="am-tag-pill am-tag-pill--sm">' + escapeHtml(asset.tag) + "</span></td>" +
                '<td class="fw-semibold text-dark">' + escapeHtml(asset.name) + "</td>" +
                '<td class="text-muted small">' + escapeHtml(asset.department || "") + "</td>" +
                '<td><span class="badge rounded-pill bg-light border text-secondary">' + escapeHtml(asset.status || "") + "</span></td>" +
                '<td class="text-muted small text-nowrap">' + escapeHtml(asset.enteredAt || "-") + "</td>" +
                '<td class="text-muted small text-nowrap">' + escapeHtml(asset.lastAssignedAt || "-") + "</td>" +
                '<td class="text-muted small text-nowrap">' + escapeHtml(asset.lastActivityAt || "-") + "</td>" +
                '<td class="text-end pe-3">' +
                (inQueue
                    ? '<span class="small text-success">Queued</span>'
                    : '<button type="button" class="btn btn-sm btn-outline-primary" data-am-scan-batch-add-one="' + asset.id + '">Add</button>') +
                "</td></tr>"
            );
    }

    // Tri-state: a day header (and the master box) is checked when every selectable row is checked,
    // indeterminate when some are, unchecked when none are. Rows already queued are disabled and ignored.
    function triState(boxes) {
        var total = 0;
        var checked = 0;
        for (var i = 0; i < boxes.length; i++) {
            if (boxes[i].disabled) {
                continue;
            }
            total++;
            if (boxes[i].checked) {
                checked++;
            }
        }
        return { total: total, checked: checked };
    }

    function applyTriState(box, state) {
        if (!box) {
            return;
        }
        box.indeterminate = state.checked > 0 && state.checked < state.total;
        box.checked = state.total > 0 && state.checked === state.total;
        box.disabled = state.total === 0;
    }

    function syncSelectionStates() {
        var host = document.querySelector("[data-am-scan-batch-candidates]");
        if (!host) {
            return;
        }
        var dayBoxes = host.querySelectorAll("[data-am-scan-batch-day-select]");
        for (var i = 0; i < dayBoxes.length; i++) {
            var key = dayBoxes[i].getAttribute("data-am-scan-batch-day-select");
            applyTriState(dayBoxes[i], triState(rowBoxesForDay(host, key)));
        }
        applyTriState(host.querySelector("[data-am-scan-batch-candidate-master]"), triState(host.querySelectorAll("[data-am-scan-batch-candidate-id]")));
    }

    function rowBoxesForDay(scope, key) {
        var all = scope.querySelectorAll("[data-am-scan-batch-candidate-id]");
        var out = [];
        for (var i = 0; i < all.length; i++) {
            if (all[i].getAttribute("data-am-scan-batch-day") === key) {
                out.push(all[i]);
            }
        }
        return out;
    }

    function setDayCollapsed(scope, key, collapsed) {
        collapsedDays[key] = collapsed;
        var rows = scope.querySelectorAll("[data-am-scan-batch-day-row]");
        for (var i = 0; i < rows.length; i++) {
            if (rows[i].getAttribute("data-am-scan-batch-day-row") === key) {
                rows[i].classList.toggle("d-none", collapsed);
            }
        }
        var toggles = scope.querySelectorAll("[data-am-scan-batch-day-toggle]");
        for (var j = 0; j < toggles.length; j++) {
            if (toggles[j].getAttribute("data-am-scan-batch-day-toggle") === key) {
                toggles[j].setAttribute("aria-expanded", collapsed ? "false" : "true");
                var caret = toggles[j].querySelector(".am-scan-batch-day-caret");
                if (caret) {
                    caret.innerHTML = collapsed ? "&#9656;" : "&#9662;";
                }
            }
        }
    }

    function normalizeAsset(raw) {
        var id = raw.Id || raw.id || raw.AssetId || raw.assetId;
        return {
            id: id,
            tag: raw.AssetTag || raw.assetTag || raw.tag,
            name: raw.AssetName || raw.assetName || raw.name,
            department: raw.DepartmentName || raw.departmentName || raw.department || "",
            status: raw.Status || raw.status || "",
            enteredAt: raw.EnteredAt || raw.enteredAt || "",
            lastAssignedAt: raw.LastAssignedAt || raw.lastAssignedAt || "",
            lastActivityAt: raw.LastActivityAt || raw.lastActivityAt || "",
            dayKey: raw.EntryDay || raw.entryDay || "unknown",
            dayLabel: raw.EntryDayLabel || raw.entryDayLabel || "",
            labelZplUrl: raw.LabelZplUrl || raw.labelZplUrl || resolveUrlTemplate(config.labelZplUrlTemplate, id)
        };
    }

    function addToQueue(asset) {
        if (!asset || !asset.id || findInQueue(asset.id)) {
            return false;
        }

        queue.push({
            id: asset.id,
            tag: asset.tag,
            name: asset.name,
            labelZplUrl: asset.labelZplUrl || resolveUrlTemplate(config.labelZplUrlTemplate, asset.id)
        });
        renderQueue();
        renderCandidates();
        markSearchResultQueued(asset.id);
        return true;
    }

    function removeFromQueue(assetId) {
        queue = queue.filter(function (item) {
            return String(item.id) !== String(assetId);
        });
        renderQueue();
        renderCandidates();
        unmarkSearchResultQueued(assetId);
    }

    function markSearchResultQueued(assetId) {
        var checkbox = document.querySelector('[data-am-scan-search-id="' + assetId + '"]');
        if (checkbox) {
            checkbox.checked = true;
            checkbox.disabled = true;
        }

        var addBtn = document.querySelector('[data-am-scan-search-add="' + assetId + '"]');
        if (addBtn) {
            addBtn.textContent = "Queued";
            addBtn.disabled = true;
            addBtn.classList.remove("btn-outline-primary");
            addBtn.classList.add("btn-outline-success");
        }
    }

    function unmarkSearchResultQueued(assetId) {
        var checkbox = document.querySelector('[data-am-scan-search-id="' + assetId + '"]');
        if (checkbox) {
            checkbox.checked = false;
            checkbox.disabled = false;
        }

        var addBtn = document.querySelector('[data-am-scan-search-add="' + assetId + '"]');
        if (addBtn) {
            addBtn.textContent = "Queue";
            addBtn.disabled = false;
            addBtn.classList.remove("btn-outline-success");
            addBtn.classList.add("btn-outline-primary");
        }
    }

    function getSelectedCandidateIds() {
        var ids = [];
        var checkboxes = document.querySelectorAll("[data-am-scan-batch-candidate-id]");
        for (var i = 0; i < checkboxes.length; i++) {
            if (checkboxes[i].checked && !checkboxes[i].disabled) {
                ids.push(checkboxes[i].getAttribute("data-am-scan-batch-candidate-id"));
            }
        }
        return ids;
    }

    function formatInputDate(date) {
        var month = String(date.getMonth() + 1);
        var day = String(date.getDate());
        return date.getFullYear() + "-" + (month.length < 2 ? "0" + month : month) + "-" + (day.length < 2 ? "0" + day : day);
    }

    // Presets use the browser's calendar day; the server reads the dates as EAT days.
    function applyDatePreset(preset) {
        var fromInput = document.querySelector("[data-am-scan-batch-from]");
        var toInput = document.querySelector("[data-am-scan-batch-to]");
        if (!fromInput || !toInput) {
            return;
        }

        if (preset === "clear") {
            fromInput.value = "";
            toInput.value = "";
            return;
        }

        var today = new Date();
        var from = new Date(today.getFullYear(), today.getMonth(), today.getDate());
        var days = preset === "today" ? 1 : parseInt(preset, 10);
        if (days > 1) {
            from.setDate(from.getDate() - (days - 1));
        }
        fromInput.value = formatInputDate(from);
        toInput.value = formatInputDate(today);
    }

    function queueSelectedCandidates() {
        var ids = getSelectedCandidateIds();
        for (var j = 0; j < ids.length; j++) {
            for (var k = 0; k < candidates.length; k++) {
                if (String(candidates[k].id) === String(ids[j])) {
                    addToQueue(candidates[k]);
                    break;
                }
            }
        }
        return ids.length;
    }

    function loadCandidates(options) {
        options = options || {};
        if (searchTimer) {
            clearTimeout(searchTimer);
            searchTimer = null;
        }
        candidatePage = options.page && options.page > 0 ? options.page : 1;
        if (!config.printCandidatesUrl) {
            var host = document.querySelector("[data-am-scan-batch-candidates]");
            if (host) {
                host.innerHTML = '<p class="text-danger small mb-0">Batch print is not configured for this page.</p>';
            }
            return;
        }

        var dept = document.querySelector("[data-am-scan-batch-dept]");
        var status = document.querySelector("[data-am-scan-batch-status]");
        var search = document.querySelector("[data-am-scan-batch-search]");
        var params = [];

        if (dept && dept.value) {
            params.push("departmentId=" + encodeURIComponent(dept.value));
            var includeSub = document.querySelector("[data-am-scan-batch-include-sub]");
            params.push("includeSubDepartments=" + (includeSub && !includeSub.checked ? "false" : "true"));
        }
        // Room box: that room only (Room empty = the whole department, as above).
        var room = document.querySelector("[data-am-scan-batch-room]");
        if (room && room.value) {
            params.push("roomId=" + encodeURIComponent(room.value));
        }

        // Category > type > sub-type (AND with every other filter, applied server-side).
        var category = document.querySelector("[data-am-scan-batch-category]");
        var assetType = document.querySelector("[data-am-scan-batch-type]");
        var subType = document.querySelector("[data-am-scan-batch-subtype]");
        if (category && category.value) {
            params.push("categoryId=" + encodeURIComponent(category.value));
        }
        if (assetType && assetType.value) {
            params.push("assetTypeId=" + encodeURIComponent(assetType.value));
        }
        if (subType && subType.value) {
            params.push("assetSubTypeId=" + encodeURIComponent(subType.value));
        }
        if (status && status.value) {
            params.push("status=" + encodeURIComponent(status.value));
        }
        if (search && search.value.trim()) {
            params.push("search=" + encodeURIComponent(search.value.trim()));
        }

        var po = document.querySelector("[data-am-scan-batch-po]");
        if (po && po.value) {
            params.push("purchaseId=" + encodeURIComponent(po.value));
        }

        var sortSelect = document.querySelector("[data-am-scan-batch-sort]");
        if (sortSelect && sortSelect.value) {
            var sortParts = sortSelect.value.split("|");
            params.push("sort=" + encodeURIComponent(sortParts[0]));
            if (sortParts[1]) {
                params.push("direction=" + encodeURIComponent(sortParts[1]));
            }
        }

        var dateField = document.querySelector("[data-am-scan-batch-date-field]");
        var fromInput = document.querySelector("[data-am-scan-batch-from]");
        var toInput = document.querySelector("[data-am-scan-batch-to]");
        var datePrefix = dateField && dateField.value === "assigned" ? "assigned" : "created";
        if (fromInput && fromInput.value) {
            params.push(datePrefix + "From=" + encodeURIComponent(fromInput.value));
        }
        if (toInput && toInput.value) {
            params.push(datePrefix + "To=" + encodeURIComponent(toInput.value));
        }

        var takeInput = document.querySelector("[data-am-scan-batch-take]");
        var take = takeInput ? parseInt(takeInput.value, 10) : 100;
        if (!take || take < 1) {
            take = 50;
        }
        candidateTake = Math.min(take, 100);
        params.push("take=" + candidateTake);
        params.push("page=" + candidatePage);

        var url = config.printCandidatesUrl + (params.length ? "?" + params.join("&") : "");
        var host = document.querySelector("[data-am-scan-batch-candidates]");
        if (host) {
            host.setAttribute("aria-busy", "true");
            if (!candidates.length) {
                host.innerHTML = '<p class="text-muted small mb-0">Loading assets...</p>';
            } else {
                host.classList.add("am-live-filter-loading");
            }
        }

        // Only the newest request may update the list: abort the previous one and drop late answers.
        var seq = ++candidateSeq;
        if (candidateController && typeof candidateController.abort === "function") {
            try { candidateController.abort(); } catch (e) { /* ignore */ }
        }
        candidateController = typeof AbortController !== "undefined" ? new AbortController() : null;
        var fetchOptions = {
            credentials: "same-origin",
            cache: "no-store",
            headers: {
                Accept: "application/json",
                "X-Requested-With": "XMLHttpRequest"
            }
        };
        if (candidateController) {
            fetchOptions.signal = candidateController.signal;
        }

        return fetch(url, fetchOptions)
            .then(function (response) {
                var contentType = response.headers.get("content-type") || "";
                if (!response.ok) {
                    if (response.status === 400 && contentType.indexOf("application/json") >= 0) {
                        return response.json().then(function (body) {
                            throw new Error(body && body.Error ? body.Error : "Invalid filter.");
                        });
                    }
                    throw new Error("Unable to load assets (HTTP " + response.status + ").");
                }
                if (contentType.indexOf("application/json") === -1) {
                    throw new Error("Unexpected response while loading assets.");
                }
                return response.json();
            })
            .then(function (data) {
                if (seq !== candidateSeq) {
                    return; // stale: a newer filter/search request has been sent
                }
                var assets = data.Assets || data.assets || [];
                candidates = assets.map(normalizeAsset);
                candidateTotal = data.TotalCount || 0;
                candidateHasMore = !!data.HasMore;
                candidatePage = data.Page || candidatePage;
                finishCandidateLoad(host);
                renderCandidates();
                renderPager();
            })
            .catch(function (error) {
                if (error && error.name === "AbortError") {
                    return;
                }
                if (seq !== candidateSeq) {
                    return;
                }
                finishCandidateLoad(host);
                candidates = [];
                candidateTotal = 0;
                candidateHasMore = false;
                renderPager();
                if (host) {
                    host.innerHTML = '<p class="text-danger small mb-0">' +
                        escapeHtml(error && error.message ? error.message : "Unable to load assets. Try again.") +
                        "</p>";
                }
                syncActionButtons();
            });
    }

    function finishCandidateLoad(host) {
        if (host) {
            host.setAttribute("aria-busy", "false");
            host.classList.remove("am-live-filter-loading");
        }
    }

    // Paging: "Showing 51-100 of 230" with Previous / Next (server-side pages of `take` rows).
    function renderPager() {
        var pager = document.querySelector("[data-am-scan-batch-pager]");
        if (!pager) {
            return;
        }
        if (!candidateTotal || (!candidateHasMore && candidatePage <= 1)) {
            pager.innerHTML = candidateTotal ? '<span class="text-muted">' + candidateTotal + (candidateTotal === 1 ? " asset" : " assets") + "</span>" : "";
            return;
        }
        var first = (candidatePage - 1) * candidateTake + 1;
        var last = first + candidates.length - 1;
        pager.innerHTML =
            '<span class="text-muted">Showing ' + first + "-" + last + " of " + candidateTotal + "</span>" +
            '<span class="d-flex gap-1">' +
            '<button type="button" class="btn btn-sm btn-outline-secondary" data-am-scan-batch-page="' + (candidatePage - 1) + '"' + (candidatePage <= 1 ? " disabled" : "") + ">Previous</button>" +
            '<button type="button" class="btn btn-sm btn-outline-secondary" data-am-scan-batch-page="' + (candidatePage + 1) + '"' + (candidateHasMore ? "" : " disabled") + ">Next</button>" +
            "</span>";
    }

    function scheduleSearchLoad() {
        if (searchTimer) {
            clearTimeout(searchTimer);
        }
        searchTimer = setTimeout(function () {
            searchTimer = null;
            loadCandidates({ page: 1 });
        }, SEARCH_DEBOUNCE_MS);
    }

    // ---- 2026-11-12: Check printer (status query only; see label-printer-check.js) ----

    function setPrinterCheckResult(result, busy) {
        var node = document.querySelector("[data-am-scan-batch-printer-check-result]");
        if (!node) {
            return;
        }
        // 2026-11-12 15:28 EAT (Allan): status pill (green Connected / red Not found / amber Offline) with a short
        // detail; the full message is the tooltip (AmLabelPrinterCheck.renderPill).
        if (window.AmLabelPrinterCheck && typeof window.AmLabelPrinterCheck.renderPill === "function") {
            window.AmLabelPrinterCheck.renderPill(node, result, busy);
            return;
        }
        node.textContent = busy ? "Checking printer..." : (result.label || result.state);
        node.setAttribute("data-am-printer-check-state", busy ? "Checking" : (result.state || ""));
    }

    function checkPrinter() {
        if (!window.AmLabelPrinterCheck) {
            return Promise.resolve({ state: "Offline", message: "Printer check is unavailable on this page." });
        }
        if (!config.printerEnabled || config.printerMode !== "ZebraBrowserPrint") {
            var off = { state: "NotConfigured", label: "Not set up", message: "Zebra Browser Print printing is not enabled under Settings > Label printer, so there is nothing to check." };
            setPrinterCheckResult(off, false);
            return Promise.resolve(off);
        }
        setPrinterCheckResult(null, true);
        var ensure = window.AssetLabelZebra && typeof window.AssetLabelZebra.loadBrowserPrint === "function"
            ? Promise.resolve()
            : (window.AssetLabelZebraEnsure ? window.AssetLabelZebraEnsure() : Promise.resolve());
        return ensure
            .catch(function () { return null; })
            .then(function () {
                return window.AmLabelPrinterCheck.check({
                    loadBrowserPrint: window.AssetLabelZebra && window.AssetLabelZebra.loadBrowserPrint,
                    deviceName: config.printerDeviceName
                });
            })
            .then(function (result) {
                setPrinterCheckResult(result, false);
                return result;
            });
    }

    function setProgress(current, total, message, options) {
        var wrap = document.querySelector("[data-am-scan-batch-progress]");
        var text = document.querySelector("[data-am-scan-batch-progress-text]");
        var count = document.querySelector("[data-am-scan-batch-progress-count]");
        var bar = document.querySelector("[data-am-scan-batch-progress-bar]");
        var opts = options || {};

        if (!wrap) {
            return;
        }

        if (total <= 0) {
            wrap.classList.add("d-none");
            return;
        }

        wrap.classList.remove("d-none");
        if (text) {
            text.textContent = message || "Printing...";
        }
        if (count) {
            count.textContent = current + " / " + total;
        }
        if (bar) {
            bar.style.width = Math.round((current / total) * 100) + "%";
            if (opts.paused) {
                bar.classList.remove("progress-bar-animated");
            } else {
                bar.classList.add("progress-bar-animated");
            }
        }
    }

    function waitIfPaused(session) {
        if (!session || session.stopped || !session.paused) {
            return Promise.resolve();
        }

        return new Promise(function (resolve) {
            session.pauseWaiters.push(resolve);
        });
    }

    function resumePausedPrint() {
        if (!printSession) {
            return;
        }

        printSession.paused = false;
        var waiters = printSession.pauseWaiters.slice();
        printSession.pauseWaiters = [];
        for (var i = 0; i < waiters.length; i++) {
            waiters[i]();
        }

        setProgress(printSession.index, printSession.total, "Printing next label...");
        syncPrintControls();
    }

    function pausePrint() {
        if (!printSession || printSession.paused || printSession.stopped) {
            return;
        }

        printSession.paused = true;
        setProgress(printSession.index, printSession.total, "Paused \u2014 resume to continue.", { paused: true });
        syncPrintControls();
    }

    function stopPrint() {
        if (!printSession) {
            return;
        }

        printSession.stopped = true;
        printSession.paused = false;
        resumePausedPrint();
    }

    function finishPrintSession(stoppedEarly) {
        var session = printSession;
        var printedCount = session ? session.index : 0;
        var total = session ? session.total : 0;
        var printerConfig = session ? session.printerConfig : null;

        printSession = null;
        isPrinting = false;
        completePrintBatch(session, stoppedEarly || printedCount < total, printedCount);
        if (printedCount > 0) {
            // The run used up its context: the next run is a new batch (each asset is still marked as a reprint
            // on the server when it was printed before).
            queueContext = null;
        }

        if (stoppedEarly && printedCount < total) {
            setProgress(printedCount, total, "Stopped after " + printedCount + " of " + total + " labels.");
        } else if (printedCount >= total && total > 0) {
            setProgress(total, total, "Print queue complete.");
        } else {
            setProgress(0, 0, "");
        }

        syncActionButtons();

        if (window.AssetLabelZebra && window.AssetLabelZebra.pollPrinterStatus && printerConfig) {
            window.AssetLabelZebra.pollPrinterStatus(getPanel(), printerConfig);
        }
    }

    function fetchZpl(url) {
        return fetch(url, { credentials: "same-origin" }).then(function (response) {
            if (!response.ok) {
                throw new Error("Unable to load label data.");
            }
            return response.text();
        });
    }

    function fetchPrinterConfig(templateId) {
        if (!queue.length || !config.labelPrintConfigUrlTemplate) {
            return Promise.reject(new Error("Print queue is empty."));
        }

        if (!window.AssetLabelZebra || typeof window.AssetLabelZebra.fetchPrinterConfig !== "function") {
            return Promise.reject(new Error("Zebra print module is unavailable."));
        }

        var configUrl = appendTemplateId(resolveUrlTemplate(config.labelPrintConfigUrlTemplate, queue[0].id), templateId);
        return window.AssetLabelZebra.fetchPrinterConfig(configUrl);
    }

    function printQueue() {
        if (!queue.length || isPrinting || printQueue._checking) {
            return;
        }

        if (!window.AssetLabelZebra || typeof window.AssetLabelZebra.printZplDirectly !== "function") {
            if (window.AssetLabelZebraEnsure && !printQueue._loading) {
                printQueue._loading = true;
                window.AssetLabelZebraEnsure()
                    .then(function () {
                        printQueue._loading = false;
                        printQueue();
                    })
                    .catch(function (err) {
                        printQueue._loading = false;
                        window.alert((err && err.message) ? err.message : "Zebra print module is unavailable.");
                    });
                return;
            }
            window.alert("Zebra print module is unavailable.");
            return;
        }

        // 2026-11-12: run Check printer once before a print run (status query only). If the printer is not listed,
        // ask before printing; the user can still go ahead (Browser Print may list it by the time the job starts).
        if (!printQueue._prechecked && window.AmLabelPrinterCheck && config.printerEnabled && config.printerMode === "ZebraBrowserPrint") {
            printQueue._checking = true;
            checkPrinter().then(function (result) {
                printQueue._checking = false;
                if (result && result.state !== "Connected" && result.state !== "NotConfigured"
                    && !window.confirm((result.message || "The printer was not found.") + "\n\nPrint anyway?")) {
                    return;
                }
                printQueue._prechecked = true;
                try {
                    printQueue();
                } finally {
                    printQueue._prechecked = false;
                }
            });
            return;
        }

        isPrinting = true;
        syncActionButtons();

        var codeType = getCodeType();
        // One template for the whole run (picked once, even if the picker changes mid-print).
        var templateId = getTemplateId();
        var items = queue.slice();
        var total = items.length;

        printSession = {
            items: items,
            total: total,
            index: 0,
            printerConfig: null,
            codeType: codeType,
            templateId: templateId,
            paused: false,
            stopped: false,
            pauseWaiters: []
        };
        // rel1022a: one batch record per print run (reuses a batch sent from the register).
        printSession.batchPromise = ensurePrintBatch(items, codeType, templateId);

        setProgress(0, total, "Preparing printer...");

        fetchPrinterConfig(templateId)
            .then(function (printerConfig) {
                if (!printSession) {
                    return;
                }

                if (!printerConfig || !printerConfig.enabled || printerConfig.mode !== "ZebraBrowserPrint") {
                    throw new Error("Zebra Browser Print is not enabled. Configure it under Settings.");
                }

                printSession.printerConfig = printerConfig;

                function printNext() {
                    if (!printSession || printSession.stopped) {
                        finishPrintSession(true);
                        return Promise.resolve();
                    }

                    if (printSession.index >= printSession.total) {
                        finishPrintSession(false);
                        return Promise.resolve();
                    }

                    return waitIfPaused(printSession).then(function () {
                        if (!printSession || printSession.stopped) {
                            finishPrintSession(true);
                            return;
                        }

                        var item = printSession.items[printSession.index];
                        var currentSession = printSession;
                        setProgress(printSession.index, printSession.total, "Printing " + item.tag + "...");
                        var zplUrl = buildZplUrl(item.labelZplUrl, printSession.codeType, printSession.templateId);

                        return fetchZpl(zplUrl)
                            .then(function (zpl) {
                                if (!printSession || printSession.stopped) {
                                    finishPrintSession(true);
                                    return;
                                }

                                return window.AssetLabelZebra.printZplDirectly(zpl, printSession.printerConfig);
                            })
                            .then(function () {
                                if (!printSession || printSession.stopped) {
                                    finishPrintSession(true);
                                    return;
                                }

                                recordPrinted(currentSession, item);
                                removeFromQueue(item.id);
                                printSession.index += 1;
                                setProgress(
                                    printSession.index,
                                    printSession.total,
                                    printSession.index >= printSession.total ? "Print queue complete." : "Printing next label..."
                                );
                                return printNext();
                            });
                    });
                }

                return printNext();
            })
            .catch(function (error) {
                finishPrintSession(true);
                window.alert(error && error.message ? error.message : "Batch print failed.");
            });
    }

    function handlePanelClick(event) {
        var target = event.target;
        if (!target || !target.closest) {
            return;
        }

        var panel = target.closest("[data-am-scan-batch-panel]");
        if (!panel) {
            return;
        }

        var clickTarget = target.closest("[data-am-scan-batch-check-printer], [data-am-scan-batch-class-clear], [data-am-scan-batch-page], [data-am-scan-batch-select-all], [data-am-scan-batch-add-all], [data-am-scan-batch-add-selected], [data-am-scan-batch-print-selected-qr], [data-am-scan-batch-preset], [data-am-scan-batch-run-print], [data-am-scan-batch-pause], [data-am-scan-batch-resume], [data-am-scan-batch-stop], [data-am-scan-batch-clear], [data-am-scan-batch-add-one], [data-am-scan-batch-remove], [data-am-scan-batch-day-toggle]");
        if (!clickTarget) {
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-check-printer]")) {
            if (!printQueue._checking) {
                checkPrinter();
            }
            return;
        }

        var clearLevel = clickTarget.getAttribute("data-am-scan-batch-class-clear");
        if (clearLevel) {
            clearClassification(clearLevel);
            return;
        }

        var pageTo = clickTarget.getAttribute("data-am-scan-batch-page");
        if (pageTo) {
            loadCandidates({ page: parseInt(pageTo, 10) || 1 });
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-select-all]")) {
            var master = panel.querySelector("[data-am-scan-batch-candidate-master]");
            if (master) {
                master.checked = true;
            }
            var boxes = panel.querySelectorAll("[data-am-scan-batch-candidate-id]");
            for (var i = 0; i < boxes.length; i++) {
                if (!boxes[i].disabled) {
                    boxes[i].checked = true;
                }
            }
            syncSelectionStates();
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-add-all]")) {
            for (var n = 0; n < candidates.length; n++) {
                addToQueue(candidates[n]);
            }
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-add-selected]")) {
            queueSelectedCandidates();
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-print-selected-qr]")) {
            if (!queueSelectedCandidates() && !queue.length) {
                window.alert("Select at least one asset first.");
                return;
            }
            printQueue(); // labels are QR (the default code type)
            return;
        }

        var dayToggle = clickTarget.getAttribute("data-am-scan-batch-day-toggle");
        if (dayToggle !== null) {
            setDayCollapsed(panel, dayToggle, !collapsedDays[dayToggle]);
            return;
        }

        var preset = clickTarget.getAttribute("data-am-scan-batch-preset");
        if (preset) {
            applyDatePreset(preset);
            loadCandidates({ page: 1 });
            return;
        }

        var addOneId = clickTarget.getAttribute("data-am-scan-batch-add-one");
        if (addOneId) {
            for (var m = 0; m < candidates.length; m++) {
                if (String(candidates[m].id) === String(addOneId)) {
                    addToQueue(candidates[m]);
                    break;
                }
            }
            return;
        }

        var removeId = clickTarget.getAttribute("data-am-scan-batch-remove");
        if (removeId) {
            removeFromQueue(removeId);
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-run-print]")) {
            printQueue();
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-pause]")) {
            pausePrint();
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-resume]")) {
            resumePausedPrint();
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-stop]")) {
            stopPrint();
            return;
        }

        if (clickTarget.matches("[data-am-scan-batch-clear]")) {
            while (queue.length) {
                removeFromQueue(queue[0].id);
            }
            queueContext = null;
        }
    }

    // 2026-11-12: Category > Type > Sub-type type-ahead pickers. Suggestions come from AssetLabels/ClassificationSuggest
    // (company-scoped); the cascade rules live in classification-cascade.js. The chosen ids sit in hidden inputs
    // ([data-am-scan-batch-category] / -type / -subtype) that loadCandidates sends as categoryId / assetTypeId / assetSubTypeId.
    var CLASS_LEVELS = [
        { key: "category", attr: "category", level: "category" },
        { key: "type", attr: "type", level: "type" },
        { key: "subType", attr: "subtype", level: "subtype" }
    ];

    function describeClassItem(key, item) {
        var category = item.CategoryName || item.categoryName;
        var type = item.TypeName || item.typeName;
        if (key === "type") {
            return category ? "in " + category : "";
        }
        if (key === "subType") {
            return [category, type].filter(function (x) { return !!x; }).join(" > ");
        }
        return "";
    }

    function syncClassificationInputs(panel) {
        panel = panel || getPanel();
        if (!panel || !classState) {
            return;
        }
        CLASS_LEVELS.forEach(function (entry) {
            var value = classState[entry.key];
            var hidden = panel.querySelector("[data-am-scan-batch-" + entry.attr + "]");
            if (hidden) {
                hidden.value = value ? value.id : "";
                if (value) {
                    hidden.setAttribute("data-am-name", value.name || "");
                } else {
                    hidden.removeAttribute("data-am-name");
                }
            }
            var picker = typeaheads[entry.key];
            if (picker) {
                picker.setValue(value ? { Id: value.id, Name: value.name } : null);
            }
        });
    }

    function classificationKey() {
        var f = classState && window.AmClassificationCascade ? window.AmClassificationCascade.filterParams(classState) : {};
        return [f.categoryId || "", f.assetTypeId || "", f.assetSubTypeId || ""].join("|");
    }

    function applyClassification(mutator) {
        var before = classificationKey();
        mutator();
        syncClassificationInputs();
        if (classificationKey() !== before) {
            loadCandidates({ page: 1 });
        }
    }

    function clearClassification(level) {
        if (!classState || !window.AmClassificationCascade) {
            return;
        }
        applyClassification(function () {
            window.AmClassificationCascade.clear(classState, level);
        });
    }

    function initClassificationPickers(panel) {
        if (!window.AmTypeahead || !window.AmClassificationCascade || !config.classificationSuggestUrl) {
            return;
        }
        var cascade = window.AmClassificationCascade;
        classState = cascade.createState();
        var selectors = { category: cascade.selectCategory, type: cascade.selectType, subType: cascade.selectSubType };
        CLASS_LEVELS.forEach(function (entry) {
            typeaheads[entry.key] = window.AmTypeahead.attach({
                input: panel.querySelector("[data-am-scan-batch-" + entry.attr + "-text]"),
                menu: panel.querySelector("[data-am-scan-batch-" + entry.attr + "-menu]"),
                url: config.classificationSuggestUrl,
                level: entry.level,
                params: function () { return cascade.suggestParams(classState, entry.key); },
                describe: function (item) { return describeClassItem(entry.key, item); },
                onSelect: function (item) {
                    applyClassification(function () { selectors[entry.key](classState, item); });
                },
                onClear: function () {
                    clearClassification(entry.key);
                }
            });
        });
    }

    // 2026-11-12: Department + Room boxes. The picker keeps them linked (room list limited to the department, room first
    // fills the department); the ids go to hidden inputs [data-am-scan-batch-dept] / [data-am-scan-batch-room].
    function syncDeptRoomInputs(panel, state) {
        [["[data-am-scan-batch-dept]", state ? state.department : null], ["[data-am-scan-batch-room]", state ? state.room : null]].forEach(function (entry) {
            var hidden = panel.querySelector(entry[0]);
            if (!hidden) {
                return;
            }
            hidden.value = entry[1] ? entry[1].id : "";
            if (entry[1]) {
                hidden.setAttribute("data-am-name", entry[1].path || entry[1].name || "");
            } else {
                hidden.removeAttribute("data-am-name");
            }
        });
    }

    function initDeptRoomPicker(panel) {
        var container = panel.querySelector("[data-am-deptroom]");
        if (!container || !window.AmDeptRoomPicker) {
            return;
        }
        deptRoom = window.AmDeptRoomPicker.bind({
            container: container,
            onChange: function (state) {
                syncDeptRoomInputs(panel, state);
                loadCandidates({ page: 1 });
            }
        });
        if (deptRoom) {
            syncDeptRoomInputs(panel, deptRoom.getState());
        }
    }

    function handlePanelChange(event) {
        var target = event.target;
        if (!target || !target.matches || !target.closest) {
            return;
        }

        var panel = target.closest("[data-am-scan-batch-panel]");
        if (!panel) {
            return;
        }

        // 2026-11-12: any filter change reloads page 1 (there is no Load button).
        if (target.matches("[data-am-scan-batch-po], [data-am-scan-batch-dept], [data-am-scan-batch-status], [data-am-scan-batch-include-sub], [data-am-scan-batch-sort], [data-am-scan-batch-date-field], [data-am-scan-batch-from], [data-am-scan-batch-to], [data-am-scan-batch-take]")) {
            if (target.matches("[data-am-scan-batch-date-field]")) {
                var from = panel.querySelector("[data-am-scan-batch-from]");
                var to = panel.querySelector("[data-am-scan-batch-to]");
                if ((!from || !from.value) && (!to || !to.value)) {
                    return; // no dates chosen, so the date field changes nothing
                }
            }
            loadCandidates({ page: 1 });
            return;
        }

        if (target.matches("[data-am-scan-batch-candidate-master]")) {
            var boxes = panel.querySelectorAll("[data-am-scan-batch-candidate-id]");
            for (var i = 0; i < boxes.length; i++) {
                if (!boxes[i].disabled) {
                    boxes[i].checked = target.checked;
                }
            }
            syncSelectionStates();
            return;
        }

        if (target.matches("[data-am-scan-batch-day-select]")) {
            var dayBoxes = rowBoxesForDay(panel, target.getAttribute("data-am-scan-batch-day-select"));
            for (var d = 0; d < dayBoxes.length; d++) {
                if (!dayBoxes[d].disabled) {
                    dayBoxes[d].checked = target.checked;
                }
            }
            syncSelectionStates();
            return;
        }

        if (target.matches("[data-am-scan-batch-candidate-id]")) {
            syncSelectionStates();
        }
    }

    function bindPanelEvents() {
        if (panelEventsBound) {
            return;
        }

        panelEventsBound = true;
        document.addEventListener("click", handlePanelClick);
        document.addEventListener("change", handlePanelChange);
        // 2026-11-12: real-time tag / name search (server-side, 300 ms after the last key).
        document.addEventListener("input", function (event) {
            var target = event.target;
            if (target && target.matches && target.matches("[data-am-scan-batch-search]")) {
                scheduleSearchLoad();
            }
        });
        document.addEventListener("keydown", function (event) {
            var target = event.target;
            if (event.key === "Enter" && target && target.matches && target.matches("[data-am-scan-batch-search]")) {
                event.preventDefault();
                loadCandidates({ page: 1 });
            }
        });
    }

    function bindSearchResultEvents() {
        document.addEventListener("click", function (event) {
            var target = event.target;
            if (!target || !target.getAttribute) {
                return;
            }

            var addId = target.getAttribute("data-am-scan-search-add");
            if (addId) {
                addToQueue({
                    id: addId,
                    tag: target.getAttribute("data-am-scan-search-tag") || "",
                    name: target.getAttribute("data-am-scan-search-name") || "",
                    labelZplUrl: target.getAttribute("data-am-scan-search-zpl") || resolveUrlTemplate(config.labelZplUrlTemplate, addId)
                });
            }
        });

        document.addEventListener("change", function (event) {
            var target = event.target;
            if (!target || !target.matches || !target.matches("[data-am-scan-search-id]")) {
                return;
            }

            if (target.checked && !target.disabled) {
                addToQueue({
                    id: target.value,
                    tag: target.getAttribute("data-am-scan-search-tag") || "",
                    name: target.getAttribute("data-am-scan-search-name") || "",
                    labelZplUrl: target.getAttribute("data-am-scan-search-zpl") || resolveUrlTemplate(config.labelZplUrlTemplate, target.value)
                });
            }
        });
    }

    function init(options) {
        var panel = getPanel();
        var panelConfig = readConfigFromPanel(panel);
        config = options || panelConfig || {};
        if (panelConfig && panelConfig.enabled) {
            config.enabled = true;
            config.printCandidatesUrl = config.printCandidatesUrl || panelConfig.printCandidatesUrl;
            config.labelPrintConfigUrlTemplate = config.labelPrintConfigUrlTemplate || panelConfig.labelPrintConfigUrlTemplate;
            config.labelZplUrlTemplate = config.labelZplUrlTemplate || panelConfig.labelZplUrlTemplate;
            config.recordPrintUrl = config.recordPrintUrl || panelConfig.recordPrintUrl;
            config.createBatchUrl = config.createBatchUrl || panelConfig.createBatchUrl;
            config.completeBatchUrl = config.completeBatchUrl || panelConfig.completeBatchUrl;
            config.initialBatch = config.initialBatch || panelConfig.initialBatch;
            config.classificationSuggestUrl = config.classificationSuggestUrl || panelConfig.classificationSuggestUrl;
            config.defaultCodeType = config.defaultCodeType || panelConfig.defaultCodeType;
            config.printerEnabled = config.printerEnabled || panelConfig.printerEnabled;
            config.printerMode = config.printerMode || panelConfig.printerMode;
            config.printerDeviceName = config.printerDeviceName || panelConfig.printerDeviceName;
        }

        if (!config.enabled || !panel) {
            return;
        }

        bindPanelEvents();
        initClassificationPickers(panel);
        initDeptRoomPicker(panel);
        renderQueue();
        syncActionButtons();

        // rel1022a: "Send to printing" from the Asset register arrives with ?batchId= and its assets queued.
        if (config.initialBatch && config.initialBatch.items && config.initialBatch.items.length) {
            loadBatch(config.initialBatch, { reprint: false });
        }

        // 2026-11-12: assets load on page open (and on every filter change). A purchase receipt's ?purchaseId= is preselected.
        if (panel.getAttribute("data-am-scan-batch-autoload") !== "false") {
            loadCandidates({ page: 1 });
        }

        // Do not load Zebra helper or contact BrowserPrint on Lookup page load.
        // Helper loads on first Print click (printQueue -> AssetLabelZebraEnsure).
    }

    function boot() {
        init();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", boot);
    } else {
        boot();
    }

    window.AmScanBatchPrint = {
        init: init,
        loadCandidates: loadCandidates,
        checkPrinter: checkPrinter,
        getCodeType: getCodeType,
        addToQueue: addToQueue,
        removeFromQueue: removeFromQueue,
        getQueue: function () { return queue.slice(); },
        loadBatch: loadBatch,
        isPrinting: function () { return isPrinting; }
    };
})(window);
