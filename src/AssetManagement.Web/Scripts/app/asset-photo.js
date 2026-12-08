/*
 * 2026-12-08 asset photo column (Allan): a small photo of the asset in every asset list, and the full photo
 * in a pop-up when the user hovers over it (or taps / clicks it, or presses Enter on it).
 *
 * Markup (Helpers/AssetPhotoHtmlHelpers.cs, or JS-built rows):
 *   <span class="am-asset-thumb is-empty" data-am-asset-photo="123" data-am-asset-name="Student desk"></span>
 *   <span class="am-asset-thumb" data-am-asset-photo-for="#RequestedAssetId" hidden></span>  (preview of a drop-down)
 *
 * One request per page asks which assets have a photo (AssetPhotos/Index). Thumbnails load only when they
 * come near the screen. Assets with no photo keep the placeholder; a failed image also falls back to it.
 * Hover opens the pop-up and moving the mouse away closes it. A tap or click keeps it open until the
 * close button, Esc or a click outside the photo.
 */
(function (window, document) {
    "use strict";

    if (window.AmAssetPhoto) {
        return;
    }

    var config = document.getElementById("amAssetPhotoConfig");
    if (!config || !document.querySelectorAll) {
        return;
    }

    var indexUrl = config.getAttribute("data-index-url") || "";
    var thumbUrl = config.getAttribute("data-thumb-url") || "";
    var fullUrl = config.getAttribute("data-full-url") || "";
    if (!indexUrl || !thumbUrl || !fullUrl) {
        return;
    }

    var MAX_IDS_PER_REQUEST = 200;
    var HOVER_OPEN_DELAY_MS = 120;
    var PLACEHOLDER_SVG = '<svg class="am-asset-thumb__icon" viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><rect x="3" y="5" width="18" height="14" rx="2"></rect><circle cx="9" cy="10" r="1.6"></circle><path d="M21 16l-5-5-8 8"></path></svg>';
    var ALLOWED_UPLOAD_TYPES = ["image/jpeg", "image/pjpeg", "image/png", "image/gif"];

    var versions = {};
    var pending = {};
    var inFlight = {};
    var flushTimer = null;
    var scanTimer = null;
    var hoverTimer = null;
    var lazyObserver = typeof window.IntersectionObserver === "function"
        ? new window.IntersectionObserver(onIntersect, { rootMargin: "200px 0px" })
        : null;

    var modal = null;
    var modalImg = null;
    var modalCaption = null;
    var modalClose = null;
    var openFor = null;
    var pinned = false;
    var focusBeforeOpen = null;

    function withParams(base, params) {
        return base + (base.indexOf("?") === -1 ? "?" : "&") + params;
    }

    function imageUrl(base, id, version) {
        return withParams(base, "id=" + encodeURIComponent(id) + "&v=" + encodeURIComponent(version));
    }

    function closestThumb(node) {
        while (node && node !== document) {
            if (node.nodeType === 1 && node.classList && node.classList.contains("am-asset-thumb")) {
                return node;
            }
            node = node.parentNode;
        }
        return null;
    }

    function assetIdOf(el) {
        var id = parseInt(el.getAttribute("data-am-asset-photo") || "", 10);
        return id > 0 ? id : 0;
    }

    function assetNameOf(el) {
        return (el.getAttribute("data-am-asset-name") || "").trim();
    }

    function ensurePlaceholder(el) {
        if (!el.querySelector("svg") && !el.querySelector("img")) {
            el.innerHTML = PLACEHOLDER_SVG;
        }
    }

    function resetThumb(el) {
        if (lazyObserver) {
            lazyObserver.unobserve(el);
        }
        el.removeAttribute("data-am-photo-bound");
        el.removeAttribute("data-am-photo-loaded");
        el.removeAttribute("data-am-photo-version");
        el.removeAttribute("tabindex");
        el.removeAttribute("role");
        el.removeAttribute("aria-label");
        el.classList.remove("has-photo");
        el.classList.add("is-empty");
        el.setAttribute("title", "No photo yet");
        el.innerHTML = PLACEHOLDER_SVG;
    }

    function markNoPhoto(el) {
        el.classList.remove("has-photo");
        el.classList.add("is-empty");
        el.removeAttribute("tabindex");
        el.removeAttribute("role");
        el.removeAttribute("aria-label");
        el.setAttribute("title", "No photo yet");
        ensurePlaceholder(el);
    }

    function apply(el, id) {
        var version = versions[id];
        if (!version) {
            markNoPhoto(el);
            return;
        }

        var name = assetNameOf(el);
        el.classList.add("has-photo");
        el.setAttribute("data-am-photo-version", String(version));
        el.setAttribute("tabindex", "0");
        el.setAttribute("role", "button");
        el.setAttribute("aria-label", name ? "View photo of " + name : "View asset photo");
        el.removeAttribute("title");

        if (el.getAttribute("data-am-photo-loaded") === String(version)) {
            return;
        }

        if (lazyObserver) {
            lazyObserver.observe(el);
        } else {
            loadThumb(el);
        }
    }

    function applyAll(id) {
        var nodes = document.querySelectorAll('[data-am-asset-photo="' + id + '"]');
        for (var i = 0; i < nodes.length; i++) {
            if (nodes[i].getAttribute("data-am-photo-bound") === String(id)) {
                apply(nodes[i], id);
            }
        }
    }

    function loadThumb(el) {
        var id = assetIdOf(el);
        var version = versions[id];
        if (!id || !version) {
            return;
        }

        var img = new window.Image();
        img.alt = "";
        img.decoding = "async";
        img.onload = function () {
            if (assetIdOf(el) !== id) {
                return;
            }
            el.innerHTML = "";
            el.appendChild(img);
            el.classList.remove("is-empty");
            el.setAttribute("data-am-photo-loaded", String(version));
        };
        img.onerror = function () {
            if (assetIdOf(el) === id) {
                markNoPhoto(el);
            }
        };
        img.src = imageUrl(thumbUrl, id, version);
    }

    function onIntersect(entries) {
        for (var i = 0; i < entries.length; i++) {
            if (entries[i].isIntersecting) {
                lazyObserver.unobserve(entries[i].target);
                loadThumb(entries[i].target);
            }
        }
    }

    function requestBatch(batch) {
        for (var i = 0; i < batch.length; i++) {
            inFlight[batch[i]] = true;
        }

        var finish = function (photos) {
            for (var j = 0; j < batch.length; j++) {
                var id = batch[j];
                delete inFlight[id];
                var version = photos && Object.prototype.hasOwnProperty.call(photos, String(id)) ? parseInt(photos[String(id)], 10) : 0;
                versions[id] = version > 0 ? version : 0;
                applyAll(id);
            }
        };

        var url = withParams(indexUrl, "ids=" + batch.join(","));
        if (typeof window.fetch === "function") {
            window.fetch(url, { credentials: "same-origin", headers: { "Accept": "application/json", "X-Requested-With": "XMLHttpRequest" } })
                .then(function (response) { return response.ok ? response.json() : null; })
                .then(function (payload) { finish(payload && payload.photos); })
                .catch(function () { finish(null); });
            return;
        }

        var xhr = new window.XMLHttpRequest();
        xhr.open("GET", url, true);
        xhr.setRequestHeader("Accept", "application/json");
        xhr.setRequestHeader("X-Requested-With", "XMLHttpRequest");
        xhr.onreadystatechange = function () {
            if (xhr.readyState !== 4) {
                return;
            }
            var photos = null;
            if (xhr.status >= 200 && xhr.status < 300) {
                try { photos = JSON.parse(xhr.responseText).photos; } catch (e) { photos = null; }
            }
            finish(photos);
        };
        xhr.send();
    }

    function flush() {
        flushTimer = null;
        var ids = [];
        for (var key in pending) {
            if (Object.prototype.hasOwnProperty.call(pending, key) && !inFlight[key]) {
                ids.push(parseInt(key, 10));
            }
        }
        pending = {};
        while (ids.length) {
            requestBatch(ids.splice(0, MAX_IDS_PER_REQUEST));
        }
    }

    function bindSelectPreviews(root) {
        var previews = root.querySelectorAll ? root.querySelectorAll("[data-am-asset-photo-for]") : [];
        for (var i = 0; i < previews.length; i++) {
            bindSelectPreview(previews[i]);
        }
    }

    function bindSelectPreview(preview) {
        if (preview.getAttribute("data-am-photo-select-bound") === "true") {
            return;
        }
        var select = document.querySelector(preview.getAttribute("data-am-asset-photo-for"));
        if (!select) {
            return;
        }
        preview.setAttribute("data-am-photo-select-bound", "true");

        var update = function () {
            var value = parseInt(select.value || "", 10);
            var option = select.options && select.selectedIndex >= 0 ? select.options[select.selectedIndex] : null;
            if (assetIdOf(preview) === (value > 0 ? value : 0)) {
                return;
            }
            resetThumb(preview);
            if (value > 0) {
                preview.setAttribute("data-am-asset-photo", String(value));
                preview.setAttribute("data-am-asset-name", option ? (option.text || "").trim() : "");
                preview.hidden = false;
                scan(preview.parentNode || document);
            } else {
                preview.removeAttribute("data-am-asset-photo");
                preview.hidden = true;
            }
        };
        select.addEventListener("change", update);
        update();
    }

    function scan(root) {
        root = root || document;
        bindSelectPreviews(root);
        var nodes = root.querySelectorAll ? root.querySelectorAll("[data-am-asset-photo]") : [];
        for (var i = 0; i < nodes.length; i++) {
            var el = nodes[i];
            var id = assetIdOf(el);
            if (!id || el.getAttribute("data-am-photo-bound") === String(id)) {
                continue;
            }
            el.setAttribute("data-am-photo-bound", String(id));
            if (!el.classList.contains("am-asset-thumb")) {
                el.classList.add("am-asset-thumb");
            }
            ensurePlaceholder(el);
            if (Object.prototype.hasOwnProperty.call(versions, id)) {
                apply(el, id);
            } else {
                pending[id] = true;
            }
        }
        if (!flushTimer) {
            flushTimer = window.setTimeout(flush, 30);
        }
    }

    function scheduleScan() {
        if (scanTimer) {
            return;
        }
        scanTimer = window.setTimeout(function () {
            scanTimer = null;
            scan(document);
            if (openFor && !document.body.contains(openFor)) {
                closeModal();
            }
        }, 60);
    }

    function ensureModal() {
        if (modal) {
            return;
        }
        modal = document.createElement("div");
        modal.className = "am-photo-modal";
        modal.hidden = true;
        modal.setAttribute("role", "dialog");
        modal.setAttribute("aria-modal", "false");
        modal.setAttribute("aria-hidden", "true");
        modal.setAttribute("aria-label", "Asset photo");
        modal.innerHTML = '<div class="am-photo-modal__backdrop" data-am-photo-close></div>'
            + '<figure class="am-photo-modal__dialog">'
            + '<button type="button" class="am-photo-modal__close" data-am-photo-close aria-label="Close photo">&times;</button>'
            + '<div class="am-photo-modal__frame"><div class="am-photo-modal__loading">Loading photo&hellip;</div><img class="am-photo-modal__img" alt="" /></div>'
            + '<figcaption class="am-photo-modal__caption"></figcaption>'
            + "</figure>";
        document.body.appendChild(modal);
        modalImg = modal.querySelector(".am-photo-modal__img");
        modalCaption = modal.querySelector(".am-photo-modal__caption");
        modalClose = modal.querySelector(".am-photo-modal__close");
        modal.addEventListener("click", function (event) {
            var node = event.target;
            while (node && node !== modal) {
                if (node.hasAttribute && node.hasAttribute("data-am-photo-close")) {
                    closeModal();
                    return;
                }
                node = node.parentNode;
            }
        });
        modalImg.addEventListener("load", function () {
            modal.classList.remove("is-loading");
        });
        modalImg.addEventListener("error", function () {
            modal.classList.remove("is-loading");
            modal.classList.add("is-error");
            modal.querySelector(".am-photo-modal__loading").textContent = "The photo could not be loaded.";
        });
    }

    function openModal(el, pin) {
        var id = assetIdOf(el);
        var version = versions[id];
        if (!id || !version) {
            return;
        }
        ensureModal();
        window.clearTimeout(hoverTimer);

        if (pin && !pinned) {
            focusBeforeOpen = document.activeElement;
        }
        openFor = el;
        pinned = !!pin;

        var name = assetNameOf(el);
        var src = imageUrl(fullUrl, id, version);
        modal.classList.remove("is-error");
        modal.querySelector(".am-photo-modal__loading").textContent = "Loading photo\u2026";
        if (modalImg.getAttribute("src") !== src) {
            modal.classList.add("is-loading");
            modalImg.setAttribute("src", src);
        }
        modalImg.alt = name ? "Photo of " + name : "Asset photo";
        modalCaption.textContent = name;
        modal.classList.toggle("is-pinned", pinned);
        modal.setAttribute("aria-modal", pinned ? "true" : "false");
        modal.hidden = false;
        modal.setAttribute("aria-hidden", "false");
        modal.classList.add("is-open");
        if (pinned && modalClose) {
            modalClose.focus();
        }
    }

    function closeModal() {
        window.clearTimeout(hoverTimer);
        if (!modal || modal.hidden) {
            openFor = null;
            pinned = false;
            return;
        }
        var wasPinned = pinned;
        modal.classList.remove("is-open", "is-pinned");
        modal.hidden = true;
        modal.setAttribute("aria-hidden", "true");
        openFor = null;
        pinned = false;
        if (wasPinned && focusBeforeOpen && typeof focusBeforeOpen.focus === "function" && document.body.contains(focusBeforeOpen)) {
            focusBeforeOpen.focus();
        }
        focusBeforeOpen = null;
    }

    document.addEventListener("mouseover", function (event) {
        var el = closestThumb(event.target);
        if (!el || !el.classList.contains("has-photo") || pinned) {
            return;
        }
        if (openFor === el) {
            return;
        }
        window.clearTimeout(hoverTimer);
        hoverTimer = window.setTimeout(function () { openModal(el, false); }, HOVER_OPEN_DELAY_MS);
    });

    document.addEventListener("mouseout", function (event) {
        var el = closestThumb(event.target);
        if (!el) {
            return;
        }
        if (event.relatedTarget && el.contains(event.relatedTarget)) {
            return;
        }
        window.clearTimeout(hoverTimer);
        if (!pinned && openFor === el) {
            closeModal();
        }
    });

    // Capture phase: a click on a photo opens it and does not reach row click handlers.
    document.addEventListener("click", function (event) {
        var el = closestThumb(event.target);
        if (!el || !el.classList.contains("has-photo")) {
            return;
        }
        event.preventDefault();
        event.stopPropagation();
        if (pinned && openFor === el) {
            closeModal();
        } else {
            openModal(el, true);
        }
    }, true);

    document.addEventListener("keydown", function (event) {
        var key = event.key || "";
        if ((key === "Escape" || key === "Esc" || event.keyCode === 27) && modal && !modal.hidden) {
            event.preventDefault();
            closeModal();
            return;
        }
        if (key === "Enter" || key === " " || key === "Spacebar") {
            var el = closestThumb(event.target);
            if (el && el.classList.contains("has-photo") && el === document.activeElement) {
                event.preventDefault();
                openModal(el, true);
            }
        }
    });

    // Photo field on the asset create / edit forms: check type and size before upload.
    document.addEventListener("change", function (event) {
        var input = event.target;
        if (!input || !input.hasAttribute || !input.hasAttribute("data-am-asset-photo-input") || !input.files) {
            return;
        }
        var holder = input.parentNode;
        var error = holder ? holder.querySelector("[data-am-asset-photo-input-error]") : null;
        var maxBytes = parseInt(input.getAttribute("data-max-bytes") || "0", 10);
        var file = input.files.length ? input.files[0] : null;
        var message = "";
        if (file) {
            var type = (file.type || "").toLowerCase();
            if (type && ALLOWED_UPLOAD_TYPES.indexOf(type) === -1) {
                message = "The photo must be a JPG, PNG or GIF image.";
            } else if (maxBytes > 0 && file.size > maxBytes) {
                message = "The photo is larger than 5 MB. Use a smaller photo.";
            }
        }
        if (message) {
            input.value = "";
        }
        if (error) {
            error.textContent = message;
            error.classList.toggle("d-none", !message);
        }
    });

    if (typeof window.MutationObserver === "function") {
        new window.MutationObserver(function (mutations) {
            for (var i = 0; i < mutations.length; i++) {
                if (mutations[i].addedNodes && mutations[i].addedNodes.length) {
                    scheduleScan();
                    return;
                }
            }
        }).observe(document.body, { childList: true, subtree: true });
    }

    window.AmAssetPhoto = {
        refresh: function (root) { scan(root || document); },
        close: closeModal
    };

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", function () { scan(document); });
    } else {
        scan(document);
    }
})(window, document);
