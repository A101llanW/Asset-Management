(function (root) {
    "use strict";

    // 2026-11-12: "Check printer" on Bulk Label Print.
    // STATUS QUERY ONLY. The single call made is BrowserPrint.getLocalDevices(..., "printer"), which in the vendored
    // Zebra SDK (Scripts/vendor/BrowserPrint-2.0.0.75.min.js) is one HTTP GET to the Zebra Browser Print app on this PC:
    // http://127.0.0.1:9100/available (https://localhost:9101/available on IE11 over https). Browser Print answers with
    // the printers it can see (USB / driver / network). This file never calls device.send, sendUrl, read or sendThenRead,
    // never builds ZPL, never sends ~HS / ~HQES or any other printer command, never creates a print job and never calls
    // the site's print-log endpoints. Because nothing is sent to the printer, paper-out / head-open / paused cannot be
    // detected here; those need a printer query (~HQES), which this check deliberately does not do.
    //
    // Results:
    //   Connected - Browser Print answered and lists the configured printer (or any printer when no name is set).
    //   NotFound  - Browser Print answered but does not list that printer (unplugged, off, driver missing, name mismatch).
    //   Offline   - Browser Print did not answer (not installed / not running / blocked / timed out), so the printer
    //               cannot be reached from this browser.

    var STATE_CONNECTED = "Connected";
    var STATE_NOT_FOUND = "NotFound";
    var STATE_OFFLINE = "Offline";
    var DEFAULT_TIMEOUT_MS = 8000;
    var QUERY_DESCRIPTION = "GET http://127.0.0.1:9100/available (Zebra Browser Print device list)";

    function label(state) {
        if (state === STATE_CONNECTED) {
            return "Connected";
        }
        if (state === STATE_NOT_FOUND) {
            return "Not found";
        }
        return "Offline";
    }

    function toList(devices) {
        if (!devices) {
            return [];
        }
        if (Array.isArray(devices)) {
            return devices;
        }
        if (Array.isArray(devices.printer)) {
            return devices.printer;
        }
        return [];
    }

    function nameOf(device) {
        return device && device.name ? String(device.name) : "";
    }

    // Pure: device list (or null when Browser Print did not answer) -> result.
    function classify(devices, deviceName, failure) {
        var wanted = deviceName ? String(deviceName).trim() : "";
        if (devices === null || devices === undefined) {
            return {
                state: STATE_OFFLINE,
                label: label(STATE_OFFLINE),
                printerName: wanted || null,
                message: "Offline: Zebra Browser Print did not answer on this PC" + (failure ? " (" + failure + ")" : "") +
                    ". Install or start Browser Print, then check again.",
                queried: QUERY_DESCRIPTION
            };
        }

        var list = toList(devices);
        var match = null;
        for (var i = 0; i < list.length; i++) {
            var name = nameOf(list[i]);
            if (!wanted || name.toLowerCase().indexOf(wanted.toLowerCase()) >= 0) {
                match = list[i];
                break;
            }
        }

        if (match) {
            return {
                state: STATE_CONNECTED,
                label: label(STATE_CONNECTED),
                printerName: nameOf(match) || wanted || "Zebra printer",
                connection: match.connection || null,
                message: "Connected: " + (nameOf(match) || "Zebra printer") + (match.connection ? " (" + match.connection + ")" : "") + " is listed by Zebra Browser Print.",
                queried: QUERY_DESCRIPTION
            };
        }

        var seen = list.map(nameOf).filter(function (n) { return !!n; });
        return {
            state: STATE_NOT_FOUND,
            label: label(STATE_NOT_FOUND),
            printerName: wanted || null,
            message: "Not found: " + (wanted ? "\"" + wanted + "\" is" : "no Zebra printer is") +
                " not listed by Zebra Browser Print. Check the USB cable, power and driver." +
                (seen.length ? " Listed: " + seen.join(", ") + "." : ""),
            queried: QUERY_DESCRIPTION
        };
    }

    // options: { browserPrint } or { loadBrowserPrint: function () -> Promise<BrowserPrint> }, deviceName, timeoutMs.
    function check(options) {
        options = options || {};
        var timeoutMs = options.timeoutMs || DEFAULT_TIMEOUT_MS;
        var load = options.browserPrint
            ? Promise.resolve(options.browserPrint)
            : (typeof options.loadBrowserPrint === "function" ? Promise.resolve().then(options.loadBrowserPrint) : Promise.reject(new Error("Browser Print SDK unavailable")));

        return load.then(function (browserPrint) {
            if (!browserPrint || typeof browserPrint.getLocalDevices !== "function") {
                return classify(null, options.deviceName, "Browser Print SDK unavailable");
            }

            return new Promise(function (resolve) {
                var settled = false;
                var timer = setTimeout(function () {
                    if (!settled) {
                        settled = true;
                        resolve(classify(null, options.deviceName, "timed out"));
                    }
                }, timeoutMs);

                try {
                    browserPrint.getLocalDevices(function (devices) {
                        if (settled) {
                            return;
                        }
                        settled = true;
                        clearTimeout(timer);
                        resolve(classify(devices || [], options.deviceName));
                    }, function () {
                        if (settled) {
                            return;
                        }
                        settled = true;
                        clearTimeout(timer);
                        resolve(classify(null, options.deviceName, "no answer"));
                    }, "printer");
                } catch (e) {
                    if (!settled) {
                        settled = true;
                        clearTimeout(timer);
                        resolve(classify(null, options.deviceName, "no answer"));
                    }
                }
            });
        }, function (error) {
            return classify(null, options.deviceName, error && error.message ? error.message : "Browser Print SDK unavailable");
        });
    }

    // 2026-11-12 15:28 EAT (Allan): the result shows as a status pill (green Connected, red Not found, amber Offline,
    // grey Not set up / Checking) with a short detail; the full message goes in the tooltip. Display only.
    function pill(result, busy) {
        if (busy) {
            return { state: "Checking", tone: "muted", text: "Checking...", detail: "Asking Zebra Browser Print", title: "Asking Zebra Browser Print on this PC which printers it can see." };
        }
        var r = result || {};
        if (r.state === STATE_CONNECTED) {
            return { state: r.state, tone: "ok", text: "Connected", detail: r.printerName || "Zebra printer", title: r.message || "" };
        }
        if (r.state === STATE_NOT_FOUND) {
            return { state: r.state, tone: "bad", text: "Not found", detail: r.printerName ? r.printerName + " not listed" : "No printer listed", title: r.message || "" };
        }
        if (r.state === "NotConfigured") {
            return { state: r.state, tone: "muted", text: "Not set up", detail: "Printing not enabled", title: r.message || "" };
        }
        return { state: STATE_OFFLINE, tone: "warn", text: "Offline", detail: "Browser Print not answering", title: r.message || "" };
    }

    // node: the [data-am-scan-batch-printer-check-result] element. Writes text only (no HTML from the result).
    function renderPill(node, result, busy) {
        if (!node || !node.ownerDocument) {
            return null;
        }
        var view = pill(result, busy);
        var doc = node.ownerDocument;
        while (node.firstChild) {
            node.removeChild(node.firstChild);
        }
        var badge = doc.createElement("span");
        badge.className = "am-printer-pill am-printer-pill--" + view.tone;
        var dot = doc.createElement("span");
        dot.className = "am-printer-pill__dot";
        dot.setAttribute("aria-hidden", "true");
        badge.appendChild(dot);
        badge.appendChild(doc.createTextNode(view.text));
        node.appendChild(badge);
        var detail = doc.createElement("span");
        detail.className = "am-printer-pill__detail";
        detail.textContent = view.detail;
        node.appendChild(detail);
        node.setAttribute("title", view.title || view.detail);
        node.setAttribute("data-am-printer-check-state", view.state);
        return view;
    }

    var api = {
        pill: pill,
        renderPill: renderPill,
        STATE_CONNECTED: STATE_CONNECTED,
        STATE_NOT_FOUND: STATE_NOT_FOUND,
        STATE_OFFLINE: STATE_OFFLINE,
        QUERY_DESCRIPTION: QUERY_DESCRIPTION,
        classify: classify,
        check: check
    };

    if (typeof module !== "undefined" && module.exports) {
        module.exports = api;
    }
    if (root) {
        root.AmLabelPrinterCheck = api;
    }
})(typeof window !== "undefined" ? window : this);
