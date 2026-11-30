$(function () {
    const $app = $("#adminSupportApp");
    if (!$app.length) return;

    const adminId = parseInt($app.data("admin-id"), 10);
    let activeConvId = null;

    function escapeHtml(text) {
        return $("<div>").text(text ?? "").html();
    }

    function formatDateTime(iso) {
        if (!iso) return "";
        const s = String(iso);
        const d = new Date(/(?:Z|[+-]\d{2}:\d{2})$/i.test(s) ? s : s + "Z");
        return Number.isNaN(d.getTime()) ? "" : d.toLocaleString();
    }

    function loadInbox() {
        const params = new URLSearchParams({
            role: $("#supportRoleFilter").val() || "all",
            status: $("#supportStatusFilter").val() || "all",
            search: $("#supportSearchInput").val() || ""
        });

        $.get("/api/admin/support/conversations?" + params.toString()).done(function (data) {
            $("#statSupportTotal").text(data.totalConversations ?? 0);
            $("#statSupportOpen").text(data.openConversations ?? 0);
            $("#statSupportUnread").text(data.unreadMessages ?? 0);
            $("#statSupportResolved").text(data.resolvedConversations ?? 0);

            const list = data.conversations || [];
            if (!list.length) {
                $("#supportInboxList").html('<div class="p-5 text-center text-xs text-slate-400">No support conversations match filters.</div>');
                return;
            }

            const html = list.map(c => {
                const activeCls = c.conversationId === activeConvId ? "bg-blue-50 border-l-4 border-l-blue-600" : "";
                const statusBadge = c.status === "Resolved"
                    ? '<span class="px-1.5 py-0.5 rounded bg-emerald-100 text-emerald-700 text-[10px] font-semibold">Resolved</span>'
                    : '<span class="px-1.5 py-0.5 rounded bg-amber-100 text-amber-800 text-[10px] font-semibold">' + escapeHtml(c.status) + '</span>';
                const unreadBadge = c.unreadCount > 0
                    ? `<span class="px-1.5 py-0.5 rounded-full bg-blue-600 text-white text-[10px] font-bold">${c.unreadCount}</span>`
                    : "";

                return `
                    <button type="button" class="w-full text-left p-3 hover:bg-slate-50 transition ${activeCls} js-open-support-conv" data-id="${c.conversationId}" data-email="${escapeHtml(c.userEmail)}">
                        <div class="flex items-center justify-between gap-2">
                            <span class="text-xs font-bold text-slate-900 truncate">${escapeHtml(c.userName)}</span>
                            <span class="text-[10px] text-slate-400">${c.userRole}</span>
                        </div>
                        <div class="text-[11px] text-slate-500 truncate mt-0.5">${escapeHtml(c.lastMessageText || "No messages")}</div>
                        <div class="flex items-center justify-between mt-1.5">
                            ${statusBadge}
                            <div class="flex items-center gap-1">${unreadBadge}</div>
                        </div>
                    </button>`;
            }).join("");

            $("#supportInboxList").html(html);
        });
    }

    function openSupportConversation(convId, email = "") {
        activeConvId = convId;
        $.get(`/api/messaging/conversations/${convId}/messages`).done(function (detail) {
            const c = detail.conversation;
            $("#supportChatEmpty").addClass("hidden");
            $("#supportChatActive").removeClass("hidden");

            $("#supportActiveUserName").text(c.otherUserName || c.title);
            $("#supportActiveUserMeta").text(`${c.otherUserRole || ""} • Status: ${c.supportStatus || "Open"}`);

            const isResolved = c.supportStatus === "Resolved";
            $("#supportMarkResolvedBtn").toggleClass("d-none", isResolved);
            $("#supportReopenBtn").toggleClass("d-none", !isResolved);

            const msgs = detail.messages || [];
            $("#supportMessagesArea").html(msgs.map(m => {
                const isMine = m.senderId === adminId || m.senderRole === "Admin";
                return `
                    <div class="flex ${isMine ? "justify-end" : "justify-start"}">
                        <div class="max-w-[75%] px-3.5 py-2 rounded-2xl text-xs shadow-sm ${isMine ? "bg-blue-600 text-white" : "bg-white border border-slate-200 text-slate-800"}">
                            <div class="font-bold text-[10px] mb-0.5 ${isMine ? "text-blue-100" : "text-blue-600"}">${escapeHtml(m.senderName)}</div>
                            <div>${escapeHtml(m.messageText)}</div>
                            <div class="text-[10px] mt-1 text-right ${isMine ? "text-blue-100" : "text-slate-400"}">${formatDateTime(m.sentAtUtc)}</div>
                        </div>
                    </div>`;
            }).join(""));

            const $area = $("#supportMessagesArea");
            $area.scrollTop($area[0].scrollHeight);

            $("#supportInfoEmpty").addClass("hidden");
            $("#supportInfoActive").removeClass("hidden");
            $("#supportInfoName").text(c.otherUserName || c.title);
            $("#supportInfoEmail").text(email || "");
            $("#supportInfoRole").text(c.otherUserRole || "User");

            const courses = detail.contextCourses || [];
            $("#supportInfoCourses").html(courses.length ? courses.map(x => `<li>• ${escapeHtml(x)}</li>`).join("") : '<li class="text-muted">None</li>');
            const batches = detail.contextBatches || [];
            $("#supportInfoBatches").html(batches.length ? batches.map(x => `<li>• ${escapeHtml(x)}</li>`).join("") : '<li class="text-muted">None</li>');

            $.post(`/api/messaging/conversations/${convId}/read`).done(loadInbox);
        });
    }

    $(document).on("click", ".js-open-support-conv", function () {
        openSupportConversation(parseInt($(this).data("id"), 10), $(this).data("email"));
    });

    $("#supportReplyForm").on("submit", function (e) {
        e.preventDefault();
        const text = ($("#supportReplyInput").val() || "").trim();
        if (!activeConvId || !text) return;
        $.ajax({
            url: `/api/messaging/conversations/${activeConvId}/messages`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({ messageText: text }),
            success: function () {
                $("#supportReplyInput").val("");
                openSupportConversation(activeConvId);
                loadInbox();
            }
        });
    });

    $("#supportMarkResolvedBtn").on("click", function () {
        if (!activeConvId) return;
        $.ajax({
            url: `/api/admin/support/conversations/${activeConvId}/status`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({ status: 3 }),
            success: function () {
                openSupportConversation(activeConvId);
                loadInbox();
            }
        });
    });

    $("#supportReopenBtn").on("click", function () {
        if (!activeConvId) return;
        $.ajax({
            url: `/api/admin/support/conversations/${activeConvId}/status`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({ status: 1 }),
            success: function () {
                openSupportConversation(activeConvId);
                loadInbox();
            }
        });
    });

    $("#supportRoleFilter, #supportStatusFilter").on("change", loadInbox);
    $("#supportSearchInput").on("input", loadInbox);

    loadInbox();
    lucide.createIcons();
});
