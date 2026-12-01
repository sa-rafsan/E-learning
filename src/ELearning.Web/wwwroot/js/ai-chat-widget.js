(function () {
    "use strict";

    const OPEN_STATE_KEY = "elearning_ai_chat_open";

    const fabBtn = document.getElementById("aiChatFabBtn");
    const chatWindow = document.getElementById("aiChatWindow");
    const clearBtn = document.getElementById("aiChatClearBtn");
    const minBtn = document.getElementById("aiChatMinimizeBtn");
    const closeBtn = document.getElementById("aiChatCloseBtn");
    const messagesEl = document.getElementById("aiChatMessages");
    const formEl = document.getElementById("aiChatForm");
    const inputEl = document.getElementById("aiChatInput");
    const sendBtn = document.getElementById("aiChatSendBtn");

    if (!fabBtn || !chatWindow || !messagesEl || !formEl || !inputEl) return;

    // Clean up any legacy shared browser storage so one user's chat never leaks to another user
    try { sessionStorage.removeItem("elearning_ai_chat_history"); } catch { /* ignore */ }

    let history = [];
    let isSending = false;
    let historyLoaded = false;

    async function loadUserHistoryFromDb() {
        try {
            const response = await fetch("/api/ai/history", { method: "GET", credentials: "same-origin" });
            if (response.ok) {
                const data = await response.json();
                if (Array.isArray(data.messages)) {
                    history = data.messages.map(m => ({ role: m.role, content: m.content }));
                }
                if (clearBtn) {
                    clearBtn.style.display = data.isAuthenticated ? "flex" : "none";
                }
            }
        } catch {
            history = [{
                role: "assistant",
                content: "Hi! I'm your E-Learning AI Assistant. Ask me about your courses, schedules, or attendance."
            }];
        }
        historyLoaded = true;
        renderMessages(false);
    }

    function appendFormattedText(container, text) {
        const lines = String(text || "").split("\n");
        lines.forEach((line, lineIdx) => {
            if (lineIdx > 0) container.appendChild(document.createElement("br"));
            const parts = line.split(/(\*\*[^*]+\*\*)/g);
            parts.forEach(part => {
                if (part.startsWith("**") && part.endsWith("**") && part.length > 4) {
                    const strong = document.createElement("strong");
                    strong.textContent = part.slice(2, -2);
                    container.appendChild(strong);
                } else if (part) {
                    container.appendChild(document.createTextNode(part));
                }
            });
        });
    }

    function renderMessages(showTyping = false) {
        messagesEl.innerHTML = "";
        history.forEach(m => {
            const row = document.createElement("div");
            row.className = `ai-msg-row ${m.role === "user" ? "is-user" : "is-ai"}`;

            const bubble = document.createElement("div");
            bubble.className = "ai-msg-bubble";
            if (m.role === "user") {
                bubble.textContent = m.content;
            } else {
                appendFormattedText(bubble, m.content);
            }

            row.appendChild(bubble);
            messagesEl.appendChild(row);
        });

        if (showTyping) {
            const row = document.createElement("div");
            row.className = "ai-msg-row is-ai";
            const bubble = document.createElement("div");
            bubble.className = "ai-msg-bubble text-slate-400 italic";
            bubble.textContent = "Thinking...";
            row.appendChild(bubble);
            messagesEl.appendChild(row);
        }

        messagesEl.scrollTop = messagesEl.scrollHeight;
    }

    function setOpen(open) {
        if (open) {
            chatWindow.classList.add("is-open");
            chatWindow.setAttribute("aria-hidden", "false");
            fabBtn.setAttribute("aria-expanded", "true");
            try { sessionStorage.setItem(OPEN_STATE_KEY, "1"); } catch { /* ignore */ }
            if (!historyLoaded) {
                loadUserHistoryFromDb();
            }
            setTimeout(() => inputEl.focus(), 120);
        } else {
            chatWindow.classList.remove("is-open");
            chatWindow.setAttribute("aria-hidden", "true");
            fabBtn.setAttribute("aria-expanded", "false");
            try { sessionStorage.setItem(OPEN_STATE_KEY, "0"); } catch { /* ignore */ }
        }
    }

    fabBtn.addEventListener("click", () => {
        const isOpen = chatWindow.classList.contains("is-open");
        setOpen(!isOpen);
    });

    minBtn?.addEventListener("click", () => setOpen(false));
    closeBtn?.addEventListener("click", () => setOpen(false));

    clearBtn?.addEventListener("click", async () => {
        if (isSending) return;
        try {
            const res = await fetch("/api/ai/history", { method: "DELETE", credentials: "same-origin" });
            if (res.ok) {
                await loadUserHistoryFromDb();
            }
        } catch { /* ignore */ }
    });

    async function sendPromptText(text) {
        if (isSending) return;
        const trimmed = (text || "").trim();
        if (!trimmed) return;

        history.push({ role: "user", content: trimmed });
        inputEl.value = "";
        isSending = true;
        sendBtn.disabled = true;
        renderMessages(true);

        try {
            const response = await fetch("/api/ai/chat", {
                method: "POST",
                credentials: "same-origin",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    message: trimmed,
                    history: history.slice(-10),
                    currentPath: window.location.pathname
                })
            });

            const data = await response.json().catch(() => ({}));
            const reply = response.ok && data.reply
                ? data.reply
                : (data.message || "Sorry, I couldn't process that right now. Please try again.");

            history.push({ role: "assistant", content: reply });
        } catch {
            history.push({ role: "assistant", content: "Network error while contacting E-Learning AI. Please try again." });
        } finally {
            isSending = false;
            sendBtn.disabled = false;
            renderMessages(false);
            inputEl.focus();
        }
    }

    document.querySelectorAll(".ai-chat-chip[data-ai-prompt]").forEach(btn => {
        btn.addEventListener("click", () => {
            sendPromptText(btn.getAttribute("data-ai-prompt"));
        });
    });

    formEl.addEventListener("submit", (e) => {
        e.preventDefault();
        sendPromptText(inputEl.value);
    });

    loadUserHistoryFromDb();
    try {
        if (sessionStorage.getItem(OPEN_STATE_KEY) === "1") {
            setOpen(true);
        }
    } catch { /* ignore */ }
})();
