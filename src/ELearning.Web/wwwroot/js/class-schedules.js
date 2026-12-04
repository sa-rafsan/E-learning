(function () {
    "use strict";

    const role = (window.__SCHEDULE_ROLE || "Student").trim();
    const isAdmin = role === "Admin";
    const isTeacher = role === "Teacher";

    const DAY_NAMES = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    let allSchedules = [];
    let optionsData = { courses: [], batches: [], teachers: [], students: [], sections: [], batchSections: [], enrollments: [] };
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

    function populateScheduleFilters() {
        const batchSel = $("#scheduleBatchFilter");
        const secSel = $("#scheduleSectionFilter");
        const curBatch = batchSel.val() || "";
        const curSec = secSel.val() || "";

        const batches = [...new Set(allSchedules.map(s => s.batchName).filter(Boolean))].sort();
        const sections = [...new Set(allSchedules.map(s => s.section).filter(Boolean))].sort();

        batchSel.empty().append(`<option value="">All Batches</option>`);
        batches.forEach(b => batchSel.append(`<option value="${esc(b)}">${esc(b)}</option>`));
        if (curBatch && batches.includes(curBatch)) batchSel.val(curBatch);

        secSel.empty().append(`<option value="">All Sections</option>`);
        sections.forEach(sec => secSel.append(`<option value="${esc(sec)}">Section ${esc(sec)}</option>`));
        if (curSec && sections.includes(curSec)) secSel.val(curSec);
    }

    function loadSchedules() {
        $.get("/api/schedules")
            .done(data => {
                allSchedules = Array.isArray(data) ? data : [];
                populateScheduleFilters();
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
                optionsData = data || { courses: [], batches: [], teachers: [], students: [], sections: [], batchSections: [], enrollments: [] };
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
        batchSel.empty().append(`<option value="">-- Select Batch --</option>`);
        (optionsData.batches || []).forEach(b => {
            const bName = b.batchName || b.name || "";
            const bLabel = b.batchCode ? `${bName} (${b.batchCode})` : bName;
            batchSel.append(`<option value="${b.id}" data-course-id="${b.courseId}" data-name="${esc(bName)}" data-code="${esc(b.batchCode || "")}">${esc(bLabel)}</option>`);
        });

        const teacherSel = $("#schedTeacherId");
        teacherSel.empty().append(`<option value="">-- Select Teacher --</option>`);
        (optionsData.teachers || []).forEach(t => {
            const tMeta = t.department || t.employeeId || t.email || "";
            teacherSel.append(`<option value="${t.id}">${esc(t.fullName)}${tMeta ? ` (${esc(tMeta)})` : ""}</option>`);
        });

        filterSectionOptionsByBatch();
        renderStudentPicker();
    }

    function filterBatchOptionsByCourse() {
        const courseId = $("#schedCourseId").val();
        const batchSel = $("#schedBatchId");
        const current = batchSel.val();

        if (!courseId) {
            batchSel.empty().append(`<option value="">-- Select Course First --</option>`);
            $("#schedTeacherId").val("");
            filterSectionOptionsByBatch();
            return;
        }

        const allCourseBatches = optionsData.batches || [];
        const courseBatches = allCourseBatches.filter(b => String(b.courseId) === String(courseId));

        batchSel.empty().append(`<option value="">-- Select Batch --</option>`);
        if (courseBatches.length > 0) {
            courseBatches.forEach(b => {
                const bName = b.batchName || b.name || "";
                const bLabel = b.batchCode ? `${bName} (${b.batchCode})` : bName;
                batchSel.append(`<option value="${b.id}" data-course-id="${b.courseId}" data-teacher-id="${b.teacherId || ""}" data-name="${esc(bName)}" data-code="${esc(b.batchCode || "")}" data-sections="${esc(JSON.stringify(b.sections || []))}">${esc(bLabel)}</option>`);
            });
        } else {
            batchSel.append(`<option value="" disabled>No batches found for this course</option>`);
        }

        if (current && batchSel.find(`option[value="${current}"]`).length) {
            batchSel.val(current);
        } else {
            $("#schedTeacherId").val("");
        }
        filterSectionOptionsByBatch();
    }

    function filterSectionOptionsByBatch(customCurrent = null) {
        const batchVal = $("#schedBatchId").val() || "";
        const $secHidden = $("#schedSection");
        const $secDisplay = $("#schedSectionDisplay");

        if (!batchVal) {
            $secHidden.val("");
            $secDisplay.val("");
            return;
        }

        // Auto-select teacher from batch (fallback to course teacher)
        const batchTeacherId = $("#schedBatchId option:selected").attr("data-teacher-id") || "";
        if (batchTeacherId) {
            $("#schedTeacherId").val(batchTeacherId);
        } else {
            const courseId = $("#schedCourseId").val();
            const course = (optionsData.courses || []).find(c => String(c.id) === String(courseId));
            $("#schedTeacherId").val(course?.teacherId ? String(course.teacherId) : "");
        }

        let sectionsList = [];
        try {
            const rawSecs = $("#schedBatchId option:selected").attr("data-sections");
            if (rawSecs) sectionsList = JSON.parse(rawSecs) || [];
        } catch { sectionsList = []; }

        if (!sectionsList.length && !batchVal.startsWith("mb:")) {
            sectionsList = (optionsData.batchSections || [])
                .filter(bs => String(bs.courseBatchId) === String(batchVal))
                .map(bs => bs.sectionName);
        }

        sectionsList = [...new Set(sectionsList.filter(Boolean))];
        const joined = customCurrent !== null && customCurrent !== ""
            ? customCurrent
            : sectionsList.join(", ");

        $secHidden.val(joined);
        $secDisplay.val(joined ? joined.split(",").map(s => `Section ${s.trim()}`).join(", ") : "No sections assigned");
    }

    function getBatchSectionStudentIdSet() {
        const batchVal = $("#schedBatchId").val() || "";
        const batchId = batchVal && !batchVal.startsWith("mb:") ? Number(batchVal) : 0;
        const batchName = ($("#schedBatchId option:selected").data("name") || "").toString().trim().toLowerCase();
        const batchCode = ($("#schedBatchId option:selected").data("code") || "").toString().trim().toLowerCase();
        const sectionRaw = ($("#schedSection").val() || "").trim().toLowerCase();
        const sectionSet = new Set(sectionRaw ? sectionRaw.split(",").map(s => s.trim()).filter(Boolean) : []);

        const enrolledInBatch = new Set(
            (optionsData.enrollments || [])
                .filter(e => batchId && Number(e.courseBatchId) === batchId)
                .map(e => e.studentId)
        );

        const result = new Set();
        if (!batchVal && sectionSet.size === 0) return result;

        (optionsData.students || []).forEach(s => {
            const stuBatch = (s.batch || "").trim().toLowerCase();
            const stuSec = (s.section || "").trim().toLowerCase();
            const matchBatch = !batchVal || enrolledInBatch.has(s.id) || (batchName && stuBatch === batchName) || (batchCode && stuBatch === batchCode);
            const matchSec = sectionSet.size === 0 || sectionSet.has(stuSec);
            if (matchBatch && matchSec) {
                result.add(s.id);
            }
        });
        return result;
    }

    function applyBatchSectionAutoSelect() {
        selectedStudentIds = getBatchSectionStudentIdSet();
        renderStudentPicker();
    }

    function getFilteredPickerStudents() {
        const q = ($("#studentPickerSearch").val() || "").trim().toLowerCase();
        return (optionsData.students || []).filter(s => {
            if (!q) return true;
            const code = s.studentId || s.studentCode || "";
            const hay = `${s.fullName} ${code} ${s.batch || ""} ${s.section || ""}`.toLowerCase();
            return hay.includes(q);
        });
    }

    function renderStudentPicker() {
        const list = $("#studentPickerList");
        const batchSet = getBatchSectionStudentIdSet();
        const students = getFilteredPickerStudents().slice().sort((a, b) => {
            const aIn = batchSet.has(a.id) ? 0 : 1;
            const bIn = batchSet.has(b.id) ? 0 : 1;
            if (aIn !== bIn) return aIn - bIn;
            return (a.fullName || "").localeCompare(b.fullName || "");
        });
        $("#selectedStudentsCount").text(selectedStudentIds.size);

        if (!students.length) {
            list.html(`<div class="p-3 text-xs text-slate-500 text-center">No matching students found.</div>`);
            return;
        }

        const totalStudents = students.length;
        const visibleStudents = students.slice(0, 30);

        const html = visibleStudents.map(s => {
            const checked = selectedStudentIds.has(s.id) ? "checked" : "";
            const code = s.studentId || s.studentCode || "";
            const meta = [code, s.batch, s.section ? `Sec ${s.section}` : ""].filter(Boolean).join(" • ");
            const isBatchMember = batchSet.has(s.id);
            const tag = isBatchMember
                ? `<span class="ui-badge ui-badge-indigo text-[10px]">Batch/Sec</span>`
                : (selectedStudentIds.has(s.id) ? `<span class="ui-badge ui-badge-amber text-[10px]">Extra</span>` : "");
            return `<label class="flex items-center justify-between gap-2 px-3 py-2 hover:bg-slate-100 dark:hover:bg-slate-800/60 cursor-pointer text-xs">
                <span class="flex items-center gap-2.5">
                    <input type="checkbox" class="sched-student-cb rounded border-slate-300 text-indigo-600 focus:ring-indigo-500" value="${s.id}" ${checked} />
                    <span class="font-medium text-slate-800 dark:text-slate-100">${esc(s.fullName)}</span>
                    ${tag}
                </span>
                <span class="text-[11px] text-slate-500 dark:text-slate-400">${esc(meta)}</span>
            </label>`;
        }).join("");

        const capNote = totalStudents > 30
            ? `<div class="px-3 py-2 text-[11px] text-slate-500 bg-slate-100 dark:bg-slate-800/70 text-center">Showing 30 of ${totalStudents} students. Search above to find more.</div>`
            : "";

        list.html(html + capNote);
    }

    function renderSchedules() {
        const q = ($("#scheduleSearchInput").val() || "").trim().toLowerCase();
        const batchFilter = ($("#scheduleBatchFilter").val() || "").trim();
        const sectionFilter = ($("#scheduleSectionFilter").val() || "").trim();
        const filteredAll = allSchedules.filter(s => {
            if (selectedDay !== "" && String(s.dayOfWeek) !== String(selectedDay)) return false;
            if (batchFilter && (s.batchName || "") !== batchFilter) return false;
            if (sectionFilter && (s.section || "").toLowerCase() !== sectionFilter.toLowerCase()) return false;
            if (!q) return true;
            const hay = `${s.courseTitle} ${s.courseCode} ${s.teacherName} ${s.batchName || ""} ${s.section || ""} ${s.room || ""} ${s.dayName}`.toLowerCase();
            return hay.includes(q);
        });

        const container = $("#scheduleContainer");
        if (!filteredAll.length) {
            container.html(`<div class="ui-card p-8 text-center">
                <p class="text-sm font-semibold text-slate-700 dark:text-slate-200 mb-1">No classes scheduled</p>
                <p class="text-xs text-slate-500 dark:text-slate-400 mb-0">Try selecting another day or clearing your search filter.</p>
            </div>`);
            return;
        }

        const filtered = filteredAll.slice(0, 30);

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
            $("#schedCourseId, #schedBatchId").prop("required", true);
        } else {
            $("#adminScheduleFields").addClass("hidden");
            $("#adminStudentsSection").addClass("hidden");
            $("#schedCourseId, #schedBatchId").prop("required", false);
        }

        $("#schedAllDays").prop("checked", false);
        $('input[name="schedDays"]').prop("checked", false);

        if (schedule) {
            $("#scheduleModalTitle").text(isAdmin ? "Edit Class Schedule" : `Reschedule: ${schedule.courseCode} - ${schedule.courseTitle}`);
            $("#scheduleModalSubtitle").text("Updating the schedule will notify all assigned students.");
            $("#schedCourseId").val(schedule.courseId);
            filterBatchOptionsByCourse();
            $("#schedBatchId").val(schedule.courseBatchId || "");
            filterSectionOptionsByBatch(schedule.section || "");
            if (schedule.teacherId) $("#schedTeacherId").val(schedule.teacherId);
            $(`input[name="schedDays"][value="${schedule.dayOfWeek}"]`).prop("checked", true);
            $("#schedStartTime").val(schedule.startTime || "09:00");
            $("#schedEndTime").val(schedule.endTime || "10:30");
            $("#schedRoom").val(schedule.room || "");
            $("#schedNotes").val(schedule.notes || "");
            selectedStudentIds = new Set(schedule.studentIds || []);
        } else {
            $("#scheduleModalTitle").text("Add Class Schedule");
            $("#scheduleModalSubtitle").text("Batch & Section students are auto-selected; you can also add extra students.");
            $("#scheduleForm")[0].reset();
            const defaultDay = selectedDay !== "" ? selectedDay : "0";
            $(`input[name="schedDays"][value="${defaultDay}"]`).prop("checked", true);
            $("#schedStartTime").val("09:00");
            $("#schedEndTime").val("10:30");
            filterBatchOptionsByCourse();
            selectedStudentIds = new Set();
        }

        renderStudentPicker();
        if (window.UIModal) window.UIModal.getOrCreateInstance("#scheduleModal")?.show();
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
    $("#scheduleBatchFilter, #scheduleSectionFilter").on("change", renderSchedules);
    $("#refreshScheduleBtn").on("click", loadSchedules);

    $("#openAddScheduleBtn").on("click", () => {
        loadOptions().then(() => openScheduleModal(null));
    });

    $("#schedCourseId").on("change", () => {
        filterBatchOptionsByCourse();
        applyBatchSectionAutoSelect();
    });
    $("#schedBatchId").on("change", () => {
        filterSectionOptionsByBatch();
        applyBatchSectionAutoSelect();
    });
    $("#schedAllDays").on("change", function () {
        $('input[name="schedDays"]').prop("checked", this.checked);
    });
    $(document).on("change", 'input[name="schedDays"]', function () {
        const total = $('input[name="schedDays"]').length;
        const checked = $('input[name="schedDays"]:checked').length;
        $("#schedAllDays").prop("checked", total > 0 && total === checked);
    });
    $("#studentPickerSearch").on("input", renderStudentPicker);

    $(document).on("change", ".sched-student-cb", function () {
        const id = Number($(this).val());
        if (this.checked) selectedStudentIds.add(id);
        else selectedStudentIds.delete(id);
        renderStudentPicker();
    });

    $("#selectAllStudentsBtn").on("click", () => {
        getFilteredPickerStudents().forEach(s => selectedStudentIds.add(s.id));
        renderStudentPicker();
    });

    $("#clearStudentsBtn").on("click", () => {
        selectedStudentIds.clear();
        renderStudentPicker();
    });

    $("#selectBatchStudentsBtn").on("click", applyBatchSectionAutoSelect);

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
        if (window.UIModal) window.UIModal.getOrCreateInstance("#scheduleStudentsModal")?.show();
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
        const selectedDays = $('input[name="schedDays"]:checked').map((_, el) => Number(el.value)).get();
        if (selectedDays.length === 0) {
            $("#scheduleModalError").html(`<div class="ui-alert ui-alert-danger text-xs">Please select at least one day of week.</div>`);
            return;
        }

        const batchVal = ($("#schedBatchId").val() || "").toString();
        const isMasterBatch = batchVal.startsWith("mb:");
        const payload = {
            courseId: Number($("#schedCourseId").val()) || 0,
            courseBatchId: batchVal && !isMasterBatch ? Number(batchVal) : null,
            masterBatchId: isMasterBatch ? Number(batchVal.slice(3)) : null,
            teacherId: $("#schedTeacherId").val() ? Number($("#schedTeacherId").val()) : null,
            dayOfWeek: selectedDays[0],
            daysOfWeek: selectedDays,
            startTime: $("#schedStartTime").val(),
            endTime: $("#schedEndTime").val(),
            section: $("#schedSection").val() || null,
            room: $("#schedRoom").val() || null,
            notes: $("#schedNotes").val() || null,
            studentIds: Array.from(selectedStudentIds).map(Number).filter(n => !isNaN(n) && n > 0)
        };

        const btn = $("#saveScheduleBtn").prop("disabled", true).text("Saving...");
        $.ajax({
            url: id ? `/api/schedules/${id}` : "/api/schedules",
            method: id ? "PUT" : "POST",
            contentType: "application/json",
            data: JSON.stringify(payload)
        }).done(res => {
            if (window.UIModal) window.UIModal.getOrCreateInstance("#scheduleModal")?.hide();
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
