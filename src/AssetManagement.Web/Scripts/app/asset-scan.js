(function (window) {
    var config = {};

    function normalizeCode(raw) {
        if (!raw) {
            return "";
        }

        var trimmed = raw.trim();
        if (trimmed.indexOf("://") === -1 && trimmed.indexOf("?") === -1 && trimmed.indexOf("/") !== 0) {
            return trimmed;
        }

        try {
            var url = trimmed.indexOf("://") >= 0
                ? new URL(trimmed)
                : new URL(trimmed, window.location.origin);
            var code = url.searchParams.get("code");
            return code ? code.trim() : trimmed;
        } catch (e) {
            return trimmed;
        }
    }

    function toLookupKey(raw) {
        var normalized = normalizeCode(raw);
        if (!normalized) {
            return "";
        }

        var key = "";
        for (var i = 0; i < normalized.length; i++) {
            var character = normalized.charAt(i);
            if (character === " " || character === "\t" || character === "\n" || character === "\r" || character === "-") {
                continue;
            }

            key += character.toUpperCase();
        }

        return key;
    }

    function escapeHtml(text) {
        if (!text) {
            return "";
        }

        var div = document.createElement("div");
        div.textContent = text;
        return div.innerHTML;
    }

    function displayText(value, emptyLabel) {
        if (value && String(value).trim()) {
            return escapeHtml(value);
        }

        return escapeHtml(emptyLabel || "");
    }

    function renderSearchResults(data) {
        var results = data.SearchResults;
        if (!results || !results.Assets || !results.Assets.length) {
            return "";
        }

        var rows = results.Assets.map(function (hit) {
            var serial = displayText(hit.SerialNumber, data.EmptyDisplay);
            var detailsUrl = hit.DetailsUrl ? escapeHtml(hit.DetailsUrl) : "#";
            return (
                "<tr class=\"border-bottom border-light\">" +
                '<td class="ps-3"><span class="am-tag-pill am-tag-pill--sm">' + escapeHtml(hit.AssetTag) + "</span></td>" +
                '<td class="fw-semibold text-dark">' + escapeHtml(hit.AssetName) + "</td>" +
                '<td class="text-muted small">' + serial + "</td>" +
                '<td class="text-muted small">' + displayText(hit.DepartmentName, data.EmptyDisplay) + "</td>" +
                '<td class="text-muted small">' + displayText(hit.CustodianName, data.EmptyDisplay) + "</td>" +
                '<td><span class="badge rounded-pill bg-light border text-secondary">' + escapeHtml(hit.Status) + "</span></td>" +
                '<td class="small text-muted"><span style="background:hsla(200,85%,52%,.10);color:var(--am-primary-strong);padding:.15rem .5rem;border-radius:999px;font-size:.78rem;font-weight:600;">' +
                escapeHtml(hit.MatchReason) + "</span></td>" +
                '<td class="text-end pe-3">' +
                '<a class="btn btn-sm btn-outline-primary" href="' + detailsUrl + '">Open</a></td>' +
                "</tr>"
            );
        }).join("");

        return (
            '<div class="card card-kpi border-0 shadow-sm mt-4 am-fade-in am-scan-search-results">' +
            '<div class="card-header bg-white border-bottom py-3 d-flex align-items-center justify-content-between flex-wrap gap-2">' +
            '<span class="text-muted small">' + results.TotalCount + ' result(s) for <strong class="text-dark">"' +
            escapeHtml(results.Query) + '"</strong></span>' + "</div>" +
            '<div class="card-body p-0"><div class="table-responsive"><table class="table table-hover align-middle mb-0">' +
            '<thead><tr class="bg-light" style="font-size:0.82rem;letter-spacing:0.04em;">' +
            '<th class="ps-3">Tag</th><th>Name</th><th>Serial</th><th>Department</th><th>Custodian</th>' +
            '<th>Status</th><th>Matched on</th><th class="pe-3 text-end">Action</th></tr></thead>' +
            "<tbody>" + rows + "</tbody></table></div></div></div>"
        );
    }

    // rel1027: viewer-filtered card from the server (same rows as _ScanLookupResult.cshtml).
    function renderCardRows(rows) {
        return (rows || []).map(function (row) {
            return '<div class="am-scan-detail-row" data-am-scan-row="' + escapeHtml(row.Key) + '"><dt>' +
                escapeHtml(row.Label) + "</dt><dd>" + escapeHtml(row.Value) + "</dd></div>";
        }).join("");
    }

    function renderCard(data) {
        var card = data.Card;
        var photo = data.PhotoUrl
            ? '<div class="am-scan-card-photo"><img src="' + escapeHtml(data.PhotoUrl) + '" alt="Photo of ' + escapeHtml(card.AssetName) + '" loading="lazy" /></div>'
            : "";
        var restricted = card.RestrictedRows && card.RestrictedRows.length
            ? '<div class="am-scan-card-restricted mt-3"><div class="small text-muted mb-1">Visible to you because you are signed in with permission</div>' +
              '<dl class="am-scan-details-grid am-scan-card-grid mb-0">' + renderCardRows(card.RestrictedRows) + "</dl></div>"
            : "";
        var actions = "";
        if (data.CanViewAssetDetails || data.CanOpenQuickActions) {
            actions = '<div class="am-scan-result-actions mt-4">';
            if (data.CanViewAssetDetails && data.DetailsUrl) {
                actions += '<a class="btn btn-primary btn-lg w-100" href="' + escapeHtml(data.DetailsUrl) + '" data-am-scan-details-link="1">View full details</a>';
            }
            if (data.CanCreateSimilar && data.CreateSimilarUrl) {
                // 2026-11-13 Create similar (Assets.Create).
                actions += '<a class="btn btn-outline-secondary w-100 mt-2" href="' + escapeHtml(data.CreateSimilarUrl) + '" data-am-scan-create-similar="1">Create similar</a>';
            }
            if (data.CanOpenQuickActions && data.QuickActionsUrl) {
                actions += '<a class="btn ' + (data.CanViewAssetDetails ? "btn-outline-secondary w-100 mt-2" : "btn-primary btn-lg w-100") +
                    '" href="' + escapeHtml(data.QuickActionsUrl) + '">Quick actions</a>';
            }
            actions += "</div>";
        }

        return (
            '<div class="am-scan-result am-scan-card card card-kpi mt-4 am-fade-in border-0" data-am-scan-card="1">' + photo +
            '<div class="am-scan-result-header">' +
            '<div class="am-scan-result-icon" aria-hidden="true"><svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"/></svg></div>' +
            '<div class="am-scan-result-title-wrap"><h5 class="am-scan-result-name mb-0">' + escapeHtml(card.AssetName) + "</h5>" +
            '<span class="am-tag-pill am-tag-pill--sm mt-1">' + escapeHtml(card.AssetTag) + "</span></div>" +
            '<span class="badge bg-' + escapeHtml(data.StatusBadgeClass || "secondary") + ' badge-status ms-auto">' + escapeHtml(card.StatusText) + "</span>" +
            "</div>" +
            '<div class="am-scan-result-body"><dl class="am-scan-details-grid am-scan-card-grid">' + renderCardRows(card.Rows) + "</dl>" +
            restricted + actions + "</div></div>"
        );
    }

    function renderResult(data) {
        if (data.SearchResults && data.SearchResults.Assets && data.SearchResults.Assets.length) {
            return renderSearchResults(data);
        }

        if (data.Found && data.Card) {
            return renderCard(data);
        }

        if (data.Found) {
            var actions = "";
            if (data.CanOpenQuickActions || data.CanViewAssetDetails) {
                actions = '<div class="am-scan-result-actions mt-4">';
                if (data.CanOpenQuickActions && data.QuickActionsUrl) {
                    actions +=
                        '<a class="btn btn-primary btn-lg w-100" href="' + escapeHtml(data.QuickActionsUrl) + '">' +
                        '<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" style="margin-right:0.4rem;vertical-align:-2px;" aria-hidden="true"><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/></svg>' +
                        "Quick actions</a>";
                }
                if (data.CanViewAssetDetails && data.DetailsUrl) {
                    var detailsClass = data.CanOpenQuickActions
                        ? "btn btn-outline-secondary w-100 mt-2"
                        : "btn btn-primary btn-lg w-100";
                    actions +=
                        '<a class="' + detailsClass + '" href="' + escapeHtml(data.DetailsUrl) + '">' +
                        '<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" style="margin-right:0.4rem;vertical-align:-2px;" aria-hidden="true"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/></svg>' +
                        "Full details</a>";
                }
                if (data.CanCreateSimilar && data.CreateSimilarUrl) {
                    actions += '<a class="btn btn-outline-secondary w-100 mt-2" href="' + escapeHtml(data.CreateSimilarUrl) + '" data-am-scan-create-similar="1">Create similar</a>';
                }
                actions += "</div>";
            }

            return (
                '<div class="am-scan-result card card-kpi mt-4 am-fade-in border-0">' +
                '<div class="am-scan-result-header">' +
                '<div class="am-scan-result-icon" aria-hidden="true"><svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"/></svg></div>' +
                '<div class="am-scan-result-title-wrap">' +
                '<h5 class="am-scan-result-name mb-0">' + escapeHtml(data.AssetName) + "</h5>" +
                '<span class="am-tag-pill am-tag-pill--sm mt-1">' + escapeHtml(data.AssetTag) + "</span>" +
                "</div>" +
                '<span class="badge bg-' + escapeHtml(data.StatusBadgeClass) + ' badge-status ms-auto">' + escapeHtml(data.CurrentStatus) + "</span>" +
                "</div>" +
                '<div class="am-scan-result-body">' +
                '<dl class="am-scan-details-grid">' +
                '<div class="am-scan-detail-row"><dt>Custodian</dt><dd>' + displayText(data.CustodianName, data.EmptyDisplay) + "</dd></div>" +
                '<div class="am-scan-detail-row"><dt>Department</dt><dd>' + displayText(data.DepartmentName, data.EmptyDisplay) + "</dd></div>" +
                '<div class="am-scan-detail-row"><dt>Category</dt><dd>' + displayText(data.CategoryName, data.EmptyDisplay) + "</dd></div>" +
                '<div class="am-scan-detail-row"><dt>Serial No.</dt><dd>' + displayText(data.SerialNumber, data.EmptyDisplay) + "</dd></div>" +
                '<div class="am-scan-detail-row"><dt>Brand / Model</dt><dd>' + displayText(data.BrandModelDisplay, data.EmptyDisplay) + "</dd></div>" +
                "</dl>" +
                actions +
                "</div></div>"
            );
        }

        if (data.Message) {
            return (
                '<div class="am-scan-no-result mt-4 am-fade-in">' +
                '<div class="am-scan-no-result-icon" aria-hidden="true"><svg xmlns="http://www.w3.org/2000/svg" width="28" height="28" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><circle cx="11" cy="11" r="8"/><line x1="21" y1="21" x2="16.65" y2="16.65"/><line x1="8" y1="11" x2="14" y2="11"/></svg></div>' +
                '<p class="am-scan-no-result-text">' + escapeHtml(data.Message) + "</p>" +
                '<p class="am-scan-no-result-hint">' + escapeHtml(data.NoResultHint || config.noResultHint || "Check the tag printed on the label and try again.") + "</p>" +
                "</div>"
            );
        }

        return "";
    }

    function setStatus(text, state) {
        var status = document.querySelector(config.statusSelector);
        if (!status) {
            return;
        }

        var textEl = status.querySelector(".am-scan-status-text");
        if (textEl) {
            textEl.textContent = text;
        } else {
            status.textContent = text;
        }
        status.className = "am-scan-status am-scan-status--" + (state || "ready");
    }

    function setListening(isListening) {
        var panel = document.querySelector(".am-scan-panel");
        if (!panel) {
            return;
        }

        if (isListening) {
            panel.classList.add("am-scan-panel--listening");
        } else {
            panel.classList.remove("am-scan-panel--listening");
        }
    }

    // 2026-11-13 06:51 EAT (QA on e06dad6): the box used to be cleared after a found scan. It now keeps the code that was
    // looked up and leaves it focused and fully selected, so the next scan (or typing) replaces it while the
    // "Asset found - scan next code" card stays. lookedUpValue: when the box no longer holds that value (the next scan
    // started while this lookup was running), focus stays but nothing is selected, so the new keystrokes are not lost.
    function refocusInput(lookedUpValue) {
        var input = document.querySelector(config.inputSelector);
        if (!input) {
            return;
        }

        var stillSame = lookedUpValue == null || input.value === lookedUpValue;

        // rel1027: details-first layout (scanned asset at the top, search below). Never scroll down to the search box, and do
        // not pop the phone keyboard; desktop barcode scanners keep focus without the page jumping.
        if (config.detailsFirst) {
            var isTouch = window.matchMedia("(max-width: 767.98px)").matches || ("ontouchstart" in window);
            if (isTouch) {
                return;
            }

            try {
                input.focus({ preventScroll: true });
            } catch (e) {
                input.focus();
            }
            if (stillSame) {
                input.select();
            }
            return;
        }

        input.focus();
        if (stillSame) {
            input.select();
        }
    }

    var lookupSequence = 0;

    function lookup(rawCode) {
        var lookupKey = toLookupKey(rawCode);
        if (!lookupKey) {
            setStatus("Enter or scan a code", "ready");
            return;
        }

        setStatus("Looking up asset\u2026", "busy");
        // A fast second scan can start before the first answer arrives; only the latest lookup updates the page.
        var sequence = ++lookupSequence;

        var url = config.lookupJsonUrl + "?code=" + encodeURIComponent(rawCode.trim());
        fetch(url, {
            credentials: "same-origin",
            headers: { Accept: "application/json" }
        })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error("Lookup failed");
                }

                return response.json();
            })
            .then(function (data) {
                if (sequence !== lookupSequence) {
                    return;
                }
                // 2026-11-12 16:15 EAT (QA): Enter on a search (not one exact asset) opens the full results page, like
                // "Press Enter to see all results" says. An exact scan stays on this page so a scanner can scan the next code.
                if (!data.Found && config.fullResultsUrl && data.SearchResults && data.SearchResults.Assets && data.SearchResults.Assets.length) {
                    openFullResults(rawCode);
                    return;
                }
                var host = document.querySelector(config.resultHostSelector);
                if (host) {
                    host.innerHTML = renderResult(data);
                    if (config.detailsFirst && data.Found && host.scrollIntoView) {
                        host.scrollIntoView({ block: "start" });
                    }
                }

                refocusInput(rawCode);

                if (data.Found) {
                    setStatus("Asset found \u2014 scan next code", "success");
                } else if (data.SearchResults && data.SearchResults.Assets && data.SearchResults.Assets.length) {
                    setStatus(data.SearchResults.TotalCount + " match(es) found", "success");
                } else if (data.Message) {
                    setStatus("No match \u2014 scan again", "warning");
                } else {
                    setStatus("Ready to scan", "ready");
                }
            })
            .catch(function () {
                if (sequence !== lookupSequence) {
                    return;
                }
                if (config.fullResultsUrl) {
                    openFullResults(rawCode);
                    return;
                }
                setStatus("Lookup failed \u2014 try again", "error");
            });
    }

    function fullResultsHref(rawCode) {
        var base = config.fullResultsUrl || "";
        return base + (base.indexOf("?") >= 0 ? "&" : "?") + "q=" + encodeURIComponent(String(rawCode || "").trim());
    }

    function openFullResults(rawCode) {
        setStatus("Opening all results\u2026", "busy");
        window.location.href = fullResultsHref(rawCode);
    }

    function hideSuggestions() {
        Array.prototype.forEach.call(document.querySelectorAll(".am-asset-suggest"), function (menu) {
            menu.classList.add("d-none");
        });
    }

    function init(options) {
        config = options || {};

        var form = document.querySelector(config.formSelector);
        var input = document.querySelector(config.inputSelector);
        if (!form || !input) {
            return;
        }

        form.addEventListener("submit", function (event) {
            event.preventDefault();
            lookup(input.value);
        });

        input.addEventListener("focus", function () {
            setListening(true);
            if (!config.hasInitialResult) {
                setStatus("Ready to scan", "ready");
            }
        });

        input.addEventListener("blur", function () {
            setListening(false);
        });

        input.addEventListener("keydown", function (event) {
            if (event.key === "Enter") {
                event.preventDefault();
                hideSuggestions();
                lookup(input.value);
            }
        });

        if (config.hasInitialResult) {
            refocusInput(null);
            setStatus("Asset loaded \u2014 scan next code", "success");
        } else {
            var preferManualFocus = !window.matchMedia("(max-width: 767.98px)").matches
                && !("ontouchstart" in window);
            if (preferManualFocus) {
                input.focus();
            }
            setStatus("Ready to scan", "ready");
        }
    }

    window.AmAssetScan = {
        init: init,
        lookup: lookup,
        fullResultsHref: function (rawCode) { return fullResultsHref(rawCode); },
        normalizeCode: normalizeCode,
        toLookupKey: toLookupKey
    };
})(window);
