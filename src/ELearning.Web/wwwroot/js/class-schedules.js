(function () {
    "use strict";

    const role = (window.__SCHEDULE_ROLE || "Student").trim();
    const isAdmin = role === "Admin";
    const isTeacher = role === "Teacher";

    const DAY_NAMES = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    let allSchedules = [];
    let optionsData = { courses: [], batches: [], teachers: [], students: [] };
    let selectedDay = "";
    let selectedStudentIds = new Set();

    function esc(v) {
        return String(v ?? "").replace(/[&<>"']/g, c => ({
            "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;"
        }[c]));
    }

    function showAlert(msg, type = "success") {
        const cls = type === "danger" ? "ui-alert-danger" : type === "warning" ? "ui-alert-warning" : "ui-alert-success";
        $("#scheduleAlert").html(`<div class="ui-alert ${cls} flex items-center justify-between">
            <span>${esc(msg)}</span>
            <button type="button" class="text-xs underline ml-3" onclick="this.parentElement.remove()">Dismiss</button>
        </div>`);
    }

    function formatTime12(hhmm) {
        if (!hhmm) return "";
        const parts = hhmm.split(":");
        let h = parseInt(parts[0], 10);
        const m = parts[1] || "00";
        const ampm = h >= 12 ? "PM" : "AM";
        h = h % 12 || 12;
        return `${h}:${m} ${ampm}`;
    }

    function refreshIcons() {
        if (window.lucide && typeof window.lucide.createIcons === "function") {
            window.lucide.createIcons();
        }
    }

    function loadSchedules() {
        $.get("/api/schedules")
            .done(data => {
                allSchedules = Array.isArray(data) ? data : [];
                renderSchedules();
            })
            .fail(() => {
                $("#scheduleContainer").html(`<div class="ui-alert ui-alert-danger">Failed to load class schedules.</div>`);
            });
    }

    function loadOptions() {
        if (!isAdmin && !isTeacher) return $.Deferred().resolve().promise();
        return $.get("/api/schedules/options")
            .done(data => {
                optionsData = data || { courses: [], batches: [], teachers: [], students: [] };
                populateFormSelects();
            });
    }

    function populateFormSelects() {
        const courseSel = $("#schedCourseId");
        courseSel.empty().append(`<option value="">-- Select Course --</option>`);
        (optionsData.courses || []).forEach(c => {
            courseSel.append(`<option value="${c.id}">${esc(c.courseCode)} - ${esc(c.title)}</option>`);
        });

        const batchSel = $("#schedBatchId");
        batchSel.empty().append(`<option value="">-- All / No Specific Batch --</option>`);
        (optionsData.batches || []).forEach(b => {
            batchSel.append(`<option value="${b.id}" data-course-id="${b.courseId}" data-name="${esc(b.name)}">${esc(b.name)}</option>`);
        });

        const teacherSel = $("#schedTeacherId");
        teacherSel.empty().append(`<option value="">-- Select Teacher --</option>`);
        (optionsData.teachers || []).forEach(t => {
            teacherSel.append(`<option value="${t.id}">${esc(t.fullName)} (${esc(t.employeeId || t.email)})</option>`);
        });

        renderStudentPicker();
    }

    function filterBatchOptionsByCourse() {
        const courseId = $("#schedCourseId").val();
        const batchSel = $("#schedBatchId");
        const current = batchSel.val();
        batchSel.empty().append(`<option value="">-- All / No Specific Batch --</option>`);
        (optionsData.batches || [])
            .filter(b => !courseId || String(b.courseId) === String(courseId))
            .forEach(b => {
                batchSel.append(`<option value="${b.id}" data-course-id="${b.courseId}" data-name="${esc(b.name)}">${esc(b.name)}</option>`);
            });
        if (current && batchSel.find(`option[value="${current}"]`).length) {
            batchSel.val(current);
        }
    }

    function getFilteredPickerStudents() {
        const q = ($("#studentPickerSearch").val() || "").trim().toLowerCase();
        return (optionsData.students || []).filter(s => {
            if (!q) return true;
            const hay = `${s.fullName} ${s.studentCode} ${s.batch || ""} ${s.section || ""}`.toLowerCase();
            return hay.includes(q);
        });
    }

    function renderStudentPicker() {
        const list = $("#studentPickerList");
        const students = getFilteredPickerStudents();
        $("#selectedStudentsCount").text(selectedStudentIds.size);

        if (!students.length) {
            list.html(`<div class="p-3 text-xs text-slate-500 text-center">No matching students found.</div>`);
            return;
        }

        const html = students.map(s => {
            const checked = selectedStudentIds.has(s.id) ? "checked" : "";
            const meta = [s.studentCode, s.batch, s.section ? `Sec ${s.section}` : ""].filter(Boolean).join(" • ");
            return `<label class="flex items-center justify-between gap-2 px-3 py-2 hover:bg-slate-100 dark:hover:bg-slate-800/60 cursor-pointer text-xs">
                <span class="flex items-center gap-2.5">
                    <input type="checkbox" class="sched-student-cb rounded border-slate-300 text-indigo-600 focus:ring-indigo-500" value="${s.id}" ${checked} />
                    <span class="font-medium text-slate-800 dark:text-slate-100">${esc(s.fullName)}</span>
                </span>
                <span class="text-[11px] text-slate-500 dark:text-slate-400">${esc(meta)}</span>
            </label>`;
        }).join("");

        list.html(html);
    }

    function renderSchedules() {
        const q = ($("#scheduleSearchInput").val() || "").trim().toLowerCase();
        const filtered = allSchedules.filter(s => {
            if (selectedDay !== "" && String(s.dayOfWeek) !== String(selectedDay)) return false;
            if (!q) return true;
            const hay = `${s.courseTitle} ${s.courseCode} ${s.teacherName} ${s.batchName || ""} ${s.section || ""} ${s.room || ""} ${s.dayName}`.toLowerCase();
            return hay.includes(q);
        });

        const container = $("#scheduleContainer");
        if (!filtered.length) {
            container.html(`<div class="ui-card p-8 text-center">
                <p class="text-sm font-semibold text-slate-700 dark:text-slate-200 mb-1">No classes scheduled</p>
                <p class="text-xs text-slate-500 dark:text-slate-400 mb-0">Try selecting another day or clearing your search filter.</p>
            </div>`);
            return;
        }

        // Group by DayOfWeek (0..6)
        const groups = new Map();
        DAY_NAMES.forEach((name, idx) => groups.set(idx, []));
        filtered.forEach(item => {
            if (!groups.has(item.dayOfWeek)) groups.set(item.dayOfWeek, []);
            groups.get(item.dayOfWeek).push(item);
        });

        let html = "";
        groups.forEach((items, dayIdx) => {
            if (!items.length) return;
            html += `<div class="ui-card overflow-hidden">
                <div class="px-5 py-3 bg-slate-50 dark:bg-slate-900/60 border-b border-slate-200 dark:border-slate-800 flex items-center justify-between">
                    <div class="flex items-center gap-2">
                        <i data-lucide="calendar" class="w-4 h-4 text-indigo-600 dark:text-indigo-400"></i>
                        <h3 class="text-sm font-bold text-slate-900 dark:text-white mb-0">${DAY_NAMES[dayIdx]}</h3>
                    </div>
                    <span class="ui-badge ui-badge-indigo">${items.length} ${items.length === 1 ? "Class" : "Classes"}</span>
                </div>
                <div class="divide-y divide-slate-100 dark:divide-slate-800">
                    ${items.map(renderScheduleRow).join("")}
                </div>
            </div>`;
        });

        container.html(html);
        refreshIcons();
    }

    function renderScheduleRow(s) {
        const batchBadge = s.batchName ? `<span class="ui-badge ui-badge-slate">${esc(s.batchName)}</span>` : "";
        const sectionBadge = s.section ? `<span class="ui-badge ui-badge-slate">Sec ${esc(s.section)}</span>` : "";
        const roomText = s.room ? esc(s.room) : "Room TBA";

        let actions = "";
        if (isAdmin) {
            actions = `
                <button type="button" class="ui-btn ui-btn-outline ui-btn-xs view-students-btn" data-id="${s.id}">
                    <i data-lucide="users" class="w-3.5 h-3.5"></i>
                    <span>Students (${s.studentsCount})</span>
                </button>
                <button type="button" class="ui-btn ui-btn-outline ui-btn-xs edit-schedule-btn" data-id="${s.id}">
                    <i data-lucide="pencil" class="w-3.5 h-3.5"></i>
                    <span>Edit</span>
                </button>
                <button type="button" class="ui-btn ui-btn-danger ui-btn-xs delete-schedule-btn" data-id="${s.id}">
                    <i data-lucide="trash-2" class="w-3.5 h-3.5"></i>
                </button>`;
        } else if (isTeacher) {
            actions = `
                <button type="button" class="ui-btn ui-btn-outline ui-btn-xs view-students-btn" data-id="${s.id}">
                    <i data-lucide="users" class="w-3.5 h-3.5"></i>
                    <span>Students (${s.studentsCount})</span>
                </button>
                <button type="button" class="ui-btn ui-btn-primary ui-btn-xs edit-schedule-btn" data-id="${s.id}">
                    <i data-lucide="clock" class="w-3.5 h-3.5"></i>
                    <span>Change Time / Room</span>
                </button>`;
        } else {
            actions = `<span class="ui-badge ui-badge-emerald">${s.studentsCount} Classmates</span>`;
        }

        return `<div class="p-4 sm:px-5 flex flex-col lg:flex-row lg:items-center justify-between gap-4 hover:bg-slate-50/70 dark:hover:bg-slate-900/40 transition-colors">
            <div class="flex flex-col sm:flex-row sm:items-center gap-4">
                <div class="min-w-[140px] px-3 py-2 rounded-xl bg-indigo-50 dark:bg-indigo-950/50 border border-indigo-100 dark:border-indigo-900/60 text-center">
                    <div class="text-xs font-bold text-indigo-700 dark:text-indigo-300">${formatTime12(s.startTime)}</div>
                    <div class="text-[11px] text-indigo-500 dark:text-indigo-400">to ${formatTime12(s.endTime)}</div>
                </div>
                <div class="space-y-1">
                    <div class="flex flex-wrap items-center gap-2">
                        <span class="text-xs font-mono font-semibold text-indigo-600 dark:text-indigo-400">${esc(s.courseCode)}</span>
                        <span class="text-sm font-bold text-slate-900 dark:text-white">${esc(s.courseTitle)}</span>
                        ${batchBadge}
                        ${sectionBadge}
                    </div>
                    <div class="flex flex-wrap items-center gap-4 text-xs text-slate-500 dark:text-slate-400">
                        <span class="inline-flex items-center gap-1"><i data-lucide="user" class="w-3.5 h-3.5"></i> ${esc(s.teacherName)}</span>
                        <span class="inline-flex items-center gap-1"><i data-lucide="map-pin" class="w-3.5 h-3.5"></i> ${roomText}</span>
                        ${s.notes ? `<span class="inline-flex items-center gap-1"><i data-lucide="info" class="w-3.5 h-3.5"></i> ${esc(s.notes)}</span>` : ""}
                    </div>
                </div>
            </div>
            <div class="flex flex-wrap items-center gap-2 shrink-0">
                ${actions}
            </div>
        </div>`;
    }

    function openScheduleModal(schedule = null) {
        $("#scheduleModalError").empty();
        $("#schedId").val(schedule ? schedule.id : "");

        if (isAdmin) {
            $("#adminScheduleFields").removeClass("hidden");
            $("#adminStudentsSection").removeClass("hidden");
            $("#schedCourseId, #schedTeacherId").prop("required", true);
        } else {
            $("#adminScheduleFields").addClass("hidden");
            $("#adminStudentsSection").addClass("hidden");
            $("#schedCourseId, #schedTeacherId").prop("required", false);
        }

        if (schedule) {
            $("#scheduleModalTitle").text(isAdmin ? "Edit Class Schedule" : `Reschedule: ${schedule.courseCode} - ${schedule.courseTitle}`);
            $("#scheduleModalSubtitle").text("Updating the schedule will notify all assigned students.");
            $("#schedCourseId").val(schedule.courseId);
            filterBatchOptionsByCourse();
            $("#schedBatchId").val(schedule.courseBatchId || "");
            $("#schedTeacherId").val(schedule.teacherId);
            $("#schedSection").val(schedule.section || "");
            $("#schedDayOfWeek").val(String(schedule.dayOfWeek));
            $("#schedStartTime").val(schedule.startTime || "09:00");
            $("#schedEndTime").val(schedule.endTime || "10:30");
            $("#schedRoom").val(schedule.room || "");
            $("#schedNotes").val(schedule.notes || "");
            selectedStudentIds = new Set(schedule.studentIds || []);
        } else {
            $("#scheduleModalTitle").text("Add Class Schedule");
            $("#scheduleModalSubtitle").text("Assigned students will receive a real-time notification.");
            $("#scheduleForm")[0].reset();
            $("#schedDayOfWeek").val(selectedDay !== "" ? selectedDay : "0");
            $("#schedStartTime").val("09:00");
            $("#schedEndTime").val("10:30");
            filterBatchOptionsByCourse();
            selectedStudentIds = new Set();
        }

        renderStudentPicker();
        if (window.UIModal) window.UIModal.open("#scheduleModal");
        refreshIcons();
    }

    // Event bindings
    $(document).on("click", ".day-tab", function () {
        $(".day-tab").removeClass("ui-btn-primary").addClass("ui-btn-outline");
        $(this).removeClass("ui-btn-outline").addClass("ui-btn-primary");
        selectedDay = String($(this).data("day") ?? "");
        renderSchedules();
    });

    $("#scheduleSearchInput").on("input", renderSchedules);
    $("#refreshScheduleBtn").on("click", loadSchedules);

    $("#openAddScheduleBtn").on("click", () => {
        loadOptions().then(() => openScheduleModal(null));
    });

    $("#schedCourseId").on("change", filterBatchOptionsByCourse);
    $("#studentPickerSearch").on("input", renderStudentPicker);

    $(document).on("change", ".sched-student-cb", function () {
        const id = $(this).val();
        if (this.checked) selectedStudentIds.add(id);
        else selectedStudentIds.delete(id);
        $("#selectedStudentsCount").text(selectedStudentIds.size);
    });

    $("#selectAllStudentsBtn").on("click", () => {
        getFilteredPickerStudents().forEach(s => selectedStudentIds.add(s.id));
        renderStudentPicker();
    });

    $("#clearStudentsBtn").on("click", () => {
        selectedStudentIds.clear();
        renderStudentPicker();
    });

    $("#selectBatchStudentsBtn").on("click", () => {
        const batchName = ($("#schedBatchId option:selected").data("name") || "").toString().trim().toLowerCase();
        const section = ($("#schedSection").val() || "").trim().toLowerCase();
        (optionsData.students || []).forEach(s => {
            const matchBatch = !batchName || (s.batch || "").trim().toLowerCase() === batchName;
            const matchSec = !section || (s.section || "").trim().toLowerCase() === section;
            if (matchBatch && matchSec) selectedStudentIds.add(s.id);
        });
        renderStudentPicker();
    });

    $(document).on("click", ".edit-schedule-btn", function () {
        const id = Number($(this).data("id"));
        const sched = allSchedules.find(x => x.id === id);
        if (!sched) return;
        loadOptions().then(() => openScheduleModal(sched));
    });

    $(document).on("click", ".view-students-btn", function () {
        const id = Number($(this).data("id"));
        const sched = allSchedules.find(x => x.id === id);
        if (!sched) return;
        $("#viewStudentsTitle").text(`${sched.courseCode} - ${sched.courseTitle}`);
        $("#viewStudentsSubtitle").text(`${sched.dayName} • ${formatTime12(sched.startTime)} - ${formatTime12(sched.endTime)} • ${sched.studentsCount} Students`);
        const list = $("#viewStudentsList");
        if (!sched.students || !sched.students.length) {
            list.html(`<div class="text-xs text-slate-500 text-center py-4">No students assigned to this class yet.</div>`);
        } else {
            list.html(sched.students.map(st => `
                <div class="flex items-center justify-between p-2.5 rounded-xl border border-slate-200 dark:border-slate-800 text-xs">
                    <div>
                        <div class="font-semibold text-slate-900 dark:text-white">${esc(st.fullName)}</div>
                        <div class="text-[11px] text-slate-500">${esc(st.studentCode)}</div>
                    </div>
                    <div class="flex items-center gap-1.5">
                        ${st.batch ? `<span class="ui-badge ui-badge-slate">${esc(st.batch)}</span>` : ""}
                        ${st.section ? `<span class="ui-badge ui-badge-indigo">Sec ${esc(st.section)}</span>` : ""}
                    </div>
                </div>`).join(""));
        }
        if (window.UIModal) window.UIModal.open("#scheduleStudentsModal");
    });

    $(document).on("click", ".delete-schedule-btn", function () {
        const id = Number($(this).data("id"));
        if (!confirm("Delete this class schedule?")) return;
        $.ajax({
            url: `/api/schedules/${id}`,
            method: "DELETE"
        }).done(() => {
            showAlert("Class schedule deleted.");
            loadSchedules();
        }).fail(xhr => {
            showAlert(xhr.responseJSON?.message || "Failed to delete schedule.", "danger");
        });
    });

    $("#scheduleForm").on("submit", function (e) {
        e.preventDefault();
        $("#scheduleModalError").empty();

        const id = $("#schedId").val();
        const payload = {
            courseId: Number($("#schedCourseId").val()) || 0,
            courseBatchId: $("#schedBatchId").val() ? Number($("#schedBatchId").val()) : null,
            teacherId: $("#schedTeacherId").val() || "",
            dayOfWeek: Number($("#schedDayOfWeek").val()),
            startTime: $("#schedStartTime").val(),
            endTime: $("#schedEndTime").val(),
            section: $("#schedSection").val() || null,
            room: $("#schedRoom").val() || null,
            notes: $("#schedNotes").val() || null,
            studentIds: Array.from(selectedStudentIds)
        };

        const btn = $("#saveScheduleBtn").prop("disabled", true).text("Saving...");
        $.ajax({
            url: id ? `/api/schedules/${id}` : "/api/schedules",
            method: id ? "PUT" : "POST",
            contentType: "application/json",
            data: JSON.stringify(payload)
        }).done(res => {
            if (window.UIModal) window.UIModal.close("#scheduleModal");
            showAlert(res?.message || (id ? "Class schedule updated." : "Class schedule created."));
            loadSchedules();
        }).fail(xhr => {
            const msg = xhr.responseJSON?.message || "Could not save class schedule.";
            $("#scheduleModalError").html(`<div class="ui-alert ui-alert-danger text-xs">${esc(msg)}</div>`);
        }).always(() => {
            btn.prop("disabled", false).text("Save Schedule");
        });
    });

    $(document).ready(() => {
        loadSchedules();
    });
})();
