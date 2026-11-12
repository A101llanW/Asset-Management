(function (window) {
    "use strict";

    // 2026-11-12: small type-ahead picker (searchable input + suggestion list) used by Bulk Label Print for
    // Category / Type / Sub-type. Suggestions come from the server (options.url); older responses are ignored.
    // Markup: <div class="am-typeahead position-relative"><input type="text" ...><ul class="am-typeahead__menu"></ul></div>
    //
    // options: {
    //   input, menu, url,
    //   level,                      // sent as ?level=
    //   params: function () {},     // extra query params (parent ids)
    //   describe: function (item) {} // optional muted context text for an item
    //   onSelect: function (item) {}, onClear: function () {},
    //   debounceMs (default 200), take (default 20),
    //   source: function (query, take) {}, // 2026-11-12: local suggestions (array) instead of url (Department / Room boxes)
    //   indent: function (item) {}          // 2026-11-12: optional indent level (tree lists)
    // }

    function debounce(fn, waitMs) {
        var timerId = null;
        var wrapped = function () {
            var args = arguments;
            if (timerId) {
                clearTimeout(timerId);
            }
            timerId = setTimeout(function () {
                timerId = null;
                fn.apply(null, args);
            }, waitMs);
        };
        wrapped.cancel = function () {
            if (timerId) {
                clearTimeout(timerId);
                timerId = null;
            }
        };
        return wrapped;
    }

    function escapeHtml(text) {
        var div = document.createElement("div");
        div.textContent = text == null ? "" : String(text);
        return div.innerHTML;
    }

    function field(item, key) {
        if (!item) {
            return undefined;
        }
        return item[key] !== undefined ? item[key] : item[key.charAt(0).toLowerCase() + key.slice(1)];
    }

    function attach(options) {
        var input = options.input;
        var menu = options.menu;
        if (!input || !menu || (!options.url && typeof options.source !== "function")) {
            return null;
        }

        var selected = null;
        var items = [];
        var active = -1;
        var seq = 0;
        var controller = null;
        var blurTimer = null;

        input.setAttribute("autocomplete", "off");
        input.setAttribute("role", "combobox");
        input.setAttribute("aria-autocomplete", "list");
        input.setAttribute("aria-expanded", "false");
        if (menu.id) {
            input.setAttribute("aria-controls", menu.id);
        }
        menu.setAttribute("role", "listbox");

        function close() {
            menu.classList.remove("show");
            menu.innerHTML = "";
            input.setAttribute("aria-expanded", "false");
            active = -1;
        }

        function render() {
            if (!items.length) {
                menu.innerHTML = '<li class="am-typeahead__empty text-muted small px-3 py-2">No matches</li>';
                menu.classList.add("show");
                input.setAttribute("aria-expanded", "true");
                return;
            }
            menu.innerHTML = items.map(function (item, index) {
                var context = typeof options.describe === "function" ? options.describe(item) : "";
                var level = typeof options.indent === "function" ? Math.max(0, Math.min(8, parseInt(options.indent(item), 10) || 0)) : 0;
                return '<li role="option" class="am-typeahead__item' + (index === active ? " active" : "") + (level ? " am-typeahead__item--l" + level : "") + '" data-am-typeahead-index="' + index + '"' +
                    (index === active ? ' aria-selected="true"' : "") + ">" +
                    '<span class="am-typeahead__name">' + escapeHtml(field(item, "Name")) + "</span>" +
                    (context ? ' <span class="am-typeahead__context small text-muted">' + escapeHtml(context) + "</span>" : "") +
                    "</li>";
            }).join("");
            menu.classList.add("show");
            input.setAttribute("aria-expanded", "true");
        }

        function fetchSuggestions() {
            if (typeof options.source === "function") {
                // Local list: no network, so no stale responses to guard against.
                items = options.source((input.value || "").trim(), options.take || 20) || [];
                active = items.length ? 0 : -1;
                render();
                return;
            }
            var params = new URLSearchParams();
            params.set("level", options.level);
            params.set("q", (input.value || "").trim());
            params.set("take", String(options.take || 20));
            var extra = typeof options.params === "function" ? (options.params() || {}) : {};
            Object.keys(extra).forEach(function (key) {
                if (extra[key] !== null && extra[key] !== undefined && extra[key] !== "") {
                    params.set(key, extra[key]);
                }
            });

            var mySeq = ++seq;
            if (controller && typeof controller.abort === "function") {
                try { controller.abort(); } catch (e) { /* ignore */ }
            }
            controller = typeof AbortController !== "undefined" ? new AbortController() : null;
            var url = options.url + (options.url.indexOf("?") >= 0 ? "&" : "?") + params.toString();
            var fetchOptions = { credentials: "same-origin", headers: { Accept: "application/json", "X-Requested-With": "XMLHttpRequest" } };
            if (controller) {
                fetchOptions.signal = controller.signal;
            }

            fetch(url, fetchOptions)
                .then(function (response) {
                    if (!response.ok) {
                        throw new Error("HTTP " + response.status);
                    }
                    return response.json();
                })
                .then(function (data) {
                    if (mySeq !== seq || document.activeElement !== input) {
                        return; // a newer request was sent, or the user moved on
                    }
                    items = (data && (data.Items || data.items)) || [];
                    active = items.length ? 0 : -1;
                    render();
                })
                .catch(function (error) {
                    if (error && error.name === "AbortError") {
                        return;
                    }
                    if (mySeq === seq) {
                        items = [];
                        close();
                    }
                });
        }

        var debouncedFetch = debounce(fetchSuggestions, options.debounceMs || 200);

        function choose(index) {
            var item = items[index];
            if (!item) {
                return;
            }
            close();
            setValue(item);
            if (typeof options.onSelect === "function") {
                options.onSelect(item);
            }
        }

        function setValue(item) {
            selected = item || null;
            input.value = selected ? (field(selected, "Name") || "") : "";
            input.classList.toggle("border-primary", !!selected);
        }

        function clearValue(notify) {
            var had = !!selected;
            setValue(null);
            if (notify !== false && had && typeof options.onClear === "function") {
                options.onClear();
            }
        }

        input.addEventListener("focus", function () {
            if (blurTimer) {
                clearTimeout(blurTimer);
                blurTimer = null;
            }
            debouncedFetch.cancel();
            fetchSuggestions();
        });

        input.addEventListener("input", function () {
            if (!input.value.trim() && selected) {
                clearValue(true);
            }
            debouncedFetch();
        });

        input.addEventListener("keydown", function (event) {
            var key = event.key;
            if (key === "ArrowDown" || key === "ArrowUp") {
                if (!menu.classList.contains("show")) {
                    fetchSuggestions();
                    return;
                }
                event.preventDefault();
                if (items.length) {
                    active = key === "ArrowDown" ? (active + 1) % items.length : (active - 1 + items.length) % items.length;
                    render();
                }
            } else if (key === "Enter") {
                if (menu.classList.contains("show") && active >= 0) {
                    event.preventDefault();
                    choose(active);
                }
            } else if (key === "Escape") {
                close();
                setValue(selected);
            }
        });

        input.addEventListener("blur", function () {
            blurTimer = setTimeout(function () {
                blurTimer = null;
                debouncedFetch.cancel();
                seq++; // ignore anything still in flight
                close();
                // Typed text that was not picked does not filter: show the picked value again (or nothing).
                if (!input.value.trim()) {
                    clearValue(true);
                } else {
                    setValue(selected);
                }
            }, 150);
        });

        menu.addEventListener("mousedown", function (event) {
            // Keep focus in the input so blur does not close the list before the click lands.
            event.preventDefault();
        });

        menu.addEventListener("click", function (event) {
            var li = event.target && event.target.closest ? event.target.closest("[data-am-typeahead-index]") : null;
            if (li) {
                choose(parseInt(li.getAttribute("data-am-typeahead-index"), 10));
            }
        });

        return {
            setValue: setValue,
            clear: function () { clearValue(false); },
            getValue: function () { return selected; },
            close: close
        };
    }

    window.AmTypeahead = { attach: attach };
})(window);
