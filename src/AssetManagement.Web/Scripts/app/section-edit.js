// Sections > Edit: a sub-group (a parent section is chosen) is grouping / filtering only, so the tag prefix,
// head, deputy, approval and visibility fields are hidden (the server also ignores them for sub-groups).
(function () {
    'use strict';
    var form = document.getElementById('am-section-form');
    if (!form) {
        return;
    }

    var parent = form.querySelector('select[name="ParentSectionId"]');
    if (!parent) {
        return;
    }

    function sync() {
        var isSubGroup = parent.value !== '';
        var own = form.querySelectorAll('[data-am-section-own-settings]');
        for (var i = 0; i < own.length; i++) {
            own[i].hidden = isSubGroup;
        }

        var note = form.querySelector('[data-am-subgroup-note]');
        if (note) {
            note.hidden = !isSubGroup;
        }
    }

    parent.addEventListener('change', sync);
    sync();
})();
