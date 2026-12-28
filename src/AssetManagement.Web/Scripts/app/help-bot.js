/* eslint-env browser */
(function (global) {
    "use strict";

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

    function filterActions(actions) {
        var out = [];
        if (!actions) {
            return out;
        }
        for (var i = 0; i < actions.length; i++) {
            if (isSafeStaticHref(actions[i].url)) {
                out.push(actions[i]);
            }
        }
        return out;
    }

    function createGuide(root) {
        function rootUrl(key) {
            return root.getAttribute("data-" + key) || "#";
        }

        function normalize(text) {
            return (text || "")
                .toLowerCase()
                .replace(/[^\w\s]/g, " ")
                .replace(/\s+/g, " ")
                .trim();
        }

        function hasAny(text, terms) {
            for (var i = 0; i < terms.length; i++) {
                if (text.indexOf(terms[i]) >= 0) {
                    return true;
                }
            }
            return false;
        }

        function buildResponse(text, actions) {
            return {
                text: text,
                actions: filterActions(actions || [])
            };
        }

        function getText(selector) {
            var element = global.document.querySelector(selector);
            return element ? element.textContent.replace(/\s+/g, " ").trim() : "";
        }

        function collectActionLinks() {
            var selectors = [
                ".am-page-header-actions a",
                ".am-page-header-back",
                ".am-empty-state a",
                ".card .btn-outline-primary",
                ".card .btn-primary"
            ];
            var links = [];
            var seen = {};
            var i;
            var j;

            for (i = 0; i < selectors.length; i++) {
                var elements = global.document.querySelectorAll(selectors[i]);
                for (j = 0; j < elements.length; j++) {
                    var label = elements[j].textContent.replace(/\s+/g, " ").trim();
                    var href = elements[j].getAttribute("href");

                    if (!label || !href || seen[label] || !isSafeStaticHref(href)) {
                        continue;
                    }

                    links.push({ label: label, url: href });
                    seen[label] = true;

                    if (links.length >= 4) {
                        return links;
                    }
                }
            }

            return links;
        }

        function getDomPageResponse() {
            var title = getText(".am-page-title");
            var subtitle = getText(".am-page-subtitle");
            var searchInput = global.document.querySelector(".am-list-toolbar input[type='text'], .am-list-toolbar input[name='search']");
            var searchHint = searchInput ? (searchInput.getAttribute("placeholder") || "").trim() : "";
            var headers = [];
            var headerNodes = global.document.querySelectorAll("table thead th");
            var i;

            for (i = 0; i < headerNodes.length && headers.length < 5; i++) {
                var headerText = headerNodes[i].textContent.replace(/\s+/g, " ").trim();
                if (headerText) {
                    headers.push(headerText);
                }
            }

            var lines = [];
            if (title) {
                lines.push("You are on the " + title + " page.");
            }
            if (subtitle) {
                lines.push(subtitle);
            }
            if (searchHint) {
                lines.push("You can search from this page. " + searchHint + ".");
            }
            if (headers.length) {
                lines.push("The main list on this page lets you review information such as " + headers.join(", ") + ".");
            }

            var actions = collectActionLinks();
            if (actions.length) {
                lines.push("The main actions available here are shown below.");
            }

            return buildResponse(lines.join("\n"), actions);
        }

        function getCurrentPageResponse() {
            var controller = normalize(root.getAttribute("data-current-controller"));
            var action = normalize(root.getAttribute("data-current-action"));

            if (controller === "assets" && action === "index") {
                return buildResponse(
                    "You are on the Assets list.\nUse this page to search, filter, and open an asset record.\nTo register a new asset, choose Create Asset.\nTo assign, transfer, return, log maintenance, report an incident, or raise a claim, open the asset details first.",
                    [
                        { label: "Create asset", url: rootUrl("assets-create-url") },
                        { label: "Assets list", url: rootUrl("assets-url") }
                    ]);
            }

            if (controller === "departments") {
                return buildResponse(
                    "You are on the Departments page.\nUse this area to create, review, and edit departments that own or receive assets.\nDepartments should be set up before assigning users or routing assets through assignments and transfers.",
                    collectActionLinks());
            }

            if (controller === "suppliers") {
                return buildResponse(
                    "You are on the Suppliers page.\nUse this area to maintain approved vendors before recording purchases or linking suppliers to assets.\nKeeping suppliers current helps procurement and sourcing stay consistent.",
                    collectActionLinks());
            }

            if (controller === "assetcategories") {
                return buildResponse(
                    "You are in Asset Categories.\nCreate or edit categories here, then add asset types under each category so assets can be classified correctly.\nCategories are the parent grouping for asset types.",
                    [
                        { label: "Asset categories", url: rootUrl("categories-url") },
                        { label: "Asset types", url: rootUrl("types-url") }
                    ]);
            }

            if (controller === "assettypes") {
                return buildResponse(
                    "You are in Asset Types.\nEach asset type belongs to one category.\nCreate or edit types here, then users will be able to select them on the asset create and edit screens after choosing the matching category.",
                    [
                        { label: "Asset types", url: rootUrl("types-url") },
                        { label: "Asset categories", url: rootUrl("categories-url") }
                    ]);
            }

            if (controller === "purchases") {
                return buildResponse(
                    "You are on Purchases.\nUse this area to record supplier, purchase date, invoice, purchase order number, currency, and total cost information.\nPurchase records support procurement traceability before or alongside asset registration.",
                    [
                        { label: "Create purchase", url: rootUrl("purchases-create-url") },
                        { label: "Suppliers", url: rootUrl("suppliers-url") }
                    ]);
            }

            if (controller === "roles" || controller === "permissions") {
                return buildResponse(
                    "You are in Roles and Permissions.\nCreate roles here, choose the permissions each role should have, then assign those roles to users.\nThis is how access to screens and actions is controlled across the module.",
                    [
                        { label: "Roles & permissions", url: rootUrl("roles-url") },
                        { label: "Users", url: rootUrl("users-url") }
                    ]);
            }

            if (controller === "users") {
                return buildResponse(
                    "You are in Users.\nCreate staff profiles here, set the right department and role, and review the user's assigned asset count from the details page.\nUsers should usually exist before assets are assigned.",
                    [
                        { label: "Create user", url: rootUrl("users-create-url") },
                        { label: "Users", url: rootUrl("users-url") }
                    ]);
            }

            if (controller === "settings") {
                return buildResponse(
                    "You are on Settings.\nUse this page to manage attachment storage, notification thresholds, finance defaults, and approval rules.\nThese settings affect how the module behaves across workflows.",
                    collectActionLinks());
            }

            if (controller === "notifications") {
                return buildResponse(
                    "You are on Notifications.\nUse this page to review recent system notifications and generate fresh operational notifications when needed.",
                    collectActionLinks());
            }

            if (controller === "dashboard") {
                return buildResponse(
                    "You are on the Dashboard.\nThis page gives a quick operational overview and helps users jump into the main module areas.",
                    collectActionLinks());
            }

            if (controller === "reports") {
                return buildResponse(
                    "You are on Reports.\nThis page shows the reporting dashboard summary for the module.\nUse it for oversight, then move into assets, purchases, or notifications when you need to follow up on something specific.",
                    [
                        { label: "Reports", url: rootUrl("reports-url") },
                        { label: "Notifications", url: rootUrl("notifications-url") }
                    ]);
            }

            var domResponse = getDomPageResponse();
            if (domResponse.text) {
                return domResponse;
            }

            return buildResponse(
                "This page is part of the asset management workflow.\nIf you tell me the task you want to complete, I can point you to the right screen and the next steps.",
                [
                    { label: "Assets", url: rootUrl("assets-url") },
                    { label: "Dashboard", url: rootUrl("dashboard-url") }
                ]);
        }

        function getProcessResponse(rawText) {
            var text = normalize(rawText);

            if (!text) {
                return buildResponse(
                    "Ask me about a task in the module and I will point you to the right process.\nFor example: create an asset, assign an asset, return an asset, manage categories, create a role, or record a purchase.",
                    [
                        { label: "Assets", url: rootUrl("assets-url") },
                        { label: "Dashboard", url: rootUrl("dashboard-url") }
                    ]);
            }

            if (hasAny(text, ["this page", "where am i", "what can i do here", "what can i do on this page"])) {
                return getCurrentPageResponse();
            }

            if (hasAny(text, ["create asset", "register asset", "new asset", "add asset"])) {
                return buildResponse(
                    "To create an asset:\n1. Open Assets and choose Create Asset.\n2. Enter the asset name, asset tag, and serial details.\n3. Choose the category first, then the asset type for that category.\n4. Select the department and supplier, then complete purchase and depreciation information.\n5. Save the record, then review the details page for the next workflow actions.",
                    [
                        { label: "Create asset", url: rootUrl("assets-create-url") },
                        { label: "Assets list", url: rootUrl("assets-url") },
                        { label: "Asset categories", url: rootUrl("categories-url") }
                    ]);
            }

            if (hasAny(text, ["assign asset", "assignment", "assign"])) {
                return buildResponse(
                    "To assign an asset:\n1. Open the asset from the Assets list.\n2. On the asset details page, start the assignment action.\n3. Choose the custodian, department, assignment type, and any handover notes.\n4. Save the assignment.\nThe system then returns you to the asset details page and the assignment history can be reviewed from the assignment screen.",
                    [
                        { label: "Assets", url: rootUrl("assets-url") },
                        { label: "Assignment history", url: rootUrl("assignments-url") },
                        { label: "Users", url: rootUrl("users-url") }
                    ]);
            }

            if (hasAny(text, ["transfer asset", "transfer"])) {
                return buildResponse(
                    "To transfer an asset:\n1. Open the asset details page.\n2. Start the transfer action from that asset.\n3. Confirm the current custodian and department, then choose the new user and department.\n4. Save the transfer.\nTransfers are intended for assets that are already assigned, and the flow returns you to the asset details page after it is recorded.",
                    [
                        { label: "Assets", url: rootUrl("assets-url") },
                        { label: "Users", url: rootUrl("users-url") },
                        { label: "Departments", url: rootUrl("departments-url") }
                    ]);
            }

            if (hasAny(text, ["return asset", "asset return", "return"])) {
                return buildResponse(
                    "To return an asset:\n1. Open the asset details page.\n2. Start the return action from the asset.\n3. Confirm the returning user, return date, condition, and notes.\n4. Save the return.\nThe system records the return and sends you back to the asset details page.",
                    [
                        { label: "Assets", url: rootUrl("assets-url") },
                        { label: "Users", url: rootUrl("users-url") }
                    ]);
            }

            if (hasAny(text, ["maintenance", "service ticket", "repair"])) {
                return buildResponse(
                    "To log maintenance:\n1. Open the asset details page.\n2. Start the maintenance action from the asset.\n3. Choose the maintenance type, then record the vendor, cost, dates, and notes.\n4. Save the maintenance ticket.\nThis flow is used to track preventive or corrective work against the asset.",
                    [{ label: "Assets", url: rootUrl("assets-url") }]);
            }

            if (hasAny(text, ["incident", "damage", "lost", "stolen"])) {
                return buildResponse(
                    "To report an incident:\n1. Open the asset details page.\n2. Start the incident action.\n3. Select the incident type, date, and description.\n4. Save the incident.\nIncidents can later be linked to insurance claims when needed.",
                    [{ label: "Assets", url: rootUrl("assets-url") }]);
            }

            if (hasAny(text, ["claim", "insurance"])) {
                return buildResponse(
                    "To create an insurance claim:\n1. Open the asset details page.\n2. Start the claim action from the asset.\n3. Choose the claim type and, if available, link it to an existing incident for that asset.\n4. Save the claim.\nThis keeps claims tied to the asset and its incident history.",
                    [{ label: "Assets", url: rootUrl("assets-url") }]);
            }

            if (hasAny(text, ["category", "asset setup"]) && !hasAny(text, ["type"])) {
                return buildResponse(
                    "Asset categories are managed under Asset Categories.\nUse categories for the top-level grouping such as IT equipment or furniture.\nAfter creating a category, add one or more asset types underneath it so users can classify assets properly.",
                    [
                        { label: "Asset categories", url: rootUrl("categories-url") },
                        { label: "Asset types", url: rootUrl("types-url") }
                    ]);
            }

            if (hasAny(text, ["asset type", "type"])) {
                return buildResponse(
                    "Asset types depend on categories.\nCreate the category first, then create the asset type and attach it to that category.\nWhen users create or edit an asset, they choose the category first and the matching asset types become available.",
                    [
                        { label: "Asset types", url: rootUrl("types-url") },
                        { label: "Asset categories", url: rootUrl("categories-url") }
                    ]);
            }

            if (hasAny(text, ["purchase", "procure", "invoice", "po", "purchase order"])) {
                return buildResponse(
                    "To record a purchase:\n1. Create the supplier first if it does not already exist.\n2. Open Purchases and create a new purchase record.\n3. Enter the supplier, purchase date, currency, invoice, purchase order number, and totals.\n4. Save the record and review the details page.\nThis gives you procurement traceability that can support asset registration.",
                    [
                        { label: "Create purchase", url: rootUrl("purchases-create-url") },
                        { label: "Purchases", url: rootUrl("purchases-url") },
                        { label: "Suppliers", url: rootUrl("suppliers-url") }
                    ]);
            }

            if (hasAny(text, ["supplier", "vendor"])) {
                return buildResponse(
                    "Suppliers are managed from the Suppliers screen.\nCreate the supplier record there before using that supplier on purchase or asset records.\nThat helps keep procurement and asset data consistent.",
                    [
                        { label: "Suppliers", url: rootUrl("suppliers-url") },
                        { label: "Purchases", url: rootUrl("purchases-url") }
                    ]);
            }

            if (hasAny(text, ["user", "employee", "staff"])) {
                return buildResponse(
                    "To create a user:\n1. Open Users and choose Create.\n2. Enter the staff details, department, role, and password.\n3. Save the user, then review the details page.\nUsers should normally be created before you assign assets so the receiving person and access level already exist.",
                    [
                        { label: "Create user", url: rootUrl("users-create-url") },
                        { label: "Users", url: rootUrl("users-url") },
                        { label: "Roles", url: rootUrl("roles-url") }
                    ]);
            }

            if (hasAny(text, ["role", "permission", "access"])) {
                return buildResponse(
                    "To manage roles and permissions:\n1. Open Roles and Permissions.\n2. Create a role or edit an existing one.\n3. Tick the permissions the role should have.\n4. Save the role, review its details, then assign that role to users.\nRoles control which screens and actions each user can access in the module.",
                    [
                        { label: "Roles & permissions", url: rootUrl("roles-url") },
                        { label: "Users", url: rootUrl("users-url") }
                    ]);
            }

            if (hasAny(text, ["department"])) {
                return buildResponse(
                    "Departments are managed from the Departments screen.\nCreate or update departments there before linking them to users, assets, assignments, or transfers.\nKeeping departments current helps the workflow screens stay accurate.",
                    [
                        { label: "Departments", url: rootUrl("departments-url") },
                        { label: "Users", url: rootUrl("users-url") }
                    ]);
            }

            if (hasAny(text, ["report", "dashboard", "summary", "analytics"])) {
                return buildResponse(
                    "Use the reporting area for a high-level summary of the module and the dashboard for quick operational visibility.\nFrom there you can move into assets, purchases, or notifications depending on what needs follow-up.",
                    [
                        { label: "Reports", url: rootUrl("reports-url") },
                        { label: "Dashboard", url: rootUrl("dashboard-url") },
                        { label: "Notifications", url: rootUrl("notifications-url") }
                    ]);
            }

            if (hasAny(text, ["notification", "alert", "reminder"])) {
                return buildResponse(
                    "Notifications are listed on the Notifications screen.\nThe system can generate operational notifications there, and users can review the latest items to see what needs attention.",
                    [
                        { label: "Notifications", url: rootUrl("notifications-url") },
                        { label: "Reports", url: rootUrl("reports-url") }
                    ]);
            }

            if (hasAny(text, ["setting", "configuration"])) {
                return buildResponse(
                    "Module-wide configuration is handled from Settings.\nUse that area for administrative setup, while Asset Categories is the area for categories and asset types.",
                    [
                        { label: "Settings", url: rootUrl("settings-url") },
                        { label: "Asset categories", url: rootUrl("categories-url") }
                    ]);
            }

            return buildResponse(
                "I did not find an exact process match for that question yet.\nI can answer tasks like creating an asset, assigning, transferring, returning, logging maintenance, reporting incidents, raising claims, recording purchases, creating users, managing roles, and managing categories or asset types.\nIf you rephrase the task in that form, I can guide you step by step.",
                [
                    { label: "Assets", url: rootUrl("assets-url") },
                    { label: "Users", url: rootUrl("users-url") },
                    { label: "Roles", url: rootUrl("roles-url") }
                ]);
        }

        return {
            getProcessResponse: getProcessResponse,
            getCurrentPageResponse: getCurrentPageResponse,
            createStaticActions: filterActions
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

    function mount(root) {
        var rt = global.AmHelpBotRuntime;
        if (!rt) {
            return;
        }
        var guide = createGuide(root);
        var messages = global.document.getElementById("amHelpBotMessages");
        var form = global.document.getElementById("amHelpBotForm");
        var input = global.document.getElementById("amHelpBotInput");
        var statusEl = global.document.getElementById("amHelpBotStatus");
        var stopBtn = global.document.getElementById("amHelpBotStop");
        var confirmLock = rt.createConfirmLock();
        var windowCap = rt.createMessageWindow({ container: messages });
        var conversationId = "";
        var pendingConfirm = null;
        var streamQ = null;
        var userStopped = false;
        if (root.getAttribute("data-am-helpbot-mounted") === "1") {
            return;
        }
        root.setAttribute("data-am-helpbot-mounted", "1");
        var turnCtrl = createTurnController({
            onTimeout: function () {
                abortStream("timeout");
            }
        });

        function setStatus(text) {
            if (statusEl) {
                statusEl.textContent = text || "";
            }
        }

        function scrollBottom() {
            messages.scrollTop = messages.scrollHeight;
        }

        function userMsg(text) {
            var article = global.document.createElement("article");
            article.className = "am-helpbot-message am-helpbot-message-user";
            rt.renderTextBlock(article, text);
            messages.appendChild(article);
            windowCap.trim();
            scrollBottom();
        }

        function botShell() {
            var article = global.document.createElement("article");
            article.className = "am-helpbot-message am-helpbot-message-bot";
            messages.appendChild(article);
            windowCap.trim();
            scrollBottom();
            return article;
        }

        function staticAnswer(question) {
            var response = guide.getProcessResponse(question);
            var article = botShell();
            rt.renderTextBlock(article, response.text);
            rt.renderStaticActions(article, response.actions, rt.isSafeStaticHref);
            scrollBottom();
        }

        function offlineBanner() {
            var article = botShell();
            var p = global.document.createElement("p");
            p.textContent = "Assistant offline, showing guides";
            article.appendChild(p);
        }

        function fallback(question) {
            if (rt.looksLikeLiveLookup(question)) {
                var article = botShell();
                var p = global.document.createElement("p");
                p.textContent = "Live lookup is unavailable.";
                article.appendChild(p);
                return;
            }
            staticAnswer(question);
        }

        function agenticOn() {
            var mode = (root.getAttribute("data-assistant-mode") || "static").toLowerCase();
            if (mode === "static" || mode === "off") {
                return false;
            }
            if (!global.fetch || !global.ReadableStream || typeof global.AbortController === "undefined") {
                return false;
            }
            return (root.getAttribute("data-assistant-stream-url") || "").length > 0;
        }

        function token() {
            var tok = root.querySelector('input[name="__RequestVerificationToken"]');
            return tok ? tok.value : "";
        }

        function abortStream(reason) {
            if (reason === "user") {
                userStopped = true;
                turnCtrl.end();
                setStatus("Stopped");
                streamQ = null;
                return;
            }
            turnCtrl.end();
            setStatus("");
            if (reason === "timeout" && streamQ) {
                offlineBanner();
                fallback(streamQ);
            }
            streamQ = null;
        }

        function handleEvent(ev, article, batcher, question) {
            var data = ev.data || {};
            if (ev.event === "delta" && data.text) {
                batcher.push(data.text);
                return;
            }
            if (ev.event === "tool_result" && data.summary) {
                var p = global.document.createElement("p");
                p.textContent = data.summary;
                article.appendChild(p);
                scrollBottom();
                return;
            }
            if (ev.event === "status" && data.phase) {
                setStatus(data.phase);
                return;
            }
            if (ev.event === "fallback") {
                batcher.flushNow();
                if (data.text) {
                    rt.renderTextBlock(article, data.text);
                }
                fallback(question);
                return;
            }
            if (ev.event === "confirm_required") {
                batcher.flushNow();
                pendingConfirm = {
                    planId: data.planId || data.pendingActionId,
                    confirmationToken: data.confirmationToken,
                    conversationId: conversationId
                };
                rt.renderConfirmCard(article, data, {
                    onConfirm: function (unlock) {
                        postConfirm(unlock);
                    },
                    onCancel: function () {
                        pendingConfirm = null;
                    }
                }, confirmLock);
                return;
            }
            if (ev.event === "clarify" || ev.event === "clarification") {
                rt.renderClarifyChips(article, data.options || [], function (value) {
                    handlePrompt(String(value));
                });
                return;
            }
            if (ev.event === "error") {
                batcher.flushNow();
                fallback(question);
            }
        }

        function readStream(reader, decoder, buffer, article, batcher, question) {
            return reader.read().then(function (result) {
                if (result.done) {
                    batcher.flushNow();
                    var tail = rt.parseSseChunk(buffer, "\n\n");
                    var ti;
                    for (ti = 0; ti < tail.events.length; ti++) {
                        if (turnCtrl.getActive()) {
                            turnCtrl.getActive().noteEvent();
                        }
                        handleEvent(tail.events[ti], article, batcher, question);
                    }
                    turnCtrl.end();
                    setStatus("");
                    streamQ = null;
                    return;
                }
                var parsed = rt.parseSseChunk(buffer, decoder.decode(result.value, { stream: true }));
                var events = parsed.events;
                var i;
                for (i = 0; i < events.length; i++) {
                    if (turnCtrl.getActive()) {
                        turnCtrl.getActive().noteEvent();
                    }
                    handleEvent(events[i], article, batcher, question);
                }
                return readStream(reader, decoder, parsed.rest, article, batcher, question);
            });
        }

        function postConfirm(unlock) {
            if (!pendingConfirm) {
                unlock();
                return;
            }
            var url = root.getAttribute("data-assistant-confirm-url") || "";
            if (!url) {
                unlock();
                return;
            }
            global.fetch(url, {
                method: "POST",
                credentials: "same-origin",
                headers: { "Content-Type": "application/json", "RequestVerificationToken": token() },
                body: JSON.stringify({
                    planId: pendingConfirm.planId,
                    confirmationToken: pendingConfirm.confirmationToken,
                    conversationId: pendingConfirm.conversationId
                })
            }).then(function (res) {
                if (!res.ok) {
                    throw new Error("fail");
                }
                return res.json();
            }).then(function (body) {
                rt.renderTextBlock(botShell(), body.summary || "Confirmed.");
            }).catch(function () {
                var p = global.document.createElement("p");
                p.textContent = "Could not confirm. Try again from the screen.";
                botShell().appendChild(p);
            }).then(function () {
                pendingConfirm = null;
                unlock();
            });
        }

        function streamQuestion(text) {
            var url = root.getAttribute("data-assistant-stream-url");
            var turn = turnCtrl.begin();
            var article = botShell();
            streamQ = text;
            var batcher = rt.createDeltaBatcher({
                flush: function (chunk) {
                    var last = article.querySelector("[data-am-delta='1']");
                    if (!last) {
                        last = global.document.createElement("p");
                        last.setAttribute("data-am-delta", "1");
                        article.appendChild(last);
                    }
                    last.textContent += chunk;
                    scrollBottom();
                }
            });
            setStatus("thinking");
            global.fetch(url, {
                method: "POST",
                credentials: "same-origin",
                signal: turn.signal,
                headers: { "Content-Type": "application/json", "RequestVerificationToken": token() },
                body: JSON.stringify({ conversationId: conversationId, message: text })
            }).then(function (res) {
                if (!res.ok || !res.body) {
                    throw new Error("unavailable");
                }
                return readStream(res.body.getReader(), new global.TextDecoder(), "", article, batcher, text);
            }).catch(function (err) {
                batcher.flushNow();
                if (rt.isStreamStopped(err, userStopped)) {
                    userStopped = false;
                    setStatus("Stopped");
                    streamQ = null;
                    turnCtrl.end();
                    return;
                }
                offlineBanner();
                fallback(text);
                turnCtrl.end();
                setStatus("");
                streamQ = null;
            });
        }

        function handlePrompt(text, options) {
            if (!text) {
                return;
            }
            userMsg(text);
            if (!agenticOn() || (options && options.forceStatic) || !rt.looksLikeLiveLookup(text)) {
                staticAnswer(text);
                return;
            }
            streamQuestion(text);
        }

        if (form && input) {
            form.addEventListener("submit", function (event) {
                event.preventDefault();
                var value = input.value.replace(/\s+/g, " ").trim();
                if (!value) {
                    return;
                }
                input.value = "";
                handlePrompt(value);
            });
        }

        var chips = root.querySelectorAll("[data-helpbot-prompt]");
        var c;
        for (c = 0; c < chips.length; c++) {
            chips[c].addEventListener("click", function () {
                handlePrompt(this.getAttribute("data-helpbot-prompt"), { forceStatic: true });
            });
        }

        if (stopBtn) {
            stopBtn.addEventListener("click", function () {
                abortStream("user");
            });
        }
    }

    var exported = {
        createGuide: createGuide,
        isSafeStaticHref: isSafeStaticHref,
        mount: mount,
        createTurnController: createTurnController
    };

    if (typeof module !== "undefined" && module.exports) {
        module.exports = exported;
    }
    if (typeof global !== "undefined") {
        global.AmHelpBotGuide = exported;
    }
})(typeof window !== "undefined" ? window : this);