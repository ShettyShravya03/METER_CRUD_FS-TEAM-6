// Header bell + notification actions. All calls go to this site's own
// /ajax/notifications endpoints; the JWT never reaches the browser.
(function () {
    const csrf =
        document.querySelector('meta[name="csrf-token"]')?.content ?? "";

    async function post(url) {
        try {
            const res = await fetch(url, {
                method: "POST",
                credentials: "same-origin",
                headers: { RequestVerificationToken: csrf }
            });
            return res.ok && !res.redirected;
        } catch {
            return false;
        }
    }

    // Used by the notifications page buttons (rendered in _DataTable).
    window.markNotificationRead = async function (button) {
        button.disabled = true;

        if (await post(`/ajax/notifications/${button.dataset.id}/read`)) {
            location.reload();
        } else {
            button.disabled = false;
            showToast("Could not mark the notification as read.");
        }
    };

    window.markAllNotificationsRead = async function (button) {
        button.disabled = true;

        if (await post("/ajax/notifications/read-all")) {
            location.reload();
        } else {
            button.disabled = false;
            showToast("Could not mark notifications as read.");
        }
    };

    const control = document.getElementById("notif-control");
    const badge = document.getElementById("notif-badge");
    const list = document.getElementById("notif-list");
    const readAll = document.getElementById("notif-read-all");

    if (!control || !badge || !list) return;

    function setCount(count) {
        badge.textContent = count > 99 ? "99+" : String(count);
        badge.hidden = count <= 0;
        readAll.disabled = count <= 0;
    }

    function message(text) {
        const li = document.createElement("li");
        li.className = "notif-empty";
        li.textContent = text;
        list.replaceChildren(li);
    }

    function render(data) {
        setCount(data.unreadCount);

        if (!data.latest.length) {
            message("No notifications.");
            return;
        }

        list.replaceChildren(...data.latest.map(n => {
            const li = document.createElement("li");
            li.className = "notif-item" + (n.isRead ? "" : " unread");

            const type = document.createElement("strong");
            type.textContent = n.type;

            const text = document.createElement("span");
            text.textContent = n.message;

            const time = document.createElement("small");
            time.textContent = new Date(n.timestamp).toLocaleString();

            li.append(type, text, time);

            if (!n.isRead) {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "btn btn-link btn-sm p-0";
                button.textContent = "Mark as read";
                button.addEventListener("click", async () => {
                    button.disabled = true;
                    if (await post(`/ajax/notifications/${n.id}/read`)) {
                        load();
                    } else {
                        button.disabled = false;
                        showToast("Could not mark the notification as read.");
                    }
                });
                li.append(button);
            }

            return li;
        }));
    }

    async function load() {
        try {
            const res = await fetch("/ajax/notifications/summary", {
                credentials: "same-origin",
                headers: { Accept: "application/json" }
            });

            if (!res.ok || res.redirected) throw new Error();

            render(await res.json());
        } catch {
            badge.hidden = true;
            message("Notifications are unavailable.");
        }
    }

    readAll.addEventListener("click", async () => {
        readAll.disabled = true;

        if (await post("/ajax/notifications/read-all")) {
            load();
        } else {
            showToast("Could not mark notifications as read.");
            load();
        }
    });

    control.addEventListener("toggle", () => {
        if (control.open) load();
    });

    load();
    setInterval(load, 60000);
})();
