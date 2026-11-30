$(function () {
    function applyTheme(theme) {
        const isDark = theme === "dark";
        document.documentElement.classList.toggle("dark", isDark);
        document.body.classList.toggle("dark-mode", isDark);
        $("#themeIconSun").toggleClass("hidden", isDark);
        $("#themeIconMoon").toggleClass("hidden", !isDark);
        $("#themeToggleBtn")
            .toggleClass("text-amber-500", !isDark)
            .toggleClass("text-sky-400", isDark);
    }

    const savedTheme = localStorage.getItem("elearning-theme") || "light";
    applyTheme(savedTheme);

    $("#themeToggleBtn").on("click", function () {
        const next = document.documentElement.classList.contains("dark") ? "light" : "dark";
        localStorage.setItem("elearning-theme", next);
        applyTheme(next);
    });

    const $greeting = $("#topbarGreetingPrefix");
    if ($greeting.length) {
        const hour = new Date().getHours();
        const prefix = hour < 12 ? "Good Morning" : (hour < 17 ? "Good Noon" : "Good Evening");
        $greeting.text(prefix);
    }

    const isSidebarCollapsed = localStorage.getItem("elearning-sidebar-collapsed") === "true";
    $(".app-sidebar").toggleClass("hidden", isSidebarCollapsed);

    $("#topbarSidebarToggle").on("click", function () {
        const $sidebar = $(".app-sidebar");
        $sidebar.toggleClass("hidden");
        localStorage.setItem("elearning-sidebar-collapsed", $sidebar.hasClass("hidden") ? "true" : "false");
    });

    const $search = $("#topbarMenuSearch");
    const $results = $("#topbarSearchResults");
    if ($search.length) {
        const role = ($search.data("role") || "").toString();
        const menus = [
            { label: "Class Schedule", url: "/Schedules", keywords: "schedule timetable weekly class time" },
            { label: "Messages / Chat", url: "/Messages", keywords: "messages chat support inbox" },
            { label: "Notifications", url: "/Notifications", keywords: "notifications alerts bell" },
            { label: "My Profile & Password", url: "/Account/Profile", keywords: "profile password account" },
            { label: "Browse Courses", url: "/Courses", keywords: "courses explore catalog" }
        ];

        if (role === "Admin") {
            menus.unshift(
                { label: "Admin Dashboard", url: "/Admin/Dashboard", keywords: "admin dashboard home" },
                { label: "Manage Teachers", url: "/Admin/Teachers", keywords: "teachers faculty" },
                { label: "Manage Students", url: "/Admin/Students", keywords: "students roster" },
                { label: "Courses & Batches", url: "/Admin/Courses", keywords: "courses batches" },
                { label: "Support Inbox", url: "/Admin/Support", keywords: "support tickets help" },
                { label: "Master Settings", url: "/Admin/Settings", keywords: "settings department batch semester" }
            );
        } else if (role === "Teacher") {
            menus.unshift(
                { label: "Teacher Dashboard", url: "/Teacher/Dashboard", keywords: "teacher dashboard attendance enrolled submissions" }
            );
        } else {
            menus.unshift(
                { label: "Student Dashboard", url: "/Student/Dashboard", keywords: "student dashboard progress quiz assignment" },
                { label: "My Attendance", url: "/Student/Attendance", keywords: "attendance" }
            );
        }

        function renderSearch(term) {
            const q = (term || "").trim().toLowerCase();
            const matches = q
                ? menus.filter(m => m.label.toLowerCase().includes(q) || m.keywords.includes(q))
                : menus.slice(0, 6);

            if (!matches.length) {
                $results.html('<div class="px-3 py-2 text-xs text-slate-400">No matching menu found.</div>').removeClass("hidden");
                return;
            }

            $results.html(matches.map(m => `<a href="${m.url}" class="block px-3 py-2 text-xs text-slate-700 dark:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 rounded-lg no-underline">${m.label}</a>`).join(""))
                .removeClass("hidden");
        }

        $search.on("focus input", function () {
            renderSearch($(this).val());
        });

        $(document).on("click", function (e) {
            if (!$(e.target).closest("#topbarMenuSearch, #topbarSearchResults").length) {
                $results.addClass("hidden");
            }
        });

        $(document).on("keydown", function (e) {
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
                e.preventDefault();
                $search.focus().select();
            }
        });
    }
});
