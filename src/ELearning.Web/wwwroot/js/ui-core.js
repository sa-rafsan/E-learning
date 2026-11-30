(function (window, $) {
    "use strict";

    class UIModal {
        constructor(el) {
            this.el = typeof el === "string" ? document.querySelector(el) : el;
            if (!this.el) return;
            this.el.__uiModalInstance = this;
        }

        show() {
            if (!this.el) return;
            this.el.classList.add("is-open");
            this.el.classList.remove("hidden", "d-none");
            this.el.setAttribute("aria-hidden", "false");
            document.body.style.overflow = "hidden";
        }

        hide() {
            if (!this.el) return;
            this.el.classList.remove("is-open");
            this.el.setAttribute("aria-hidden", "true");
            if (!document.querySelector(".ui-modal-backdrop.is-open")) {
                document.body.style.overflow = "";
            }
        }

        static getOrCreateInstance(el) {
            const node = typeof el === "string" ? document.querySelector(el) : el;
            if (!node) return null;
            return node.__uiModalInstance || new UIModal(node);
        }
    }

    function showToast(title, message, href) {
        let container = document.getElementById("uiToastContainer");
        if (!container) {
            container = document.createElement("div");
            container.id = "uiToastContainer";
            container.className = "fixed bottom-4 right-4 z-[1100] flex flex-col gap-2 max-w-sm w-full px-4 sm:px-0 pointer-events-none";
            document.body.appendChild(container);
        }

        const toast = document.createElement("div");
        toast.className = "pointer-events-auto bg-slate-900 text-white border border-slate-700 rounded-xl shadow-xl p-3.5 flex items-start justify-between gap-3 transition-all";
        const body = document.createElement(href ? "a" : "div");
        if (href) {
            body.href = href;
            body.className = "flex-1 min-w-0 no-underline text-white";
        } else {
            body.className = "flex-1 min-w-0";
        }

        const tEl = document.createElement("div");
        tEl.className = "text-xs font-bold text-white truncate";
        tEl.textContent = title || "Notification";

        const mEl = document.createElement("div");
        mEl.className = "text-xs text-slate-300 truncate mt-0.5";
        mEl.textContent = message || "";

        body.appendChild(tEl);
        body.appendChild(mEl);

        const closeBtn = document.createElement("button");
        closeBtn.type = "button";
        closeBtn.className = "text-slate-400 hover:text-white text-sm leading-none px-1";
        closeBtn.innerHTML = "&times;";
        closeBtn.addEventListener("click", () => toast.remove());

        toast.appendChild(body);
        toast.appendChild(closeBtn);
        container.appendChild(toast);

        setTimeout(() => toast.remove(), 4500);
    }

    window.UIModal = UIModal;
    window.UIToast = { show: showToast };

    document.addEventListener("click", function (e) {
        const dismissModalBtn = e.target.closest("[data-ui-dismiss='modal']");
        if (dismissModalBtn) {
            const modalEl = dismissModalBtn.closest(".ui-modal-backdrop");
            if (modalEl) UIModal.getOrCreateInstance(modalEl)?.hide();
            return;
        }

        if (e.target.classList && e.target.classList.contains("ui-modal-backdrop")) {
            UIModal.getOrCreateInstance(e.target)?.hide();
            return;
        }

        const dismissAlertBtn = e.target.closest("[data-ui-dismiss='alert']");
        if (dismissAlertBtn) {
            const alertEl = dismissAlertBtn.closest(".ui-alert, .alert");
            if (alertEl) alertEl.remove();
            return;
        }

        const dropdownBtn = e.target.closest("[data-ui-dropdown]");
        if (dropdownBtn) {
            e.preventDefault();
            e.stopPropagation();
            const targetId = dropdownBtn.getAttribute("data-ui-dropdown");
            const menu = document.getElementById(targetId);
            document.querySelectorAll("[data-ui-dropdown-menu]").forEach(m => {
                if (m !== menu) m.classList.add("hidden");
            });
            if (menu) menu.classList.toggle("hidden");
            return;
        }

        if (!e.target.closest("[data-ui-dropdown-menu]")) {
            document.querySelectorAll("[data-ui-dropdown-menu]").forEach(m => m.classList.add("hidden"));
        }

        const collapseBtn = e.target.closest("[data-ui-collapse]");
        if (collapseBtn) {
            const targetId = collapseBtn.getAttribute("data-ui-collapse");
            const target = document.getElementById(targetId);
            if (target) target.classList.toggle("hidden");
        }
    });

    document.addEventListener("keydown", function (e) {
        if (e.key === "Escape") {
            document.querySelectorAll(".ui-modal-backdrop.is-open").forEach(m => UIModal.getOrCreateInstance(m)?.hide());
            document.querySelectorAll("[data-ui-dropdown-menu]").forEach(m => m.classList.add("hidden"));
        }
    });

    if (window.lucide && typeof window.lucide.createIcons === "function") {
        document.addEventListener("DOMContentLoaded", () => window.lucide.createIcons());
    }
})(window, window.jQuery);
