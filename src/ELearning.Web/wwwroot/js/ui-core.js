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

    // Global 30-item cap + search for all <select> dropdowns across the project
    const MAX_SELECT_ITEMS = 30;
    let isUpdatingSelectCap = false;

    function renderCappedSelectOptions(selectEl, term) {
        const allOpts = selectEl.__uiAllOptions || [];
        const currentVal = selectEl.value;
        const q = (term || "").trim().toLowerCase();

        const placeholder = allOpts.filter(o => o.value === "");
        const nonEmpty = allOpts.filter(o => o.value !== "");
        const filtered = q
            ? nonEmpty.filter(o => o.text.toLowerCase().includes(q) || o.value.toLowerCase().includes(q))
            : nonEmpty;

        const capped = filtered.slice(0, MAX_SELECT_ITEMS);
        if (currentVal && !capped.some(o => o.value === currentVal)) {
            const cur = nonEmpty.find(o => o.value === currentVal);
            if (cur) capped.unshift(cur);
        }

        isUpdatingSelectCap = true;
        try {
            selectEl.innerHTML = "";
            placeholder.concat(capped).forEach(o => {
                const opt = document.createElement("option");
                opt.value = o.value;
                opt.textContent = o.text;
                Object.entries(o.attrs || {}).forEach(([k, v]) => opt.setAttribute(k, v));
                if (o.value === currentVal) opt.selected = true;
                selectEl.appendChild(opt);
            });
            if (currentVal) selectEl.value = currentVal;
        } finally {
            isUpdatingSelectCap = false;
        }
    }

    function applySelectCap(selectEl) {
        if (!selectEl || selectEl.tagName !== "SELECT" || selectEl.multiple || selectEl.classList.contains("ui-select-no-cap")) return;
        if (isUpdatingSelectCap) return;

        const opts = Array.from(selectEl.options);
        const nonEmptyCount = opts.filter(o => o.value !== "").length;
        if (nonEmptyCount <= MAX_SELECT_ITEMS) {
            if (selectEl.__uiSearchInput) {
                selectEl.__uiSearchInput.remove();
                selectEl.__uiSearchInput = null;
                selectEl.__uiAllOptions = null;
            }
            return;
        }

        selectEl.__uiAllOptions = opts.map(o => {
            const attrs = {};
            Array.from(o.attributes).forEach(a => {
                if (a.name !== "selected" && a.name !== "value") attrs[a.name] = a.value;
            });
            return { value: o.value, text: o.textContent || "", attrs };
        });

        if (!selectEl.__uiSearchInput) {
            const searchInput = document.createElement("input");
            searchInput.type = "search";
            searchInput.className = "ui-input text-xs py-1.5 mb-1.5 ui-select-search";
            searchInput.placeholder = `Search options (showing ${MAX_SELECT_ITEMS} of ${nonEmptyCount})...`;
            searchInput.addEventListener("input", function () {
                renderCappedSelectOptions(selectEl, this.value);
            });
            selectEl.parentNode?.insertBefore(searchInput, selectEl);
            selectEl.__uiSearchInput = searchInput;
        } else {
            selectEl.__uiSearchInput.placeholder = `Search options (showing ${MAX_SELECT_ITEMS} of ${nonEmptyCount})...`;
        }

        renderCappedSelectOptions(selectEl, selectEl.__uiSearchInput.value);
    }

    function scanAllSelects() {
        document.querySelectorAll("select").forEach(applySelectCap);
    }

    document.addEventListener("DOMContentLoaded", function () {
        scanAllSelects();
        const observer = new MutationObserver(mutations => {
            if (isUpdatingSelectCap) return;
            const touched = new Set();
            mutations.forEach(m => {
                if (m.target && m.target.tagName === "SELECT") {
                    touched.add(m.target);
                } else if (m.addedNodes) {
                    m.addedNodes.forEach(n => {
                        if (n.nodeType === 1) {
                            if (n.tagName === "SELECT") touched.add(n);
                            else if (n.querySelectorAll) n.querySelectorAll("select").forEach(s => touched.add(s));
                        }
                    });
                }
            });
            touched.forEach(applySelectCap);
        });
        observer.observe(document.body, { childList: true, subtree: true });
    });

    window.UISelectCap = { apply: applySelectCap, scan: scanAllSelects };
})(window, window.jQuery);
