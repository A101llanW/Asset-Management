(function (root) {
    "use strict";

    // 2026-11-12: cascading Category > Type > Sub-type rules for the type-ahead pickers (Bulk Label Print).
    // Pure state logic (no DOM, no network) so it can be tested on its own.
    // - Picking a category limits types and sub-types to it (a type/sub-type from another category is cleared).
    // - Picking a type fills in its category and limits sub-types to it (a sub-type of another type is cleared).
    // - Picking a sub-type fills in its type and category.
    // - Clearing a parent clears its children.
    // Suggestion items come from AssetLabels/ClassificationSuggest: { Id, Name, CategoryId, CategoryName, TypeId, TypeName }.

    function str(value) {
        return value === null || value === undefined || value === "" ? null : String(value);
    }

    function pick(raw, key) {
        if (!raw) {
            return undefined;
        }
        if (raw[key] !== undefined) {
            return raw[key];
        }
        var lower = key.charAt(0).toLowerCase() + key.slice(1);
        return raw[lower];
    }

    function createState() {
        return { category: null, type: null, subType: null };
    }

    function selectCategory(state, raw) {
        var id = str(pick(raw, "Id"));
        if (!id) {
            return clear(state, "category");
        }
        state.category = { id: id, name: pick(raw, "Name") || "" };
        if (state.type && state.type.categoryId !== id) {
            state.type = null;
            state.subType = null;
        }
        if (state.subType && state.subType.categoryId !== id) {
            state.subType = null;
        }
        return state;
    }

    function selectType(state, raw) {
        var id = str(pick(raw, "Id"));
        if (!id) {
            return clear(state, "type");
        }
        var categoryId = str(pick(raw, "CategoryId"));
        state.type = { id: id, name: pick(raw, "Name") || "", categoryId: categoryId };
        if (categoryId) {
            state.category = { id: categoryId, name: pick(raw, "CategoryName") || (state.category && state.category.id === categoryId ? state.category.name : "") };
        }
        if (state.subType && state.subType.typeId !== id) {
            state.subType = null;
        }
        return state;
    }

    function selectSubType(state, raw) {
        var id = str(pick(raw, "Id"));
        if (!id) {
            return clear(state, "subType");
        }
        var typeId = str(pick(raw, "TypeId"));
        var categoryId = str(pick(raw, "CategoryId"));
        state.subType = { id: id, name: pick(raw, "Name") || "", typeId: typeId, categoryId: categoryId };
        if (typeId) {
            state.type = { id: typeId, name: pick(raw, "TypeName") || "", categoryId: categoryId };
        }
        if (categoryId) {
            state.category = { id: categoryId, name: pick(raw, "CategoryName") || "" };
        }
        return state;
    }

    function clear(state, level) {
        if (level === "category") {
            state.category = null;
            state.type = null;
            state.subType = null;
        } else if (level === "type") {
            state.type = null;
            state.subType = null;
        } else if (level === "subType") {
            state.subType = null;
        }
        return state;
    }

    // Query parameters for the suggestion request of one level (children are limited by the chosen parents).
    function suggestParams(state, level) {
        var params = {};
        if ((level === "type" || level === "subType") && state.category) {
            params.categoryId = state.category.id;
        }
        if (level === "subType" && state.type) {
            params.assetTypeId = state.type.id;
        }
        return params;
    }

    // Asset filter ids sent with the candidate search.
    function filterParams(state) {
        return {
            categoryId: state.category ? state.category.id : null,
            assetTypeId: state.type ? state.type.id : null,
            assetSubTypeId: state.subType ? state.subType.id : null
        };
    }

    var api = {
        createState: createState,
        selectCategory: selectCategory,
        selectType: selectType,
        selectSubType: selectSubType,
        clear: clear,
        suggestParams: suggestParams,
        filterParams: filterParams
    };

    if (typeof module !== "undefined" && module.exports) {
        module.exports = api;
    }
    if (root) {
        root.AmClassificationCascade = api;
    }
})(typeof window !== "undefined" ? window : this);
