$(function () {
    const $app = $("#messengerApp");
    if (!$app.length) return;

    const currentUserId = parseInt($app.data("user-id"), 10);
    const currentUserRole = ($app.data("user-role") || "").toString();
    const initialConvId = parseInt($app.data("initial-conv"), 10) || null;

    let conversations = [];
    let contactsData = { contacts: [], courses: [], batches: [] };
    let activeTab = "all";
    let activeConversationId = null;
    let activeDetail = null;
    let pendingAttachments = [];
    let oldestMessageId = null;
    let typingTimeout = null;

    function escapeHtml(text) {
        return $("<div>").text(text ?? "").html();
    }

    function formatTime(iso) {
        if (!iso) return "";
        const s = String(iso);
        const d = new Date(/(?:Z|[+-]\d{2}:\d{2})$/i.test(s) ? s : s + "Z");
        if (Number.isNaN(d.getTime())) return "";
        return d.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
    }

    function renderAvatar(name, imagePath, isOnline, sizeCls = "w-10 h-10") {
        const initials = (name || "U").trim().split(/\s+/).slice(0, 2).map(p => p[0]).join("").toUpperCase();
        const img = imagePath
            ? `<img src="${escapeHtml(imagePath)}" alt="${escapeHtml(name)}" class="${sizeCls} rounded-full object-cover border border-slate-200" />`
            : `<div class="${sizeCls} rounded-full bg-gradient-to-br from-blue-500 to-indigo-600 text-white font-bold text-xs flex items-center justify-center">${escapeHtml(initials)}</div>`;
        const dot = isOnline
            ? `<span class="w-3 h-3 rounded-full bg-emerald-500 border-2 border-white absolute bottom-0 right-0"></span>`
            : "";
        return `<div class="relative inline-block">${img}${dot}</div>`;
    }

    function renderSidebar() {
        const search = ($("#convSearchInput").val() || "").trim().toLowerCase();
        const $list = $("#conversationListContainer");

        if (activeTab === "contacts") {
            const list = (contactsData.contacts || []).filter(c =>
                !search || (c.fullName || "").toLowerCase().includes(search) || (c.subtitle || "").toLowerCase().includes(search));

            if (!list.length) {
                $list.html('<div class="p-6 text-center text-xs text-slate-400">No authorized contacts found.</div>');
                return;
            }

            $list.html(list.map(c => `
                <button type="button" class="w-full text-left px-3.5 py-3 hover:bg-slate-50 flex items-center gap-3 transition js-start-direct" data-user-id="${c.userId}">
                    ${renderAvatar(c.fullName, c.imagePath, c.isOnline)}
                    <div class="min-w-0 flex-1">
                        <div class="flex items-center justify-between">
                            <span class="text-xs font-bold text-slate-800 truncate">${escapeHtml(c.fullName)}</span>
                            <span class="text-[10px] px-1.5 py-0.5 rounded bg-slate-100 text-slate-600">${escapeHtml(c.role)}</span>
                        </div>
                        <div class="text-[11px] text-slate-500 truncate">${escapeHtml(c.designation || c.subtitle || c.email)}</div>
                    </div>
                </button>`).join(""));
            lucide.createIcons();
            return;
        }

        let filtered = conversations;
        if (activeTab === "unread") filtered = filtered.filter(c => c.unreadCount > 0);
        else if (activeTab === "groups") filtered = filtered.filter(c => c.conversationType === "Course" || c.conversationType === "Batch");
        else if (activeTab === "support") filtered = filtered.filter(c => c.conversationType === "Support");

        if (search) {
            filtered = filtered.filter(c =>
                (c.title || "").toLowerCase().includes(search) ||
                (c.lastMessageText || "").toLowerCase().includes(search) ||
                (c.courseTitle || "").toLowerCase().includes(search) ||
                (c.batchName || "").toLowerCase().includes(search));
        }

        if (!filtered.length) {
            $list.html('<div class="p-6 text-center text-xs text-slate-400">No conversations yet. Switch to Contacts or click @support to start!</div>');
            return;
        }

        $list.html(filtered.map(c => {
            const activeCls = c.id === activeConversationId
                ? "bg-white dark:bg-slate-800 shadow-sm ring-1 ring-slate-200/80 dark:ring-slate-700"
                : "hover:bg-white/60 dark:hover:bg-slate-800/60";
            const unreadBadge = c.unreadCount > 0
                ? `<span class="w-5 h-5 rounded-full bg-[#0084FF] text-white text-[10px] font-bold inline-flex items-center justify-center">${c.unreadCount}</span>`
                : "";
            const typeTag = c.conversationType === "Course"
                ? `<span class="text-[10px] px-1.5 py-0.5 rounded-full bg-blue-100 text-blue-700 font-medium">Course</span>`
                : c.conversationType === "Batch"
                    ? `<span class="text-[10px] px-1.5 py-0.5 rounded-full bg-indigo-100 text-indigo-700 font-medium">Batch</span>`
                    : c.conversationType === "Support"
                        ? `<span class="text-[10px] px-1.5 py-0.5 rounded-full bg-amber-100 text-amber-800 font-medium">${escapeHtml(c.supportStatus || "Support")}</span>`
                        : "";

            return `
                <button type="button" class="w-full text-left px-3 py-2.5 rounded-2xl flex items-center gap-3 transition ${activeCls} js-select-conv" data-id="${c.id}">
                    ${renderAvatar(c.title, c.otherUserImagePath, c.isOnline)}
                    <div class="min-w-0 flex-1">
                        <div class="flex items-center justify-between gap-1">
                            <span class="text-xs font-bold text-slate-900 truncate">${escapeHtml(c.title)}</span>
                            <span class="text-[10px] text-slate-400 flex-shrink-0">${formatTime(c.lastMessageAtUtc)}</span>
                        </div>
                        <div class="flex items-center justify-between gap-2 mt-0.5">
                            <span class="text-[11px] ${c.unreadCount > 0 ? "font-semibold text-slate-800" : "text-slate-500"} truncate">${escapeHtml(c.lastMessageText || "No messages yet")}</span>
                            <div class="flex items-center gap-1 flex-shrink-0">${typeTag}${unreadBadge}</div>
                        </div>
                    </div>
                </button>`;
        }).join(""));
        lucide.createIcons();
    }

    function renderMessageBubble(m) {
        const isMine = m.senderId === currentUserId;
        const alignCls = isMine ? "justify-end" : "justify-start";
        const bubbleCls = isMine
            ? "bg-[#0084FF] text-white rounded-2xl rounded-br-sm shadow-sm"
            : "bg-white dark:bg-slate-800 text-slate-800 dark:text-slate-100 border border-slate-100 dark:border-slate-700 rounded-2xl rounded-bl-sm shadow-sm";

        const attachmentsHtml = (m.attachments || []).map(a => {
            if ((a.fileType || "").startsWith("image/")) {
                return `<a href="${escapeHtml(a.filePath)}" target="_blank" class="block mt-1.5"><img src="${escapeHtml(a.filePath)}" alt="${escapeHtml(a.fileName)}" class="max-h-52 rounded-xl border border-white/20" /></a>`;
            }
            return `<a href="${escapeHtml(a.filePath)}" target="_blank" class="mt-1.5 flex items-center gap-2 px-2.5 py-1.5 rounded-lg ${isMine ? "bg-white/15 text-white" : "bg-slate-100 text-slate-700"} text-xs no-underline">
                <i data-lucide="file-text" class="w-3.5 h-3.5"></i>
                <span class="truncate max-w-[180px]">${escapeHtml(a.fileName)}</span>
            </a>`;
        }).join("");

        const receiptHtml = isMine
            ? `<span class="ml-1 text-[10px] ${m.isReadByOthers ? "text-blue-200" : "text-white/70"}">${m.isReadByOthers ? "✓✓ Read" : "✓ Sent"}</span>`
            : "";

        return `
            <div class="flex ${alignCls}" data-msg-id="${m.id}">
                <div class="max-w-[78%] sm:max-w-[68%] ${bubbleCls} px-3.5 py-2">
                    ${!isMine ? `<div class="text-[10px] font-bold ${isMine ? "text-blue-100" : "text-blue-600"} mb-0.5">${escapeHtml(m.senderName)}</div>` : ""}
                    <div class="text-xs sm:text-[13px] whitespace-pre-wrap break-words leading-relaxed">${escapeHtml(m.messageText)}</div>
                    ${attachmentsHtml}
                    <div class="text-[10px] mt-1 text-right ${isMine ? "text-blue-100" : "text-slate-400"}">
                        ${formatTime(m.sentAtUtc)}${receiptHtml}
                    </div>
                </div>
            </div>`;
    }

    function renderActiveChat(detail, appendOlder = false) {
        activeDetail = detail;
        const c = detail.conversation;

        $("#chatEmptyState").addClass("hidden");
        $("#activeChatWrapper").removeClass("hidden");
        $("#leftSidebar").addClass("hidden md:flex");
        $("#chatMainArea").removeClass("hidden").addClass("flex");

        $("#activeChatAvatar").html(renderAvatar(c.title, c.otherUserImagePath, c.isOnline));
        $("#activeChatTitle").text(c.title);
        $("#activeChatSubtitle").text(
            c.conversationType === "Direct"
                ? (c.isOnline ? "Online now" : `${c.otherUserRole || "User"} • Offline`)
                : c.conversationType === "Support"
                    ? `Status: ${c.supportStatus || "Open"}`
                    : `${c.participantCount} participants`
        );

        const readOnly = !c.allowReplies && currentUserRole === "Student";
        $("#repliesDisabledNotice").toggleClass("hidden", !readOnly);
        $("#messageComposerForm").toggleClass("hidden", readOnly);

        const msgs = detail.messages || [];
        oldestMessageId = msgs.length ? msgs[0].id : null;
        $("#loadOlderWrap").toggleClass("hidden", !detail.hasMoreMessages);

        const $scroll = $("#messagesScrollArea");
        const $list = $("#messagesList");
        if (appendOlder) {
            const prevHeight = $scroll[0].scrollHeight;
            $list.prepend(msgs.map(renderMessageBubble).join(""));
            $scroll.scrollTop($scroll[0].scrollHeight - prevHeight);
        } else {
            $list.html(msgs.length
                ? msgs.map(renderMessageBubble).join("")
                : '<div class="text-center text-xs text-slate-400 py-8">Say hello to start the conversation!</div>');
            $scroll.scrollTop($scroll[0].scrollHeight);
        }

        // Right Info Sidebar
        $("#rightInfoEmpty").addClass("hidden");
        $("#rightInfoContent").removeClass("hidden");
        $("#rightInfoAvatar").html(renderAvatar(c.title, c.otherUserImagePath, c.isOnline, "w-16 h-16"));
        $("#rightInfoName").text(c.title);
        $("#rightInfoRole").text(c.otherUserDesignation || c.otherUserRole || c.conversationType);
        $("#rightInfoStatusPill")
            .text(c.isOnline ? "Online" : (c.supportStatus || c.conversationType))
            .attr("class", `inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-[11px] font-medium ${c.isOnline ? "bg-emerald-100 text-emerald-700" : "bg-slate-100 text-slate-600"}`);

        const courses = detail.contextCourses || [];
        $("#rightCoursesBlock").toggleClass("hidden", courses.length === 0);
        $("#rightCoursesList").html(courses.map(x => `<li class="px-2.5 py-1.5 rounded-lg bg-slate-50 border border-slate-100">${escapeHtml(x)}</li>`).join(""));

        const batches = detail.contextBatches || [];
        $("#rightBatchesBlock").toggleClass("hidden", batches.length === 0);
        $("#rightBatchesList").html(batches.map(x => `<li class="px-2.5 py-1.5 rounded-lg bg-slate-50 border border-slate-100">${escapeHtml(x)}</li>`).join(""));

        const files = detail.sharedAttachments || [];
        $("#rightSharedFiles").html(files.length
            ? files.map(f => `<a href="${escapeHtml(f.filePath)}" target="_blank" class="flex items-center gap-2 p-2 rounded-lg bg-slate-50 hover:bg-slate-100 text-slate-700 no-underline border border-slate-100">
                <i data-lucide="paperclip" class="w-3.5 h-3.5 text-slate-400"></i>
                <span class="truncate">${escapeHtml(f.fileName)}</span>
              </a>`).join("")
            : '<div class="text-xs text-slate-400">No shared files yet.</div>');

        lucide.createIcons();
    }

    function openConversation(conversationId, search = "") {
        activeConversationId = conversationId;
        renderSidebar();

        const qs = search ? `?search=${encodeURIComponent(search)}` : "";
        $.get(`/api/messaging/conversations/${conversationId}/messages${qs}`).done(function (detail) {
            renderActiveChat(detail, false);
            $.post(`/api/messaging/conversations/${conversationId}/read`).done(function () {
                const item = conversations.find(c => c.id === conversationId);
                if (item) {
                    item.unreadCount = 0;
                    renderSidebar();
                }
            });
            if (hubConnection && hubConnection.state === signalR.HubConnectionState.Connected) {
                hubConnection.invoke("JoinConversation", conversationId).catch(() => { });
            }
        });
    }

    function loadInitialData() {
        $.when($.get("/api/messaging/conversations"), $.get("/api/messaging/contacts"))
            .done(function (convRes, contactsRes) {
                conversations = convRes[0] || [];
                contactsData = contactsRes[0] || { contacts: [], courses: [], batches: [] };
                renderSidebar();
                if (initialConvId && conversations.some(c => c.id === initialConvId)) {
                    openConversation(initialConvId);
                }
            });
    }

    function setActiveTabUi(tab) {
        activeTab = tab;
        $(".msg-tab-btn").each(function () {
            const $btn = $(this);
            const t = $btn.data("tab");
            if (t === "all" || t === "unread") {
                $btn.removeClass("bg-white dark:bg-slate-700 text-slate-900 dark:text-white shadow-sm").addClass("bg-transparent text-slate-600 dark:text-slate-300");
            } else {
                $btn.removeClass("bg-[#0084FF] text-white shadow-sm").addClass("bg-slate-100 dark:bg-slate-800 text-slate-600 dark:text-slate-300");
            }
        });
        const $target = $(`.msg-tab-btn[data-tab='${tab}']`);
        if (tab === "all" || tab === "unread") {
            $target.removeClass("bg-transparent text-slate-600 dark:text-slate-300").addClass("bg-white dark:bg-slate-700 text-slate-900 dark:text-white shadow-sm");
        } else {
            $target.removeClass("bg-slate-100 dark:bg-slate-800 text-slate-600 dark:text-slate-300").addClass("bg-[#0084FF] text-white shadow-sm");
        }
    }

    // Events
    $(document).on("click", ".msg-tab-btn", function () {
        setActiveTabUi($(this).data("tab"));
        renderSidebar();
    });

    $("#convSearchInput").on("input", function () {
        const val = ($(this).val() || "").trim().toLowerCase();
        if (val === "@support") {
            $(this).val("");
            $("#quickSupportBtn").trigger("click");
            return;
        }
        renderSidebar();
    });

    $(document).on("click", ".js-select-conv", function () {
        openConversation(parseInt($(this).data("id"), 10));
    });

    $(document).on("click", ".js-start-direct", function () {
        const targetUserId = parseInt($(this).data("user-id"), 10);
        $.ajax({
            url: "/api/messaging/conversations/direct",
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({ targetUserId }),
            success: function (conv) {
                if (!conversations.some(c => c.id === conv.id)) {
                    conversations.unshift(conv);
                }
                setActiveTabUi("all");
                openConversation(conv.id);
            }
        });
    });

    $("#quickSupportBtn").on("click", function () {
        $.ajax({
            url: "/api/messaging/conversations/support",
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({}),
            success: function (conv) {
                if (!conversations.some(c => c.id === conv.id)) {
                    conversations.unshift(conv);
                }
                openConversation(conv.id);
            }
        });
    });

    function openGroupModal(kind) {
        $("#groupChatKind").val(kind);
        const list = kind === "course" ? (contactsData.courses || []) : (contactsData.batches || []);
        $("#groupChatModalTitle").text(kind === "course" ? "Course-Wise Group Messaging" : "Batch-Wise Group Messaging");
        $("#groupTargetLabel").text(kind === "course" ? "Select Assigned Course" : "Select Assigned Batch");
        $("#groupTargetSelect").html(list.map(x => `<option value="${x.id}" data-count="${x.count}">${escapeHtml(x.label)} (${x.count} students)</option>`).join(""));
        const firstCount = $("#groupTargetSelect option:selected").data("count") ?? 0;
        $("#groupRecipientCountText").text(`Recipients: ${firstCount} enrolled student(s)`);
        UIModal.getOrCreateInstance(document.getElementById("groupChatModal")).show();
    }

    $("#openCourseGroupModalBtn").on("click", () => openGroupModal("course"));
    $("#openBatchGroupModalBtn").on("click", () => openGroupModal("batch"));
    $("#groupTargetSelect").on("change", function () {
        const count = $(this).find("option:selected").data("count") ?? 0;
        $("#groupRecipientCountText").text(`Recipients: ${count} enrolled student(s)`);
    });

    $("#groupChatForm").on("submit", function (e) {
        e.preventDefault();
        const kind = $("#groupChatKind").val();
        const targetId = parseInt($("#groupTargetSelect").val(), 10);
        if (!targetId) return;

        const payload = kind === "course"
            ? { courseId: targetId, title: ($("#groupChatTitleInput").val() || "").trim() || null, allowReplies: $("#groupAllowReplies").is(":checked") }
            : { batchId: targetId, title: ($("#groupChatTitleInput").val() || "").trim() || null, allowReplies: $("#groupAllowReplies").is(":checked") };

        $.ajax({
            url: `/api/messaging/conversations/${kind}`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify(payload),
            success: function (conv) {
                UIModal.getOrCreateInstance(document.getElementById("groupChatModal")).hide();
                if (!conversations.some(c => c.id === conv.id)) {
                    conversations.unshift(conv);
                }
                openConversation(conv.id);
            }
        });
    });

    $("#mobileBackBtn").on("click", function () {
        $("#chatMainArea").addClass("hidden").removeClass("flex");
        $("#leftSidebar").removeClass("hidden").addClass("flex");
    });

    $("#toggleRightInfoBtn").on("click", () => $("#rightInfoSidebar").toggleClass("hidden xl:flex flex"));
    $("#toggleMsgSearchBtn").on("click", () => $("#inConvSearchBar").toggleClass("hidden"));
    $("#inConvSearchInput").on("input", function () {
        if (activeConversationId) openConversation(activeConversationId, $(this).val());
    });
    $("#clearInConvSearchBtn").on("click", function () {
        $("#inConvSearchInput").val("");
        if (activeConversationId) openConversation(activeConversationId, "");
    });

    $("#loadOlderBtn").on("click", function () {
        if (!activeConversationId || !oldestMessageId) return;
        $.get(`/api/messaging/conversations/${activeConversationId}/messages?beforeId=${oldestMessageId}&take=30`)
            .done(detail => renderActiveChat(detail, true));
    });

    $("#attachFileBtn").on("click", () => $("#messageFileInput").click());
    $("#messageFileInput").on("change", function () {
        const file = this.files && this.files[0];
        if (!file) return;
        const formData = new FormData();
        formData.append("file", file);
        $.ajax({
            url: "/api/messaging/upload",
            method: "POST",
            data: formData,
            processData: false,
            contentType: false,
            success: function (att) {
                pendingAttachments.push(att);
                $("#pendingAttachmentsBar").removeClass("hidden").html(pendingAttachments.map((a, i) => `
                    <span class="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-blue-50 text-blue-700 text-xs border border-blue-200">
                        <span>${escapeHtml(a.fileName)}</span>
                        <button type="button" class="js-remove-att text-blue-500 hover:text-blue-800" data-idx="${i}">&times;</button>
                    </span>`).join(""));
            }
        });
        this.value = "";
    });

    $(document).on("click", ".js-remove-att", function () {
        pendingAttachments.splice(parseInt($(this).data("idx"), 10), 1);
        if (!pendingAttachments.length) $("#pendingAttachmentsBar").addClass("hidden").empty();
    });

    $("#emojiPickerBtn").on("click", () => $("#emojiPopover").toggleClass("hidden"));
    $(document).on("click", ".js-emoji-pick", function () {
        const $input = $("#messageTextInput");
        $input.val($input.val() + $(this).text()).focus();
        $("#emojiPopover").addClass("hidden");
    });

    $("#messageTextInput").on("input", function () {
        if (!activeConversationId || !hubConnection || hubConnection.state !== signalR.HubConnectionState.Connected) return;
        hubConnection.invoke("SendTyping", activeConversationId, true).catch(() => { });
        clearTimeout(typingTimeout);
        typingTimeout = setTimeout(() => {
            hubConnection.invoke("SendTyping", activeConversationId, false).catch(() => { });
        }, 1500);
    });

    $("#messageComposerForm").on("submit", function (e) {
        e.preventDefault();
        const text = ($("#messageTextInput").val() || "").trim();
        if (text.toLowerCase() === "@support" && currentUserRole !== "Admin") {
            $("#messageTextInput").val("");
            $("#quickSupportBtn").trigger("click");
            return;
        }
        if (!activeConversationId || (!text && !pendingAttachments.length)) return;

        $.ajax({
            url: `/api/messaging/conversations/${activeConversationId}/messages`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({ messageText: text, attachments: pendingAttachments }),
            success: function () {
                $("#messageTextInput").val("");
                pendingAttachments = [];
                $("#pendingAttachmentsBar").addClass("hidden").empty();
            }
        });
    });

    // SignalR Real-Time Connection
    const hubConnection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/messaging")
        .withAutomaticReconnect()
        .build();

    hubConnection.on("ReceiveMessage", function (msg) {
        const conv = conversations.find(c => c.id === msg.conversationId);
        if (conv) {
            conv.lastMessageText = msg.messageText;
            conv.lastMessageAtUtc = msg.sentAtUtc;
            if (msg.conversationId !== activeConversationId && msg.senderId !== currentUserId) {
                conv.unreadCount = (conv.unreadCount || 0) + 1;
            }
            conversations = [conv].concat(conversations.filter(c => c.id !== msg.conversationId));
        } else {
            loadInitialData();
        }
        renderSidebar();

        if (msg.conversationId === activeConversationId) {
            if (!$(`#messagesList [data-msg-id='${msg.id}']`).length) {
                $("#messagesList").append(renderMessageBubble(msg));
                const $scroll = $("#messagesScrollArea");
                $scroll.scrollTop($scroll[0].scrollHeight);
                lucide.createIcons();
            }
            if (msg.senderId !== currentUserId) {
                $.post(`/api/messaging/conversations/${activeConversationId}/read`);
            }
        }
    });

    hubConnection.on("MessagesRead", function (payload) {
        if (payload.conversationId === activeConversationId && payload.readerUserId !== currentUserId) {
            (payload.messageIds || []).forEach(id => {
                $(`#messagesList [data-msg-id='${id}'] span:contains('✓ Sent')`).text("✓✓ Read").removeClass("text-white/70").addClass("text-blue-200");
            });
        }
    });

    hubConnection.on("UserTyping", function (payload) {
        if (payload.conversationId === activeConversationId && payload.userId !== currentUserId) {
            $("#typingIndicatorBar")
                .toggleClass("hidden", !payload.isTyping)
                .text(payload.isTyping ? `${payload.userName} is typing...` : "");
        }
    });

    hubConnection.on("UserPresenceChanged", function (userId, isOnline) {
        conversations.forEach(c => { if (c.otherUserId === userId) c.isOnline = isOnline; });
        (contactsData.contacts || []).forEach(c => { if (c.userId === userId) c.isOnline = isOnline; });
        renderSidebar();
    });

    hubConnection.start()
        .then(() => {
            if (activeConversationId) {
                hubConnection.invoke("JoinConversation", activeConversationId).catch(() => { });
            }
        })
        .catch(() => { });

    loadInitialData();
    lucide.createIcons();
});
