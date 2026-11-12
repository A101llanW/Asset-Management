(function () {
    "use strict";

    // 2026-11-12 15:28 EAT (Allan): Asset register "What" boxes, the same Category > Type > Sub-type type-ahead as Bulk Label
    // Print (AmTypeahead + AmClassificationCascade, suggestions from AssetLabels/ClassificationSuggest: this company, active
    // rows only). The choice goes to the hidden inputs CategoryId / AssetTypeId / AssetSubTypeId (already understood by the
    // register query); a change fires "change" on an input marked data-live-filter-watch, so live-filter.js reloads page 1.

    var LEVELS = [
        { key: "category", attr: "category", level: "category", hidden: "amAssetFilterCategoryId" },
        { key: "type", attr: "type", level: "type", hidden: "amAssetFilterAssetTypeId" },
        { key: "subType", attr: "subtype", level: "subtype", hidden: "amAssetFilterAssetSubTypeId" }
    ];

    function describe(key, item) {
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

    function init() {
        var form = document.getElementById("amAssetListFilterForm");
        var group = form ? form.querySelector("[data-am-asset-class-filters]") : null;
        if (!group || !window.AmTypeahead || !window.AmClassificationCascade) {
            return;
        }
        var url = group.getAttribute("data-classification-suggest-url");
        if (!url) {
            return;
        }
        var cascade = window.AmClassificationCascade;
        var state = cascade.createState();
        var pickers = {};
        var selectors = { category: cascade.selectCategory, type: cascade.selectType, subType: cascade.selectSubType };

        // Selection rendered by the server (names resolved for this company only).
        LEVELS.forEach(function (entry) {
            var hidden = document.getElementById(entry.hidden);
            if (hidden && hidden.value) {
                state[entry.key] = {
                    id: hidden.value,
                    name: hidden.getAttribute("data-am-name") || "",
                    categoryId: hidden.getAttribute("data-am-category-id") || null,
                    typeId: hidden.getAttribute("data-am-type-id") || null
                };
            }
        });

        function key() {
            var f = cascade.filterParams(state);
            return [f.categoryId || "", f.assetTypeId || "", f.assetSubTypeId || ""].join("|");
        }

        function sync() {
            LEVELS.forEach(function (entry) {
                var value = state[entry.key];
                var hidden = document.getElementById(entry.hidden);
                if (hidden) {
                    hidden.value = value ? value.id : "";
                    hidden.disabled = !value;
                }
                var picker = pickers[entry.key];
                if (picker) {
                    picker.setValue(value ? { Id: value.id, Name: value.name } : null);
                }
            });
        }

        function apply(mutator) {
            var before = key();
            mutator();
            sync();
            if (key() !== before) {
                var watched = document.getElementById("amAssetFilterCategoryId");
                if (watched) {
                    watched.dispatchEvent(new Event("change", { bubbles: true }));
                }
            }
        }

        LEVELS.forEach(function (entry) {
            pickers[entry.key] = window.AmTypeahead.attach({
                input: group.querySelector("[data-am-asset-class-" + entry.attr + "-text]"),
                menu: group.querySelector("[data-am-asset-class-" + entry.attr + "-menu]"),
                url: url,
                level: entry.level,
                params: function () { return cascade.suggestParams(state, entry.key); },
                describe: function (item) { return describe(entry.key, item); },
                onSelect: function (item) { apply(function () { selectors[entry.key](state, item); }); },
                onClear: function () { apply(function () { cascade.clear(state, entry.key); }); }
            });
        });
        sync();

        group.addEventListener("click", function (event) {
            var button = event.target && event.target.closest ? event.target.closest("[data-am-asset-class-clear]") : null;
            if (!button) {
                return;
            }
            var level = button.getAttribute("data-am-asset-class-clear");
            apply(function () { cascade.clear(state, level); });
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
