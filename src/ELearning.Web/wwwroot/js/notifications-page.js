$(function () {
    let targetsCache = { contacts: [], teachers: [], courses: [], batches: [] };

    function escapeHtml(text) {
        return $("<div>").text(text ?? "").html();
    }

    function formatUtc(iso) {
        if (!iso) return "";
        const s = String(iso);
        const d = new Date(/(?:Z|[+-]\d{2}:\d{2})$/i.test(s) ? s : s + "Z");
        return Number.isNaN(d.getTime()) ? "" : d.toLocaleString();
    }

    function showAlert(msg, type) {
        const cls = type === "danger" ? "ui-alert-danger" : "ui-alert-success";
        $("#notifPageAlert").html(`<div class="ui-alert ${cls} mb-4"><span>${escapeHtml(msg)}</span><button type="button" class="text-current opacity-60 hover:opacity-100 bg-transparent border-0 cursor-pointer" data-ui-dismiss="alert">&times;</button></div>`);
    }

    function loadMyNotifications() {
        $.get("/api/notifications?take=60").done(function (data) {
            $("#notifPageUnreadBadge").text(`${data.unreadCount || 0} unread`);
            const items = data.items || [];
            if (!items.length) {
                $("#myNotificationsList").html('<div class="py-8 text-center text-xs text-slate-400">No notifications yet.</div>');
                return;
            }
            $("#myNotificationsList").html(items.map(n => `
                <div class="py-3.5 px-2 rounded-lg transition ${n.isRead ? "" : "bg-blue-50/50 dark:bg-blue-950/20"}">
                    <div class="flex items-start justify-between gap-3">
                        <div class="min-w-0">
                            <div class="text-xs font-bold text-slate-900 dark:text-white flex items-center gap-2">
                                <span>${escapeHtml(n.title)}</span>
                                <span class="ui-badge bg-slate-100 dark:bg-slate-800 text-slate-600 dark:text-slate-300">${escapeHtml(n.notificationType)}</span>
                            </div>
                            <div class="text-xs text-slate-600 dark:text-slate-300 mt-1">${escapeHtml(n.message)}</div>
                            <div class="text-[11px] text-slate-400 mt-1">From ${escapeHtml(n.senderName)} &bull; ${formatUtc(n.createdAtUtc)}</div>
                        </div>
                        <div class="flex flex-col items-end gap-1.5 flex-shrink-0">
                            ${n.linkUrl ? `<a href="${escapeHtml(n.linkUrl)}" class="ui-btn ui-btn-outline ui-btn-sm">Open</a>` : ""}
                            ${!n.isRead ? `<button type="button" class="text-[11px] font-semibold text-blue-600 hover:text-blue-700 bg-transparent border-0 p-0 cursor-pointer js-mark-notif-read" data-id="${n.id}">Mark read</button>` : '<span class="text-[11px] text-slate-400">Read</span>'}
                        </div>
                    </div>
                </div>`).join(""));
        });
    }

    function updateTargetDropdown() {
        const typeVal = parseInt($("#notifTargetType").val(), 10);
        const $wrap = $("#notifTargetItemWrap");
        const $select = $("#notifTargetId");

        if (typeVal === 1 || typeVal === 2) {
            $wrap.addClass("d-none");
            return;
        }

        $wrap.removeClass("d-none");
        if (typeVal === 3) {
            $("#notifTargetItemLabel").text("Select Course");
            const courses = targetsCache.courses || [];
            $select.html(courses.length
                ? courses.map(c => `<option value="${c.id}">${escapeHtml(c.label)} (${c.count} enrolled)</option>`).join("")
                : '<option value="">-- No assigned courses found --</option>');
        } else if (typeVal === 4) {
            $("#notifTargetItemLabel").text("Select Batch");
            const batches = targetsCache.batches || [];
            $select.html(batches.length
                ? batches.map(b => `<option value="${b.id}">${escapeHtml(b.label)} (${b.count} enrolled)</option>`).join("")
                : '<option value="">-- No assigned batches found --</option>');
        } else {
            $("#notifTargetItemLabel").text("Select User");
            const users = (targetsCache.contacts || []).concat(targetsCache.teachers || []);
            $select.html(users.length
                ? users.map(u => `<option value="${u.userId}">${escapeHtml(u.fullName)} (${escapeHtml(u.role)})</option>`).join("")
                : '<option value="">-- No authorized users found --</option>');
        }
    }

    if ($("#sendNotificationForm").length) {
        updateTargetDropdown();
        $.get("/api/notifications/targets")
            .done(function (data) {
                targetsCache = data || targetsCache;
                updateTargetDropdown();
            })
            .fail(function (xhr) {
                showAlert(xhr.responseJSON?.message || "Failed to load target list.", "danger");
            });

        $.get("/api/notifications/sent").done(function (items) {
            if (!items || !items.length) {
                $("#sentNotificationsList").html('<div class="text-slate-400 text-xs py-2">No notifications sent yet.</div>');
                return;
            }
            $("#sentNotificationsList").html(items.slice(0, 10).map(n => `
                <div class="py-2">
                    <div class="font-semibold text-slate-800 dark:text-slate-200">${escapeHtml(n.title)}</div>
                    <div class="text-slate-500 truncate">${escapeHtml(n.message)}</div>
                    <div class="text-[11px] text-slate-400">${escapeHtml(n.targetType)} &bull; ${formatUtc(n.createdAtUtc)}</div>
                </div>`).join(""));
        });

        $("#notifTargetType").on("change", updateTargetDropdown);

        $("#sendNotificationForm").on("submit", function (e) {
            e.preventDefault();
            const targetType = parseInt($("#notifTargetType").val(), 10);
            const targetId = (targetType === 1 || targetType === 2) ? null : parseInt($("#notifTargetId").val(), 10);

            $.ajax({
                url: "/api/notifications/send",
                method: "POST",
                contentType: "application/json",
                data: JSON.stringify({
                    title: $("#notifTitleInput").val(),
                    message: $("#notifMessageInput").val(),
                    notificationType: parseInt($("#notifType").val(), 10),
                    targetType,
                    targetId
                }),
                success: function (res) {
                    showAlert(res.message || "Notification sent.", "success");
                    $("#notifTitleInput").val("");
                    $("#notifMessageInput").val("");
                    loadMyNotifications();
                },
                error: xhr => showAlert(xhr.responseJSON?.message || "Failed to send notification.", "danger")
            });
        });
    }

    $(document).on("click", ".js-mark-notif-read", function () {
        $.post(`/api/notifications/${$(this).data("id")}/read`).done(loadMyNotifications);
    });

    $("#notifMarkAllReadBtn").on("click", function () {
        $.post("/api/notifications/read-all").done(loadMyNotifications);
    });

    loadMyNotifications();

    if (typeof signalR !== "undefined") {
        const conn = new signalR.HubConnectionBuilder().withUrl("/hubs/messaging").withAutomaticReconnect().build();
        conn.on("ReceiveNotification", loadMyNotifications);
        conn.start().catch(() => { });
    }
});
