(function () {
    "use strict";
    var root = document.getElementById("amFeedbackChat");
    if (!root) {
        return;
    }

    var panel = document.getElementById("amFeedbackPanel");
    var toggle = document.getElementById("amFeedbackToggle");
    var closeBtn = document.getElementById("amFeedbackClose");
    var threadsEl = document.getElementById("amFeedbackThreads");
    var threadEl = document.getElementById("amFeedbackThread");
    var form = document.getElementById("amFeedbackForm");
    var errorEl = document.getElementById("amFeedbackError");
    var badge = document.getElementById("amFeedbackBadge");
    var newBtn = document.getElementById("amFeedbackNew");
    var typeEl = document.getElementById("amFeedbackType");
    var currentId = null;

    function token() {
        var input = root.querySelector("input[name='__RequestVerificationToken']");
        return input ? input.value : "";
    }

    function showError(message) {
        if (!message) {
            errorEl.hidden = true;
            errorEl.textContent = "";
            return;
        }
        errorEl.hidden = false;
        errorEl.textContent = message;
    }

    function setBadge(count) {
        if (!count) {
            badge.hidden = true;
            badge.textContent = "0";
            return;
        }
        badge.hidden = false;
        badge.textContent = String(count);
    }

    function escapeHtml(value) {
        return String(value == null ? "" : value)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;");
    }

    function loadList() {
        fetch(root.getAttribute("data-list-url"), { credentials: "same-origin" })
            .then(function (r) { return r.json(); })
            .then(function (data) {
                setBadge(data.unread || 0);
                var html = "";
                (data.threads || []).forEach(function (thread) {
                    html += "<button type='button' data-id='" + thread.Id + "'>"
                        + escapeHtml(thread.Subject || thread.FeedbackType)
                        + " · " + escapeHtml(thread.Status) + "</button>";
                });
                threadsEl.innerHTML = html || "<p class='text-muted small mb-2'>No messages yet.</p>";
            })
            .catch(function () { showError("Could not load feedback."); });
    }

    function openThread(id) {
        currentId = id;
        fetch(root.getAttribute("data-thread-url") + "/" + id, { credentials: "same-origin" })
            .then(function (r) {
                if (r.status === 404) {
                    throw new Error("not found");
                }
                return r.json();
            })
            .then(function (data) {
                var html = "";
                (data.messages || []).forEach(function (message) {
                    html += "<div class='am-feedback-msg'><div class='small text-muted'>"
                        + escapeHtml(message.IsFromAdmin ? "Support" : (message.AuthorName || "You"))
                        + "</div>" + escapeHtml(message.Body);
                    if (message.ScreenshotStoredName) {
                        html += "<div><a href='" + root.getAttribute("data-screenshot-url") + "/" + message.Id + "' target='_blank' rel='noopener'>Screenshot</a></div>";
                    }
                    html += "</div>";
                });
                threadEl.innerHTML = html;
                threadEl.hidden = false;
                threadsEl.hidden = true;
                typeEl.parentNode.hidden = true;
                newBtn.hidden = false;
                loadList();
            })
            .catch(function () { showError("Could not open that thread."); });
    }

    function resetForm() {
        currentId = null;
        threadEl.hidden = true;
        threadEl.innerHTML = "";
        threadsEl.hidden = false;
        typeEl.parentNode.hidden = false;
        newBtn.hidden = true;
        form.reset();
        showError("");
    }

    toggle.addEventListener("click", function () {
        panel.hidden = !panel.hidden;
        if (!panel.hidden) {
            loadList();
        }
    });
    closeBtn.addEventListener("click", function () { panel.hidden = true; });
    newBtn.addEventListener("click", resetForm);
    threadsEl.addEventListener("click", function (event) {
        var button = event.target.closest("button[data-id]");
        if (button) {
            openThread(button.getAttribute("data-id"));
        }
    });

    form.addEventListener("submit", function (event) {
        event.preventDefault();
        showError("");
        var data = new FormData();
        data.append("__RequestVerificationToken", token());
        data.append("body", document.getElementById("amFeedbackBody").value);
        data.append("pageUrl", window.location.href);
        var file = document.getElementById("amFeedbackShot").files[0];
        if (file) {
            data.append("screenshot", file);
        }
        var url = root.getAttribute("data-create-url");
        if (currentId) {
            url = root.getAttribute("data-reply-url");
            data.append("id", currentId);
        } else {
            data.append("feedbackType", typeEl.value);
        }
        fetch(url, { method: "POST", body: data, credentials: "same-origin" })
            .then(function (r) { return r.json(); })
            .then(function (result) {
                if (!result.ok) {
                    showError(result.error || "Could not send.");
                    return;
                }
                if (result.id) {
                    openThread(result.id);
                } else if (currentId) {
                    openThread(currentId);
                }
                form.reset();
            })
            .catch(function () { showError("Could not send."); });
    });

    loadList();
})();
