$(function () {
    if (!$("#notificationBellWrapper").length) return;

    function escapeHtml(text) {
        return $("<div>").text(text ?? "").html();
    }

    function parseUtcDate(iso) {
        if (!iso) return null;
        const s = String(iso);
        const normalized = /(?:Z|[+-]\d{2}:\d{2})$/i.test(s) ? s : s + "Z";
        const d = new Date(normalized);
        return Number.isNaN(d.getTime()) ? null : d;
    }

    function timeAgo(iso) {
        const d = parseUtcDate(iso);
        if (!d) return "";
        const diffSec = Math.max(0, Math.floor((Date.now() - d.getTime()) / 1000));
        if (diffSec < 60) return "just now";
        if (diffSec < 3600) return `${Math.floor(diffSec / 60)}m ago`;
        if (diffSec < 86400) return `${Math.floor(diffSec / 3600)}h ago`;
        return d.toLocaleDateString();
    }

    function renderBell(data) {
        const unread = data.unreadCount || 0;
        const $badge = $("#notificationBellBadge");
        if (unread > 0) {
            $badge.text(unread > 99 ? "99+" : unread).removeClass("hidden");
        } else {
            $badge.addClass("hidden");
        }

        const items = data.items || [];
        if (!items.length) {
            $("#notificationBellList").html('<div class="py-6 text-center text-xs text-slate-400">No notifications yet.</div>');
            return;
        }

        const html = items.slice(0, 12).map(n => `
            <a href="${escapeHtml(n.linkUrl || "/Notifications")}"
               class="block px-4 py-2.5 hover:bg-slate-50 dark:hover:bg-slate-800/70 no-underline transition ${n.isRead ? "" : "bg-blue-50/70 dark:bg-blue-950/30"} js-bell-notif-item"
               data-id="${n.id}">
                <div class="flex items-start justify-between gap-2">
                    <span class="text-xs font-semibold text-slate-900 dark:text-white">${escapeHtml(n.title)}</span>
                    <span class="text-[10px] text-slate-400 flex-shrink-0">${timeAgo(n.createdAtUtc)}</span>
                </div>
                <div class="text-xs text-slate-500 dark:text-slate-400 truncate mt-0.5">${escapeHtml(n.message)}</div>
            </a>`).join("");

        $("#notificationBellList").html(html);
    }

    function loadBellNotifications() {
        $.get("/api/notifications?take=15").done(renderBell);
    }

    $(document).on("click", ".js-bell-notif-item", function (e) {
        const id = $(this).data("id");
        const href = $(this).attr("href") || "/Notifications";
        if (id) {
            e.preventDefault();
            $.post(`/api/notifications/${id}/read`).always(function () {
                window.location.href = href;
            });
        }
    });

    $("#bellMarkAllReadBtn").on("click", function (e) {
        e.stopPropagation();
        $.post("/api/notifications/read-all").done(loadBellNotifications);
    });

    loadBellNotifications();

    if (typeof signalR !== "undefined" && !window.__elearningHubConnection) {
        const conn = new signalR.HubConnectionBuilder()
            .withUrl("/hubs/messaging")
            .withAutomaticReconnect()
            .build();

        conn.on("ReceiveNotification", function (notif) {
            loadBellNotifications();
            if (window.UIToast && notif) {
                window.UIToast.show(notif.title, notif.message, notif.linkUrl || "/Notifications");
            }
        });

        conn.start().catch(() => { });
        window.__elearningHubConnection = conn;
    } else if (window.__elearningHubConnection) {
        window.__elearningHubConnection.on("ReceiveNotification", function (notif) {
            loadBellNotifications();
            if (window.UIToast && notif) {
                window.UIToast.show(notif.title, notif.message, notif.linkUrl || "/Notifications");
            }
        });
    }
});
