/* eslint-env browser */
/*
 * Migration 114 (linked items, Allan 2026-11-09): on the requisition create form, when a line's (or the header's)
 * sub-type is picked, show the read-only hint "N available as linked item X in Section" under that picker.
 * GET only, nothing is written, moved or reserved, and there is no transfer action.
 */
(function () {
    var host = document.getElementById("am-linked-stock");
    if (!host || !window.fetch) {
        return;
    }

    var url = host.getAttribute("data-url") || "";
    var note = host.getAttribute("data-note") || "";
    if (!url) {
        return;
    }

    var cache = {};
    var seq = 0;

    function findHintBox(picker) {
        var box = picker.querySelector("[data-am-linked-stock-hint]");
        if (!box) {
            box = document.createElement("div");
            box.className = "small text-muted mt-1 am-linked-stock-hint d-none";
            box.setAttribute("data-am-linked-stock-hint", "");
            box.setAttribute("aria-live", "polite");
            picker.appendChild(box);
        }
        return box;
    }

    function render(box, hints) {
        while (box.firstChild) {
            box.removeChild(box.firstChild);
        }
        if (!hints || !hints.length) {
            box.classList.add("d-none");
            return;
        }
        var label = document.createElement("span");
        label.className = "fw-semibold";
        label.textContent = "Linked stock:";
        box.appendChild(label);
        var list = document.createElement("ul");
        list.className = "mb-0 ps-3";
        hints.forEach(function (hint) {
            var item = document.createElement("li");
            item.textContent = hint;
            list.appendChild(item);
        });
        box.appendChild(list);
        if (note) {
            var info = document.createElement("div");
            info.className = "form-text mt-0";
            info.textContent = note;
            box.appendChild(info);
        }
        box.classList.remove("d-none");
    }

    function selectedSubTypeId(picker) {
        var pickers = picker.querySelector(".am-line-pickers");
        if (pickers && pickers.classList.contains("d-none")) {
            return 0; // tagged line: classification comes from the asset
        }
        var select = picker.querySelector(".am-pick-subtype");
        var id = select ? parseInt(select.value, 10) : NaN;
        return isNaN(id) || id <= 0 ? 0 : id;
    }

    function refresh(picker) {
        var box = findHintBox(picker);
        var id = selectedSubTypeId(picker);
        var token = String(++seq);
        box.setAttribute("data-am-seq", token);
        if (!id) {
            render(box, []);
            return;
        }
        if (cache.hasOwnProperty(id)) {
            render(box, cache[id]);
            return;
        }
        fetch(url + (url.indexOf("?") >= 0 ? "&" : "?") + "assetSubTypeId=" + encodeURIComponent(id), {
            method: "GET",
            credentials: "same-origin",
            headers: { Accept: "application/json" }
        })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error("Request failed");
                }
                return response.json();
            })
            .then(function (data) {
                var hints = data && data.hints && data.hints.length ? data.hints : [];
                cache[id] = hints;
                if (box.getAttribute("data-am-seq") === token) {
                    render(box, hints);
                }
            })
            .catch(function () {
                if (box.getAttribute("data-am-seq") === token) {
                    render(box, []);
                }
            });
    }

    document.addEventListener("change", function (event) {
        var target = event.target;
        if (!target || !target.classList) {
            return;
        }
        if (!(target.classList.contains("am-pick-subtype")
            || target.classList.contains("am-pick-type")
            || target.classList.contains("am-pick-category"))) {
            return;
        }
        var picker = target.closest ? target.closest(".am-classification-picker") : null;
        if (picker) {
            // Let the classification script reset dependent lists first.
            window.setTimeout(function () { refresh(picker); }, 0);
        }
    });

    // Tagging / untagging an asset hides or shows a line's pickers: refresh that line's hint.
    var lines = document.getElementById("purchase-line-items");
    if (lines && window.MutationObserver) {
        new MutationObserver(function (records) {
            records.forEach(function (record) {
                var el = record.target;
                if (el && el.classList && el.classList.contains("am-line-pickers")) {
                    var picker = el.closest ? el.closest(".am-classification-picker") : null;
                    if (picker) {
                        refresh(picker);
                    }
                }
            });
        }).observe(lines, { attributes: true, attributeFilter: ["class"], subtree: true });
    }
})();
