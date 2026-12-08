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
 * Hover opens the pop-up. It stays open while the pointer moves from the thumbnail into the pop-up and
 * while the pointer is over it, and closes a moment after the pointer leaves both. A tap or click keeps it
 * open until the close button, Esc or a click outside the photo.
 *
 * 2026-12-08 several photos per asset (Allan): an asset can have many photos. The list thumbnail shows the
 * list photo (the newest) and a small count badge when there are more. The pop-up is a slideshow of all the
 * photos: next / back arrows, the Left and Right arrow keys, swipe on touch screens and a counter like "2 / 5".
 * On hover it moves to the next photo by itself, and stops while the pointer is over the pop-up, so the
 * arrows can be clicked at once. After a tap or click the user moves through the photos.
 * With one photo there are no arrows and no counter.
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
    var listUrl = config.getAttribute("data-list-url") || "";
    var thumbUrl = config.getAttribute("data-thumb-url") || "";
    var fullUrl = config.getAttribute("data-full-url") || "";
    if (!indexUrl || !thumbUrl || !fullUrl) {
        return;
    }

    var MAX_IDS_PER_REQUEST = 200;
    var HOVER_OPEN_DELAY_MS = 120;
    var HOVER_SLIDE_MS = 2200;
    // Time to move the pointer from a thumbnail into the pop-up before it closes. Also the time the pointer must
    // rest on another thumbnail before an open pop-up moves to that asset (so crossing rows does not switch it).
    var HOVER_CLOSE_DELAY_MS = 450;
    var HOVER_SWITCH_DELAY_MS = 450;
    var SWIPE_MIN_PX = 40;
    var PLACEHOLDER_SVG = '<svg class="am-asset-thumb__icon" viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><rect x="3" y="5" width="18" height="14" rx="2"></rect><circle cx="9" cy="10" r="1.6"></circle><path d="M21 16l-5-5-8 8"></path></svg>';
    var ALLOWED_UPLOAD_TYPES = ["image/jpeg", "image/pjpeg", "image/png", "image/gif"];

    var versions = {};
    var counts = {};
    var photoLists = {};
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
    var modalPrev = null;
    var modalNext = null;
    var modalCounter = null;
    var modalDialog = null;
    var closeTimer = null;
    var pointerInDialog = false;
    var slides = [];
    var slideIndex = 0;
    var slideAssetId = 0;
    var slideTimer = null;
    var touchStartX = null;

    function withParams(base, params) {
        return base + (base.indexOf("?") === -1 ? "?" : "&") + params;
    }

    function imageUrl(base, id, version) {
        return withParams(base, "id=" + encodeURIComponent(id) + "&v=" + encodeURIComponent(version));
    }

    function slideUrl(id, documentId) {
        return withParams(fullUrl, "id=" + encodeURIComponent(id) + "&doc=" + encodeURIComponent(documentId) + "&v=" + encodeURIComponent(documentId));
    }

    function photoCountOf(id) {
        var count = counts[id] || 0;
        return count > 0 ? count : (versions[id] ? 1 : 0);
    }

    function setBadge(el) {
        var old = el.querySelector(".am-asset-thumb__count");
        if (old) {
            old.parentNode.removeChild(old);
        }
        var count = el.classList.contains("has-photo") ? photoCountOf(assetIdOf(el)) : 0;
        el.classList.toggle("has-many", count > 1);
        if (count > 1) {
            var badge = document.createElement("span");
            badge.className = "am-asset-thumb__count";
            badge.setAttribute("aria-hidden", "true");
            badge.textContent = String(count);
            el.appendChild(badge);
        }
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
        el.classList.remove("has-photo", "has-many");
        el.classList.add("is-empty");
        el.setAttribute("title", "No photo yet");
        el.innerHTML = PLACEHOLDER_SVG;
    }

    function markNoPhoto(el) {
        el.classList.remove("has-photo", "has-many");
        var badge = el.querySelector(".am-asset-thumb__count");
        if (badge) {
            badge.parentNode.removeChild(badge);
        }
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
        var count = photoCountOf(id);
        el.setAttribute("aria-label", count > 1
            ? "View " + count + " photos of " + (name || "the asset")
            : (name ? "View photo of " + name : "View asset photo"));
        el.removeAttribute("title");
        setBadge(el);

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
            setBadge(el);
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

        var finish = function (payload) {
            var photos = payload && payload.photos;
            var photoCounts = payload && payload.counts;
            for (var j = 0; j < batch.length; j++) {
                var id = batch[j];
                delete inFlight[id];
                var version = photos && Object.prototype.hasOwnProperty.call(photos, String(id)) ? parseInt(photos[String(id)], 10) : 0;
                var count = photoCounts && Object.prototype.hasOwnProperty.call(photoCounts, String(id)) ? parseInt(photoCounts[String(id)], 10) : 0;
                versions[id] = version > 0 ? version : 0;
                counts[id] = version > 0 ? (count > 0 ? count : 1) : 0;
                if (photoLists[id] && photoLists[id].version !== versions[id]) {
                    delete photoLists[id];
                }
                applyAll(id);
            }
        };

        var url = withParams(indexUrl, "ids=" + batch.join(","));
        if (typeof window.fetch === "function") {
            window.fetch(url, { credentials: "same-origin", headers: { "Accept": "application/json", "X-Requested-With": "XMLHttpRequest" } })
                .then(function (response) { return response.ok ? response.json() : null; })
                .then(function (payload) { finish(payload); })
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
            var payload = null;
            if (xhr.status >= 200 && xhr.status < 300) {
                try { payload = JSON.parse(xhr.responseText); } catch (e) { payload = null; }
            }
            finish(payload);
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

    function getJson(url, done) {
        if (typeof window.fetch === "function") {
            window.fetch(url, { credentials: "same-origin", headers: { "Accept": "application/json", "X-Requested-With": "XMLHttpRequest" } })
                .then(function (response) { return response.ok ? response.json() : null; })
                .then(function (payload) { done(payload); })
                .catch(function () { done(null); });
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
            var payload = null;
            if (xhr.status >= 200 && xhr.status < 300) {
                try { payload = JSON.parse(xhr.responseText); } catch (e) { payload = null; }
            }
            done(payload);
        };
        xhr.send();
    }

    /* The photo document ids of one asset, newest first. One request per asset and list photo version. */
    function loadPhotoList(id, done) {
        var version = versions[id];
        var cached = photoLists[id];
        if (cached && cached.version === version) {
            if (cached.docs) {
                done(cached.docs);
            } else {
                cached.waiting.push(done);
            }
            return;
        }
        if (!listUrl || photoCountOf(id) <= 1) {
            done([version]);
            return;
        }
        var entry = { version: version, docs: null, waiting: [done] };
        photoLists[id] = entry;
        getJson(withParams(listUrl, "id=" + encodeURIComponent(id)), function (payload) {
            var docs = [];
            var list = payload && payload.photos;
            if (list && list.length) {
                for (var i = 0; i < list.length; i++) {
                    var documentId = parseInt(list[i], 10);
                    if (documentId > 0 && docs.indexOf(documentId) === -1) {
                        docs.push(documentId);
                    }
                }
            }
            if (!docs.length) {
                docs = [version];
                delete photoLists[id];
            } else {
                entry.docs = docs;
            }
            var waiting = entry.waiting;
            entry.waiting = [];
            for (var j = 0; j < waiting.length; j++) {
                waiting[j](docs);
            }
        });
    }

    function stopSlideTimer() {
        if (slideTimer) {
            window.clearInterval(slideTimer);
            slideTimer = null;
        }
    }

    function startSlideTimer() {
        stopSlideTimer();
        if (!pinned && !pointerInDialog && slides.length > 1 && modal && !modal.hidden) {
            slideTimer = window.setInterval(function () { showSlide(slideIndex + 1); }, HOVER_SLIDE_MS);
        }
    }

    function preload(documentId) {
        if (documentId && slideAssetId) {
            var img = new window.Image();
            img.decoding = "async";
            img.src = slideUrl(slideAssetId, documentId);
        }
    }

    function showSlide(index) {
        if (!modal || !slides.length || !slideAssetId) {
            return;
        }
        var total = slides.length;
        slideIndex = ((index % total) + total) % total;
        var src = slideUrl(slideAssetId, slides[slideIndex]);
        modal.classList.remove("is-error");
        modal.querySelector(".am-photo-modal__loading").textContent = "Loading photo\u2026";
        if (modalImg.getAttribute("src") !== src) {
            modal.classList.add("is-loading");
            modalImg.setAttribute("src", src);
        }
        var many = total > 1;
        modal.classList.toggle("has-many", many);
        modalPrev.hidden = !many;
        modalNext.hidden = !many;
        modalCounter.hidden = !many;
        modalCounter.textContent = many ? (slideIndex + 1) + " / " + total : "";
        var name = openFor ? assetNameOf(openFor) : "";
        var label = name ? "Photo of " + name : "Asset photo";
        modalImg.alt = many ? label + ", " + (slideIndex + 1) + " of " + total : label;
        if (many) {
            preload(slides[(slideIndex + 1) % total]);
        }
    }

    function stepSlide(delta) {
        if (slides.length > 1) {
            showSlide(slideIndex + delta);
            startSlideTimer();
        }
    }

    function inDialog(node) {
        return !!(modalDialog && node && node.nodeType && modalDialog.contains(node));
    }

    function cancelHoverClose() {
        if (closeTimer) {
            window.clearTimeout(closeTimer);
            closeTimer = null;
        }
    }

    function scheduleHoverClose() {
        cancelHoverClose();
        closeTimer = window.setTimeout(function () {
            closeTimer = null;
            if (!pinned && !pointerInDialog) {
                closeModal();
            }
        }, HOVER_CLOSE_DELAY_MS);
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
            + '<div class="am-photo-modal__frame"><div class="am-photo-modal__loading">Loading photo&hellip;</div><img class="am-photo-modal__img" alt="" />'
            + '<button type="button" class="am-photo-modal__nav am-photo-modal__nav--prev" data-am-photo-prev aria-label="Previous photo" hidden>&#8249;</button>'
            + '<button type="button" class="am-photo-modal__nav am-photo-modal__nav--next" data-am-photo-next aria-label="Next photo" hidden>&#8250;</button>'
            + '</div>'
            + '<div class="am-photo-modal__counter" aria-live="polite" hidden></div>'
            + '<figcaption class="am-photo-modal__caption"></figcaption>'
            + "</figure>";
        document.body.appendChild(modal);
        modalImg = modal.querySelector(".am-photo-modal__img");
        modalCaption = modal.querySelector(".am-photo-modal__caption");
        modalClose = modal.querySelector(".am-photo-modal__close");
        modalPrev = modal.querySelector("[data-am-photo-prev]");
        modalNext = modal.querySelector("[data-am-photo-next]");
        modalCounter = modal.querySelector(".am-photo-modal__counter");
        modalDialog = modal.querySelector(".am-photo-modal__dialog");
        modal.addEventListener("click", function (event) {
            var node = event.target;
            while (node && node !== modal) {
                if (node.hasAttribute && node.hasAttribute("data-am-photo-prev")) {
                    stepSlide(-1);
                    return;
                }
                if (node.hasAttribute && node.hasAttribute("data-am-photo-next")) {
                    stepSlide(1);
                    return;
                }
                if (node.hasAttribute && node.hasAttribute("data-am-photo-close")) {
                    closeModal();
                    return;
                }
                node = node.parentNode;
            }
            // A click on the photo of a hover pop-up keeps it open (same as a click on the thumbnail).
            if (!pinned && openFor && inDialog(event.target)) {
                openModal(openFor, true);
            }
        });
        var frame = modal.querySelector(".am-photo-modal__frame");
        frame.addEventListener("touchstart", function (event) {
            touchStartX = event.touches && event.touches.length === 1 ? event.touches[0].clientX : null;
        }, { passive: true });
        frame.addEventListener("touchend", function (event) {
            if (touchStartX === null || !event.changedTouches || !event.changedTouches.length) {
                return;
            }
            var dx = event.changedTouches[0].clientX - touchStartX;
            touchStartX = null;
            if (Math.abs(dx) >= SWIPE_MIN_PX) {
                stepSlide(dx < 0 ? 1 : -1);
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
        cancelHoverClose();

        if (pin && !pinned) {
            focusBeforeOpen = document.activeElement;
        }
        var sameAsset = openFor === el && slideAssetId === id && !modal.hidden;
        openFor = el;
        pinned = !!pin;

        var name = assetNameOf(el);
        if (!sameAsset) {
            slideAssetId = id;
            slides = [version];
            slideIndex = 0;
        }
        modalCaption.textContent = name;
        modal.classList.toggle("is-pinned", pinned);
        modal.setAttribute("aria-modal", pinned ? "true" : "false");
        modal.hidden = false;
        modal.setAttribute("aria-hidden", "false");
        modal.classList.add("is-open");
        showSlide(slideIndex);
        startSlideTimer();
        if (!sameAsset) {
            // After the pop-up is shown: a cached list calls back at once.
            loadPhotoList(id, function (docs) {
                if (openFor !== el || slideAssetId !== id || !modal || modal.hidden) {
                    return;
                }
                var current = slides[slideIndex];
                slides = docs.slice(0);
                var at = slides.indexOf(current);
                showSlide(at >= 0 ? at : 0);
                startSlideTimer();
            });
        }
        if (pinned && modalClose) {
            modalClose.focus();
        }
    }

    function closeModal() {
        window.clearTimeout(hoverTimer);
        cancelHoverClose();
        pointerInDialog = false;
        stopSlideTimer();
        slideAssetId = 0;
        slides = [];
        slideIndex = 0;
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
        if (modal && !modal.hidden && inDialog(event.target)) {
            // The pointer is over the hover pop-up: keep it open and stop the slideshow so the arrows can be used.
            if (!pinned && !pointerInDialog) {
                pointerInDialog = true;
                cancelHoverClose();
                window.clearTimeout(hoverTimer);
                stopSlideTimer();
            }
            return;
        }
        var el = closestThumb(event.target);
        if (!el || !el.classList.contains("has-photo") || pinned) {
            return;
        }
        if (openFor === el) {
            cancelHoverClose();
            window.clearTimeout(hoverTimer);
            return;
        }
        window.clearTimeout(hoverTimer);
        var isOpen = modal && !modal.hidden;
        if (isOpen) {
            // Keep the open pop-up while the pointer rests here; it moves to this asset after the switch delay.
            cancelHoverClose();
        }
        var delay = isOpen ? HOVER_SWITCH_DELAY_MS : HOVER_OPEN_DELAY_MS;
        hoverTimer = window.setTimeout(function () { openModal(el, false); }, delay);
    });

    document.addEventListener("mouseout", function (event) {
        if (modal && !modal.hidden && inDialog(event.target)) {
            if (inDialog(event.relatedTarget)) {
                return;
            }
            // The pointer left the pop-up: start the slideshow again and close soon, unless it is back on the thumbnail.
            pointerInDialog = false;
            if (!pinned) {
                startSlideTimer();
                if (!(openFor && event.relatedTarget && openFor.contains(event.relatedTarget))) {
                    scheduleHoverClose();
                }
            }
            return;
        }
        var el = closestThumb(event.target);
        if (!el) {
            return;
        }
        if (event.relatedTarget && el.contains(event.relatedTarget)) {
            return;
        }
        window.clearTimeout(hoverTimer);
        if (!pinned && modal && !modal.hidden) {
            scheduleHoverClose();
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
        if (modal && !modal.hidden && slides.length > 1
            && (key === "ArrowRight" || key === "Right" || key === "ArrowLeft" || key === "Left" || event.keyCode === 37 || event.keyCode === 39)) {
            event.preventDefault();
            stepSlide(key === "ArrowLeft" || key === "Left" || event.keyCode === 37 ? -1 : 1);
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
        var maxFiles = parseInt(input.getAttribute("data-max-files") || "0", 10);
        var message = "";
        if (maxFiles > 0 && input.files.length > maxFiles) {
            message = "Add at most " + maxFiles + " photos at a time.";
        }
        for (var i = 0; !message && i < input.files.length; i++) {
            var file = input.files[i];
            var prefix = input.files.length > 1 ? file.name + ": " : "";
            var type = (file.type || "").toLowerCase();
            if (type && ALLOWED_UPLOAD_TYPES.indexOf(type) === -1) {
                message = prefix + "The photo must be a JPG, PNG or GIF image.";
            } else if (maxBytes > 0 && file.size > maxBytes) {
                message = prefix + "The photo is larger than 5 MB. Use a smaller photo.";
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
