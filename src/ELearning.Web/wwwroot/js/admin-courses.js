$(function () {
    let coursesCache = [];
    let teacherOptions = [];
    let studentOptions = [];
    let currentManageCourseId = null;
    let currentManageCourseCode = "";
    let currentManageCourseWeeks = 12;
    let batchNameManuallyEdited = false;
    let batchCodeManuallyEdited = false;
    let currentCourseBatches = [];

    const createCourseModalEl = document.getElementById("createCourseModal");
    const editCourseModalEl = document.getElementById("editCourseModal");
    const manageCourseModalEl = document.getElementById("manageCourseModal");

    const createCourseModal = createCourseModalEl ? new UIModal(createCourseModalEl) : null;
    const editCourseModal = editCourseModalEl ? new UIModal(editCourseModalEl) : null;
    const manageCourseModal = manageCourseModalEl ? new UIModal(manageCourseModalEl) : null;

    function escapeHtml(text) {
        return $("<div>").text(text ?? "").html();
    }

    function showCourseAlert(message, type) {
        $("#adminAlertContainer").html(`
            <div class="ui-alert ui-alert-${type === "danger" ? "danger" : "success"} mb-3">
                <span>${escapeHtml(message)}</span>
                <button type="button" class="text-current opacity-60 hover:opacity-100 bg-transparent border-0 cursor-pointer" data-ui-dismiss="alert" aria-label="Close">&times;</button>
            </div>`);
    }

    function showManageAlert(message, type) {
        $("#manageCourseAlert").html(`
            <div class="ui-alert ui-alert-${type === "danger" ? "danger" : "success"} mb-3">
                <span>${escapeHtml(message)}</span>
                <button type="button" class="text-current opacity-60 hover:opacity-100 bg-transparent border-0 cursor-pointer" data-ui-dismiss="alert" aria-label="Close">&times;</button>
            </div>`);
    }

    function loadOptions() {
        return $.get("/api/admin/courses/options").done(function (data) {
            teacherOptions = data.teachers || [];
            studentOptions = data.students || [];

            const teacherOptsHtml = teacherOptions.map(t =>
                `<option value="${t.id}">${escapeHtml(t.fullName)} (${escapeHtml(t.email)})</option>`
            ).join("");

            $("#courseTeacher").html(`<option value="">-- Assign Later --</option>${teacherOptsHtml}`);
            $("#editCourseTeacher").html(`<option value="">-- Assign Later --</option>${teacherOptsHtml}`);
        });
    }

    function renderCourses(courses) {
        const $tbody = $("#coursesTableBody");
        if (!courses.length) {
            $tbody.html('<tr><td colspan="8" class="text-center py-6 text-xs text-slate-400">No courses found.</td></tr>');
            return;
        }

        const total = courses.length;
        const visible = courses.slice(0, 30);

        const editIcon = `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7"/><path d="M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z"/></svg>`;
        const manageIcon = `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><line x1="4" y1="21" x2="4" y2="14"/><line x1="4" y1="10" x2="4" y2="3"/><line x1="12" y1="21" x2="12" y2="12"/><line x1="12" y1="8" x2="12" y2="3"/><line x1="20" y1="21" x2="20" y2="16"/><line x1="20" y1="12" x2="20" y2="3"/><line x1="1" y1="14" x2="7" y2="14"/><line x1="9" y1="8" x2="15" y2="8"/><line x1="17" y1="16" x2="23" y2="16"/></svg>`;
        const deleteIcon = `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>`;

        const rows = visible.map(c => {
            const initials = (c.title || "C").split(" ").map(p => p[0]).join("").substring(0, 2).toUpperCase();
            const thumb = c.imagePath
                ? `<img src="${escapeHtml(c.imagePath)}" alt="${escapeHtml(c.title)}" class="w-14 h-10 rounded-lg object-cover border border-slate-200 dark:border-slate-700 shadow-sm shrink-0" />`
                : `<div class="w-14 h-10 rounded-lg bg-gradient-to-br from-blue-600 to-indigo-600 text-white text-xs font-bold flex items-center justify-center shadow-sm shrink-0">${escapeHtml(initials)}</div>`;
            const hasBasicDeps = (c.enrolledStudentsCount || 0) > 0 || (c.batchesCount || 0) > 0;
            const deleteBtn = hasBasicDeps
                ? `<button type="button" class="dir-action-btn opacity-40 cursor-not-allowed" disabled title="Cannot delete course with active batches or enrolled students" aria-label="Cannot delete">${deleteIcon}</button>`
                : `<button type="button" class="dir-action-btn text-rose-600 hover:bg-rose-50 btn-delete-course" data-id="${c.id}" data-title="${escapeHtml(c.title)}" title="Delete Course" aria-label="Delete Course">${deleteIcon}</button>`;
            return `
            <tr>
                <td>
                    <div class="flex items-center gap-3">
                        ${thumb}
                        <span class="font-semibold text-slate-900 dark:text-white">${escapeHtml(c.title)}</span>
                    </div>
                </td>
                <td><span class="ui-badge ui-badge-slate font-mono">${escapeHtml(c.courseCode || "-")}</span></td>
                <td><span class="text-xs font-semibold text-slate-600 dark:text-slate-300">${c.durationWeeks || 12}w</span></td>
                <td>${escapeHtml(c.category)}</td>
                <td class="text-center"><span class="ui-badge ui-badge-indigo">${c.batchesCount || 0}</span></td>
                <td>${escapeHtml(c.teacherName || "TBA")}</td>
                <td class="text-center"><span class="ui-badge ui-badge-slate">${c.enrolledStudentsCount || 0}</span></td>
                <td class="text-end text-nowrap">
                    <div class="inline-flex items-center gap-1">
                        <button type="button" class="dir-action-btn dir-action-edit btn-edit-course" data-id="${c.id}" title="Edit Course" aria-label="Edit Course">${editIcon}</button>
                        <button type="button" class="dir-action-btn dir-action-view btn-manage-course" data-id="${c.id}" title="Manage Batches &amp; Students" aria-label="Manage Course">${manageIcon}</button>
                        ${deleteBtn}
                    </div>
                </td>
            </tr>`;
        });

        const capRow = total > 30
            ? `<tr><td colspan="8" class="text-center py-2 text-xs text-slate-500 bg-slate-50 dark:bg-slate-800/50">Showing 30 of ${total} courses. Use search above to find more.</td></tr>`
            : "";

        $tbody.html(rows.join("") + capRow);
    }

    function applyCourseFilter() {
        const q = ($("#courseSearchInput").val() || "").trim().toLowerCase();
        const filtered = !q
            ? coursesCache
            : coursesCache.filter(c => `${c.title} ${c.courseCode || ""} ${c.category || ""} ${c.teacherName || ""}`.toLowerCase().includes(q));
        renderCourses(filtered);
    }

    function loadCourses() {
        $.get("/api/admin/courses")
            .done(function (courses) {
                coursesCache = courses;
                $("#statCourses").text(courses.length);
                applyCourseFilter();
            })
            .fail(() => showCourseAlert("Failed to load courses.", "danger"));
    }

    $(document).on("input", "#courseSearchInput", applyCourseFilter);

    $("#openCreateCourseBtn").on("click", function () {
        window.location.href = "/Admin/CourseForm";
    });

    $("#createCourseForm").on("submit", function (e) {
        e.preventDefault();
        $("#createCourseFormError").addClass("d-none").text("");

        const title = ($("#courseTitle").val() || "").trim();
        const category = ($("#courseCategory").val() || "").trim();
        const description = ($("#courseDescription").val() || "").trim();
        const duration = parseInt($("#courseDuration").val(), 10);
        let valid = true;

        if (!title) { $("#courseTitle").addClass("is-invalid"); $("#courseTitleError").text("Course Title is required."); valid = false; }
        else { $("#courseTitle").removeClass("is-invalid"); }

        if (!category) { $("#courseCategory").addClass("is-invalid"); $("#courseCategoryError").text("Category is required."); valid = false; }
        else { $("#courseCategory").removeClass("is-invalid"); }

        if (!description) { $("#courseDescription").addClass("is-invalid"); $("#courseDescriptionError").text("Description is required."); valid = false; }
        else { $("#courseDescription").removeClass("is-invalid"); }

        if (!duration || duration < 1) { $("#courseDuration").addClass("is-invalid"); $("#courseDurationError").text("Duration must be at least 1 hour."); valid = false; }
        else { $("#courseDuration").removeClass("is-invalid"); }

        if (!valid) return;

        const teacherVal = $("#courseTeacher").val();
        $.ajax({
            url: "/api/admin/courses",
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({
                title,
                category,
                description,
                durationHours: duration,
                teacherId: teacherVal ? parseInt(teacherVal, 10) : null,
                isPublished: $("#courseIsPublished").is(":checked")
            }),
            success: function (created) {
                createCourseModal.hide();
                showCourseAlert(`Course '${created.title}' created successfully.`, "success");
                loadCourses();
            },
            error: function (xhr) {
                $("#createCourseFormError").removeClass("d-none").text(xhr.responseJSON?.message || "Failed to create course.");
            }
        });
    });

    // --- Edit Course Modal ---
    $(document).on("click", ".btn-edit-course", function () {
        const id = $(this).data("id");
        $("#editCourseFormError").addClass("d-none").text("");
        $("#editCourseForm .is-invalid").removeClass("is-invalid");

        $.when(loadOptions(), $.get(`/api/admin/courses/${id}`))
            .done(function (_, courseRes) {
                const c = courseRes[0];
                $("#editCourseId").val(c.id);
                $("#editCourseTitle").val(c.title || "");
                $("#editCourseCode").val(c.courseCode || "");
                $("#editCourseCategory").val(c.category || "");
                $("#editCourseDurationWeeks").val(c.durationWeeks || 12);
                $("#editCourseDurationHours").val(c.durationHours || 12);
                $("#editCourseTeacher").val(c.teacherId || "");
                $("#editCourseDescription").val(c.description || "");
                $("#editCourseIsPublished").prop("checked", !!c.isPublished);
                editCourseModal.show();
            })
            .fail(function () {
                showCourseAlert("Failed to load course details.", "danger");
            });
    });

    $("#editCourseForm").on("submit", function (e) {
        e.preventDefault();
        $("#editCourseFormError").addClass("d-none").text("");

        const id = $("#editCourseId").val();
        const title = ($("#editCourseTitle").val() || "").trim();
        const courseCode = ($("#editCourseCode").val() || "").trim() || null;
        const category = ($("#editCourseCategory").val() || "").trim();
        const durationWeeks = parseInt($("#editCourseDurationWeeks").val(), 10) || 12;
        const durationHours = parseInt($("#editCourseDurationHours").val(), 10);
        const description = ($("#editCourseDescription").val() || "").trim();
        const teacherVal = $("#editCourseTeacher").val();

        let valid = true;
        if (!title) { $("#editCourseTitle").addClass("is-invalid"); $("#editCourseTitleError").text("Course Title is required."); valid = false; }
        else { $("#editCourseTitle").removeClass("is-invalid"); }

        if (!category) { $("#editCourseCategory").addClass("is-invalid"); $("#editCourseCategoryError").text("Category is required."); valid = false; }
        else { $("#editCourseCategory").removeClass("is-invalid"); }

        if (!durationHours || durationHours < 1) { $("#editCourseDurationHours").addClass("is-invalid"); $("#editCourseDurationHoursError").text("Duration must be at least 1 hour."); valid = false; }
        else { $("#editCourseDurationHours").removeClass("is-invalid"); }

        if (!description) { $("#editCourseDescription").addClass("is-invalid"); $("#editCourseDescriptionError").text("Description is required."); valid = false; }
        else { $("#editCourseDescription").removeClass("is-invalid"); }

        if (!valid) return;

        $.ajax({
            url: `/api/admin/courses/${id}`,
            method: "PUT",
            contentType: "application/json",
            data: JSON.stringify({
                title,
                courseCode,
                category,
                durationWeeks,
                durationHours,
                description,
                teacherId: teacherVal ? parseInt(teacherVal, 10) : null,
                isPublished: $("#editCourseIsPublished").is(":checked")
            }),
            success: function (updated) {
                editCourseModal.hide();
                showCourseAlert(`Course '${updated.title}' updated successfully.`, "success");
                loadCourses();
            },
            error: function (xhr) {
                $("#editCourseFormError").removeClass("d-none").text(xhr.responseJSON?.message || "Failed to update course.");
            }
        });
    });

    // --- Manage Course Modal (Row-wise Teacher, Multi-Batch, Searchable Students Workspace) ---
    function getAvailableBatches() {
        const masterBatches = (window.AdminMasterData && window.AdminMasterData.getBatches()) || [];
        return masterBatches.map(mb => ({
            courseBatchId: null,
            masterBatchId: mb.id,
            name: mb.name,
            code: mb.code
        }));
    }

    function buildTeacherOptionsHtml(selectedTeacherId) {
        const opts = teacherOptions.map(t =>
            `<option value="${t.id}" ${String(t.id) === String(selectedTeacherId) ? "selected" : ""}>${escapeHtml(t.fullName)}</option>`
        ).join("");
        return `<option value="">-- Select Teacher --</option>${opts}`;
    }

    function buildBatchDropdownMenuHtml(selectedCodes) {
        const selectedSet = new Set((selectedCodes || []).map(String));
        const batches = getAvailableBatches();
        if (!batches.length) {
            return '<div class="text-muted small p-1">No batches found.</div>';
        }
        return batches.map((b, idx) => `
            <div class="form-check py-1">
                <input class="form-check-input row-batch-cb" type="checkbox" value="${escapeHtml(b.code)}" data-master-batch-id="${b.masterBatchId || ""}" data-name="${escapeHtml(b.name)}" data-cb-id="${b.courseBatchId || ""}" id="rb_${Date.now()}_${idx}" ${selectedSet.has(b.code) ? "checked" : ""} />
                <label class="form-check-label small w-100" for="rb_${Date.now()}_${idx}">${escapeHtml(b.name)} (${escapeHtml(b.code)})</label>
            </div>`).join("");
    }

    function buildSectionDropdownMenuHtml(selectedSections, selectedBatchCodes) {
        const selectedSet = new Set((selectedSections || []).map(String));
        const allMasterBatches = (window.AdminMasterData && window.AdminMasterData.getBatches && window.AdminMasterData.getBatches()) || [];
        const allMasterSections = (window.AdminMasterData && window.AdminMasterData.getSections && window.AdminMasterData.getSections()) || [];

        const batchCodesSet = new Set((selectedBatchCodes || []).map(c => String(c).toLowerCase()));
        if (!batchCodesSet.size) {
            return '<div class="text-muted small p-1">Select a batch first...</div>';
        }

        const allowedNames = new Set();
        allMasterBatches.forEach(mb => {
            if (batchCodesSet.has((mb.code || "").toLowerCase())) {
                (mb.sections || []).forEach(sec => allowedNames.add(String(sec)));
            }
        });

        const sections = allMasterSections.filter(s => allowedNames.has(String(s.name)));
        const fallbackSections = [...allowedNames].filter(n => !sections.some(s => s.name === n)).map(n => ({ id: "", name: n }));
        const finalSections = sections.concat(fallbackSections);

        if (!finalSections.length) {
            return '<div class="text-muted small p-1">No sections under selected batch.</div>';
        }

        return finalSections.map((s, idx) => `
            <div class="form-check py-1">
                <input class="form-check-input row-section-cb" type="checkbox" value="${escapeHtml(s.name)}" data-sec-id="${s.id || ""}" id="rsec_${Date.now()}_${idx}" ${selectedSet.has(s.name) ? "checked" : ""} />
                <label class="form-check-label small w-100" for="rsec_${Date.now()}_${idx}">Section ${escapeHtml(s.name)}</label>
            </div>`).join("");
    }

    function buildStudentDropdownMenuHtml(selectedStudentIds, customStudentsList) {
        const list = customStudentsList || studentOptions;
        const selectedSet = new Set((selectedStudentIds || []).map(String));
        const items = list.map((s, idx) => {
            const isHidden = idx >= 30 && !selectedSet.has(String(s.id)) ? "d-none" : "";
            return `
            <div class="form-check py-1 row-student-item ${isHidden}" data-idx="${idx}" data-search="${escapeHtml((s.studentId + " " + s.fullName).toLowerCase())}">
                <input class="form-check-input row-student-cb" type="checkbox" value="${s.id}" data-batch="${escapeHtml(s.batch || "")}" data-section="${escapeHtml(s.section || "")}" id="rs_${Date.now()}_${idx}" ${selectedSet.has(String(s.id)) ? "checked" : ""} />
                <label class="form-check-label small w-100" for="rs_${Date.now()}_${idx}">${escapeHtml(s.studentId)} - ${escapeHtml(s.fullName)}</label>
            </div>`;
        }).join("");
        const capNote = list.length > 30
            ? `<div class="text-muted small pt-1 row-student-cap-note">Showing 30 of ${list.length} — search above for more.</div>`
            : "";
        return `
            <input type="search" class="ui-input text-xs py-1.5 w-full mb-2 row-student-search" placeholder="Search student ID or name..." />
            <div class="row-student-list">${items || '<div class="text-muted small">No students found.</div>'}</div>${capNote}`;
    }

    function refreshRowStudentsFromBackend($row) {
        const batches = [];
        $row.find(".row-batch-cb:checked").each(function () { batches.push($(this).val()); });
        const sections = [];
        $row.find(".row-section-cb:checked").each(function () { sections.push($(this).val()); });

        const keptStudentIds = [];
        $row.find(".row-student-cb:checked").each(function () { keptStudentIds.push($(this).val()); });

        $.get("/api/admin/batches/students", {
            batches: batches.join(","),
            sections: sections.join(",")
        }).done(function (students) {
            const $menu = $row.find("#manageStudentMenu");
            $menu.html(buildStudentDropdownMenuHtml(keptStudentIds, students || []));
            const count = $menu.find(".row-student-cb:checked").length;
            $row.find(".row-student-label").text(count ? `${count} student(s)` : "Select Students...");
        });
    }

    function autoGenerateBatchNameAndCode() {
        if ($("#manageEditCourseBatchId").val()) return;

        const $row = $(".manage-assignment-row").first();
        if (!$row.length) return;

        const batches = [];
        $row.find(".row-batch-cb:checked").each(function () { batches.push($(this).val()); });
        const sections = [];
        $row.find(".row-section-cb:checked").each(function () { sections.push($(this).val()); });

        const teacherVal = $row.find(".row-teacher-select").val();
        const teacherRaw = teacherVal ? $.trim($row.find(".row-teacher-select option:selected").text()).split("(")[0].trim() : "";
        const teacherShort = teacherRaw ? teacherRaw.split(/\s+/)[0] : "";
        const teacherCode = teacherRaw ? teacherRaw.replace(/[^a-zA-Z0-9]/g, "").substring(0, 3).toUpperCase() : "";

        const nameParts = [
            currentManageCourseCode,
            batches.join("+"),
            sections.join("+"),
            teacherShort
        ].filter(Boolean);

        const codeParts = [
            currentManageCourseCode ? currentManageCourseCode.replace(/[^a-zA-Z0-9]/g, "").toUpperCase() : "",
            batches.map(b => b.replace(/[^a-zA-Z0-9]/g, "").toUpperCase()).join(""),
            sections.map(s => s.replace(/[^a-zA-Z0-9]/g, "").toUpperCase()).join(""),
            teacherCode
        ].filter(Boolean);

        if (!batchNameManuallyEdited) {
            $("#manageBatchNameInput").val(nameParts.join(" - "));
        }
        if (!batchCodeManuallyEdited) {
            $("#manageBatchCodeInput").val(codeParts.join("-"));
        }
    }

    $("#manageBatchStartDate").on("change", function () {
        const val = $(this).val();
        if (!val) return;
        const d = new Date(val + "T00:00:00");
        if (isNaN(d.getTime())) return;
        d.setDate(d.getDate() + (currentManageCourseWeeks * 7));
        const yyyy = d.getFullYear();
        const mm = String(d.getMonth() + 1).padStart(2, "0");
        const dd = String(d.getDate()).padStart(2, "0");
        $("#manageBatchEndDate").val(`${yyyy}-${mm}-${dd}`);
    });

    $("#manageBatchNameInput").on("input", function () {
        batchNameManuallyEdited = $(this).val().trim().length > 0;
    });
    $("#manageBatchCodeInput").on("input", function () {
        batchCodeManuallyEdited = $(this).val().trim().length > 0;
    });

    $(document).on("change", ".row-teacher-select", autoGenerateBatchNameAndCode);

    function createAssignmentRowHtml(batchCodes, teacherId, studentIds, firstCourseBatchId, selectedSections) {
        const batchLabel = (batchCodes && batchCodes.length) ? batchCodes.join(", ") : "Select Batch(es)...";
        const secLabel = (selectedSections && selectedSections.length) ? selectedSections.join(", ") : "Select Section(s)...";
        const stuLabel = (studentIds && studentIds.length) ? `${studentIds.length} student(s)` : "Select Students...";
        return `
            <tr class="manage-assignment-row">
                <td>
                    <select class="form-select form-select-sm row-teacher-select">
                        ${buildTeacherOptionsHtml(teacherId)}
                    </select>
                </td>
                <td>
                    <div class="relative">
                        <button class="ui-input text-xs py-1.5 flex items-center justify-between text-left cursor-pointer" type="button" data-ui-dropdown="manageBatchMenu">
                            <span class="row-batch-label truncate">${escapeHtml(batchLabel)}</span>
                        </button>
                        <div id="manageBatchMenu" data-ui-dropdown-menu class="hidden absolute left-0 mt-1 p-2 bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-700 rounded-xl shadow-xl z-50" style="min-width: 220px; max-height: 220px; overflow-y: auto;">
                            ${buildBatchDropdownMenuHtml(batchCodes)}
                        </div>
                    </div>
                </td>
                <td>
                    <div class="relative">
                        <button class="ui-input text-xs py-1.5 flex items-center justify-between text-left cursor-pointer" type="button" data-ui-dropdown="manageSectionMenu">
                            <span class="row-section-label truncate">${escapeHtml(secLabel)}</span>
                        </button>
                        <div id="manageSectionMenu" data-ui-dropdown-menu class="hidden absolute left-0 mt-1 p-2 bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-700 rounded-xl shadow-xl z-50" style="min-width: 160px; max-height: 220px; overflow-y: auto;">
                            ${buildSectionDropdownMenuHtml(selectedSections, batchCodes)}
                        </div>
                    </div>
                </td>
                <td>
                    <div class="relative">
                        <button class="ui-input text-xs py-1.5 flex items-center justify-between text-left cursor-pointer" type="button" data-ui-dropdown="manageStudentMenu">
                            <span class="row-student-label truncate">${escapeHtml(stuLabel)}</span>
                        </button>
                        <div id="manageStudentMenu" data-ui-dropdown-menu class="hidden absolute right-0 mt-1 p-2 bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-700 rounded-xl shadow-xl z-50" style="min-width: 260px; max-height: 260px; overflow-y: auto;">
                            ${buildStudentDropdownMenuHtml(studentIds)}
                        </div>
                    </div>
                </td>
            </tr>`;
    }

    function renderManageBatchesTable() {
        $("#manageRunningBatchesCount").text(`${currentCourseBatches.length} running`);
        const $tbody = $("#manageBatchesTableBody");
        if (!currentCourseBatches.length) {
            $tbody.html('<tr><td colspan="7" class="text-center py-3 text-muted small">No batches created for this course yet.</td></tr>');
            return;
        }
        const editIcon = `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7"/><path d="M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z"/></svg>`;
        const deleteIcon = `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>`;
        const totalBatches = currentCourseBatches.length;
        const visibleBatches = currentCourseBatches.slice(0, 30);
        const rows = visibleBatches.map(b => {
            const tNames = (b.teachers || []).map(t => escapeHtml(t.fullName)).join(", ") || "TBA";
            return `
                <tr>
                    <td class="fw-semibold">${escapeHtml(b.batchName)}</td>
                    <td><span class="badge bg-light text-dark border">${escapeHtml(b.batchCode)}</span></td>
                    <td class="small text-muted">${escapeHtml(b.schedule || "-")}</td>
                    <td class="small text-muted">${escapeHtml(b.startDate)} to ${escapeHtml(b.endDate)}</td>
                    <td class="small">${tNames}</td>
                    <td class="text-center"><span class="ui-badge ui-badge-slate">${b.enrolledCount || 0}</span></td>
                    <td class="text-end text-nowrap">
                        <button type="button" class="dir-action-btn dir-action-edit btn-edit-course-batch me-1" data-batch-id="${b.id}" title="Edit Batch" aria-label="Edit Batch">${editIcon}</button>
                        <button type="button" class="dir-action-btn text-rose-600 hover:bg-rose-50 btn-delete-course-batch me-1" data-batch-id="${b.id}" title="Delete Batch" aria-label="Delete Batch">${deleteIcon}</button>
                        <a href="/Workspace/Course/${currentManageCourseId}?batchId=${b.id}" class="ui-btn ui-btn-outline ui-btn-xs">Workspace</a>
                    </td>
                </tr>`;
        });
        const capRow = totalBatches > 30
            ? `<tr><td colspan="7" class="text-center py-2 text-xs text-slate-500 bg-slate-50 dark:bg-slate-800/50">Showing 30 of ${totalBatches} batches.</td></tr>`
            : "";

        $tbody.html(rows.join("") + capRow);
    }

    function renderManageAssignmentRows() {
        $("#manageAssignmentRowsBody").html(createAssignmentRowHtml([], "", [], null, []));
    }

    function loadManageCourseData(courseId) {
        return $.get(`/api/admin/batches?courseId=${courseId}`).done(function (batches) {
            currentCourseBatches = batches || [];
            renderManageBatchesTable();
            renderManageAssignmentRows();
        });
    }

    $(document).on("click", ".btn-manage-course", function () {
        const id = $(this).data("id");
        const course = coursesCache.find(c => c.id === id);
        if (!course) return;

        currentManageCourseId = course.id;
        currentManageCourseCode = course.courseCode || "";
        currentManageCourseWeeks = course.durationWeeks || 12;
        batchNameManuallyEdited = false;
        batchCodeManuallyEdited = false;

        $.get("/api/admin/master-data/semesters").done(function (semesters) {
            const $sem = $("#manageSemesterSelect");
            $sem.find("option:not(:first)").remove();
            (semesters || []).forEach(s => {
                $sem.append(`<option value="${s.id}">${escapeHtml(s.name)}</option>`);
            });
        });
        $("#manageCourseId").val(course.id);
        $("#manageCourseTitle").text(course.title);
        $("#manageCourseWorkspaceLink").attr("href", `/Workspace/Course/${course.id}`);
        $("#manageCourseAlert").empty();

        const today = new Date().toISOString().split("T")[0];
        $("#manageBatchStartDate").val(today);
        $("#manageBatchEndDate").val(today);

        loadOptions().done(function () {
            loadManageCourseData(course.id).done(function () {
                manageCourseModal.show();
            });
        });
    });

    $("#addManageRowBtn").on("click", function () {
        const $tbody = $("#manageAssignmentRowsBody");
        if ($tbody.find(".manage-assignment-row").length === 0) {
            $tbody.empty();
        }
        $tbody.append(createAssignmentRowHtml([], "", [], null));
    });

    $(document).on("change", ".row-batch-cb", function () {
        const $row = $(this).closest("tr");
        const selected = [];
        $row.find(".row-batch-cb:checked").each(function () { selected.push($(this).val()); });
        $row.find(".row-batch-label").text(selected.length ? selected.join(", ") : "Select Batch(es)...");

        const prevSections = [];
        $row.find(".row-section-cb:checked").each(function () { prevSections.push($(this).val()); });
        $row.find("#manageSectionMenu").html(buildSectionDropdownMenuHtml(prevSections, selected));
        const keptSections = [];
        $row.find(".row-section-cb:checked").each(function () { keptSections.push($(this).val()); });
        $row.find(".row-section-label").text(keptSections.length ? keptSections.join(", ") : "Select Section(s)...");

        if ($("#manageEditCourseBatchId").val() && !$(this).is(":checked")) {
            const code = ($(this).val() || "").toLowerCase();
            const name = (($(this).data("name") || "") + "").toLowerCase();
            $row.find(".row-student-cb:checked").each(function () {
                const sb = (($(this).data("batch") || "") + "").toLowerCase();
                if (sb && (sb === code || sb === name || name.includes(sb))) {
                    $(this).prop("checked", false);
                }
            });
            const count = $row.find(".row-student-cb:checked").length;
            $row.find(".row-student-label").text(count ? `${count} student(s)` : "Select Students...");
        }
        refreshRowStudentsFromBackend($row);
        autoGenerateBatchNameAndCode();
    });

    $(document).on("change", ".row-student-cb", function () {
        const $row = $(this).closest("tr");
        const count = $row.find(".row-student-cb:checked").length;
        $row.find(".row-student-label").text(count ? `${count} student(s)` : "Select Students...");
    });

    $(document).on("change", ".row-section-cb", function () {
        const $row = $(this).closest("tr");
        const selected = [];
        $row.find(".row-section-cb:checked").each(function () { selected.push($(this).val()); });
        $row.find(".row-section-label").text(selected.length ? selected.join(", ") : "Select Section(s)...");

        if ($("#manageEditCourseBatchId").val() && !$(this).is(":checked")) {
            const sec = ($(this).val() || "").toLowerCase();
            $row.find(".row-student-cb:checked").each(function () {
                const ss = (($(this).data("section") || "") + "").toLowerCase();
                if (ss && ss === sec) {
                    $(this).prop("checked", false);
                }
            });
            const count = $row.find(".row-student-cb:checked").length;
            $row.find(".row-student-label").text(count ? `${count} student(s)` : "Select Students...");
        }
        refreshRowStudentsFromBackend($row);
        autoGenerateBatchNameAndCode();
    });

    $(document).on("input", ".row-student-search", function () {
        const term = ($(this).val() || "").trim().toLowerCase();
        let shown = 0;
        $(this).closest("[data-ui-dropdown-menu]").find(".row-student-item").each(function () {
            const text = $(this).data("search") || "";
            const isChecked = $(this).find(".row-student-cb").is(":checked");
            if (!term) {
                const idx = parseInt($(this).data("idx"), 10);
                $(this).toggleClass("d-none", idx >= 30 && !isChecked);
            } else {
                const match = text.includes(term);
                const shouldShow = match && shown < 30;
                if (shouldShow) shown++;
                $(this).toggleClass("d-none", !shouldShow && !isChecked);
            }
        });
    });

    $(document).on("click", ".btn-remove-manage-row", function () {
        $(this).closest("tr").remove();
    });

    $(document).on("click", ".btn-save-manage-row", function () {
        const $row = $(this).closest("tr");
        const teacherId = $row.find(".row-teacher-select").val();
        const selectedBatches = [];
        $row.find(".row-batch-cb:checked").each(function () {
            selectedBatches.push({
                code: $(this).val(),
                name: $(this).data("name"),
                courseBatchId: $(this).data("cb-id")
            });
        });
        const studentIds = [];
        $row.find(".row-student-cb:checked").each(function () {
            studentIds.push(parseInt($(this).val(), 10));
        });

        if (!selectedBatches.length) {
            showManageAlert("Please select at least one Batch before saving.", "warning");
            return;
        }

        const teacherIds = teacherId ? [parseInt(teacherId, 10)] : [];
        const today = new Date().toISOString().split("T")[0];

        const requests = selectedBatches.map(b => {
            if (b.courseBatchId) {
                return $.when(
                    $.ajax({ url: `/api/admin/batches/${b.courseBatchId}/teachers`, method: "PUT", contentType: "application/json", data: JSON.stringify({ teacherIds }) }),
                    $.ajax({ url: `/api/admin/batches/${b.courseBatchId}/students`, method: "POST", contentType: "application/json", data: JSON.stringify({ studentIds, batch: null, section: null }) })
                );
            }
            return $.ajax({
                url: "/api/admin/batches",
                method: "POST",
                contentType: "application/json",
                data: JSON.stringify({
                    courseId: currentManageCourseId,
                    semesterId: $("#manageSemesterSelect").val() ? Number($("#manageSemesterSelect").val()) : null,
                    batchName: b.name,
                    batchCode: b.code,
                    schedule: null,
                    startDate: today,
                    endDate: today,
                    status: 1,
                    teacherIds
                })
            }).then(created => {
                if (studentIds.length && created && created.id) {
                    return $.ajax({
                        url: `/api/admin/batches/${created.id}/students`,
                        method: "POST",
                        contentType: "application/json",
                        data: JSON.stringify({ studentIds, batch: null, section: null })
                    });
                }
            });
        });

        $.when.apply($, requests)
            .done(function () {
                showManageAlert("Teacher, batch(es), and student assignments saved.", "success");
                loadManageCourseData(currentManageCourseId);
                loadCourses();
            })
            .fail(function (xhr) {
                showManageAlert(xhr?.responseJSON?.message || "Failed to save row assignments.", "danger");
            });
    });

    function computeSmartStudentIds() {
        const $row = $("#manageAssignmentRowsBody .manage-assignment-row").first();
        const selectedBatches = [];
        $row.find(".row-batch-cb:checked").each(function () {
            selectedBatches.push({
                code: ($(this).val() || "").toLowerCase(),
                name: (($(this).data("name") || "") + "").toLowerCase()
            });
        });
        const selectedSections = [];
        $row.find(".row-section-cb:checked").each(function () {
            selectedSections.push(($(this).val() || "").toLowerCase());
        });
        const extraStudentIds = [];
        $row.find(".row-student-cb:checked").each(function () {
            extraStudentIds.push(parseInt($(this).val(), 10));
        });

        const matchedIds = new Set(extraStudentIds);
        if (selectedBatches.length > 0) {
            studentOptions.forEach(s => {
                const sBatch = (s.batch || "").toLowerCase();
                const sDept = (s.department || "").toLowerCase();
                const sSec = (s.section || "").toLowerCase();
                const batchMatches = selectedBatches.some(b =>
                    (sBatch && (sBatch === b.code || sBatch === b.name || b.name.includes(sBatch))) ||
                    (sDept && (sDept.includes(b.code) || sDept.includes(b.name)))
                );
                if (!batchMatches) return;
                if (selectedSections.length === 0 || selectedSections.includes(sSec)) {
                    matchedIds.add(s.id);
                }
            });
        }
        return Array.from(matchedIds);
    }

    function resetManageBatchForm() {
        $("#manageEditCourseBatchId").val("");
        $("#manageSemesterSelect").val("");
        $("#manageCreateBatchForm")[0].reset();
        const today = new Date().toISOString().split("T")[0];
        $("#manageBatchStartDate").val(today);
        $("#manageBatchEndDate").val(today);
        $("#manageCreateBatchSubmitBtn").text("+ Create Batch");
        $("#manageCancelEditBatchBtn").addClass("d-none");
        renderManageAssignmentRows();
    }

    $(document).on("click", ".btn-edit-course-batch", function () {
        const bId = $(this).data("batch-id");
        const b = currentCourseBatches.find(x => x.id === bId);
        if (!b) return;
        $("#manageEditCourseBatchId").val(b.id);
        $("#manageSemesterSelect").val(b.semesterId ? String(b.semesterId) : "");
        $("#manageBatchNameInput").val(b.batchName);
        $("#manageBatchCodeInput").val(b.batchCode);
        $("#manageBatchScheduleInput").val(b.schedule || "");
        $("#manageBatchStartDate").val(b.startDate);
        $("#manageBatchEndDate").val(b.endDate);
        $("#manageCreateBatchSubmitBtn").text("Update Batch");
        $("#manageCancelEditBatchBtn").removeClass("d-none");

        const firstTeacherId = (b.teachers && b.teachers.length) ? b.teachers[0].id : "";
        const masterBatches = (window.AdminMasterData && window.AdminMasterData.getBatches()) || [];
        const matchedMb = masterBatches.find(mb => mb.id === b.masterBatchId || mb.code === b.batchCode);
        const batchCodes = matchedMb ? [matchedMb.code] : [];
        const sectionNames = b.sectionNames || [];
        $("#manageAssignmentRowsBody").html(createAssignmentRowHtml(batchCodes, firstTeacherId, b.studentIds || [], b.id, sectionNames));
    });

    $("#manageCancelEditBatchBtn").on("click", resetManageBatchForm);

    $(document).on("click", ".btn-delete-course-batch", function () {
        const bId = $(this).data("batch-id");
        $.ajax({
            url: `/api/admin/batches/${bId}`,
            method: "DELETE",
            success: function (res) {
                showManageAlert(res.message || "Batch deleted.", "info");
                loadManageCourseData(currentManageCourseId);
                loadCourses();
            },
            error: function (xhr) {
                showManageAlert(xhr.responseJSON?.message || "Failed to delete batch.", "danger");
            }
        });
    });

    $("#manageCreateBatchForm").on("submit", function (e) {
        e.preventDefault();
        if (!currentManageCourseId) return;

        const editBatchId = $("#manageEditCourseBatchId").val();
        const $row = $("#manageAssignmentRowsBody .manage-assignment-row").first();
        const teacherVal = $row.find(".row-teacher-select").val();
        const teacherIds = teacherVal ? [parseInt(teacherVal, 10)] : [];
        const studentIds = computeSmartStudentIds();

        const firstBatchCb = $row.find(".row-batch-cb:checked").first();
        const masterBatchId = firstBatchCb.length && firstBatchCb.data("master-batch-id")
            ? parseInt(firstBatchCb.data("master-batch-id"), 10)
            : null;
        const masterSectionIds = [];
        $row.find(".row-section-cb:checked").each(function () {
            const sid = parseInt($(this).data("sec-id"), 10);
            if (!isNaN(sid)) masterSectionIds.push(sid);
        });

        if (editBatchId) {
            $.when(
                $.ajax({
                    url: `/api/admin/batches/${editBatchId}`,
                    method: "PUT",
                    contentType: "application/json",
                    data: JSON.stringify({
                        courseId: currentManageCourseId,
                        semesterId: $("#manageSemesterSelect").val() ? Number($("#manageSemesterSelect").val()) : null,
                        batchName: $("#manageBatchNameInput").val(),
                        batchCode: $("#manageBatchCodeInput").val(),
                        schedule: $("#manageBatchScheduleInput").val() || null,
                        startDate: $("#manageBatchStartDate").val(),
                        endDate: $("#manageBatchEndDate").val(),
                        status: 1
                    })
                }),
                $.ajax({ url: `/api/admin/batches/${editBatchId}/teachers`, method: "PUT", contentType: "application/json", data: JSON.stringify({ teacherIds }) }),
                $.ajax({ url: `/api/admin/batches/${editBatchId}/students`, method: "POST", contentType: "application/json", data: JSON.stringify({ studentIds, batch: null, section: null }) }),
                $.ajax({ url: `/api/admin/batches/${editBatchId}/master-refs`, method: "PUT", contentType: "application/json", data: JSON.stringify({ masterBatchId, masterSectionIds }) })
            ).done(function () {
                resetManageBatchForm();
                loadManageCourseData(currentManageCourseId);
                loadCourses();
                showManageAlert(`Batch updated with ${studentIds.length} student(s) in database.`, "success");
            }).fail(function (xhr) {
                showManageAlert(xhr?.responseJSON?.message || "Failed to update batch.", "danger");
            });
            return;
        }

        $.ajax({
            url: "/api/admin/batches",
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({
                courseId: currentManageCourseId,
                batchName: $("#manageBatchNameInput").val(),
                batchCode: $("#manageBatchCodeInput").val(),
                schedule: $("#manageBatchScheduleInput").val() || null,
                startDate: $("#manageBatchStartDate").val(),
                endDate: $("#manageBatchEndDate").val(),
                status: 1,
                teacherIds,
                masterBatchId,
                masterSectionIds
            }),
            success: function (created) {
                const enrollReq = (studentIds.length && created && created.id)
                    ? $.ajax({
                        url: `/api/admin/batches/${created.id}/students`,
                        method: "POST",
                        contentType: "application/json",
                        data: JSON.stringify({ studentIds, batch: null, section: null })
                    })
                    : $.Deferred().resolve();

                enrollReq.done(function () {
                    resetManageBatchForm();
                    loadManageCourseData(currentManageCourseId);
                    loadCourses();
                    showManageAlert(`Batch created and ${studentIds.length} student(s) enrolled in database.`, "success");
                });
            },
            error: xhr => showManageAlert(xhr.responseJSON?.message || "Failed to create batch.", "danger")
        });
    });

    $(document).on("click", ".btn-delete-course", function () {
        const id = $(this).data("id");
        const title = $(this).data("title") || "this course";
        if (!confirm(`Are you sure you want to delete "${title}"?`)) {
            return;
        }

        $.ajax({
            url: `/api/admin/courses/${id}`,
            method: "DELETE",
            success: function (res) {
                showCourseAlert(res?.message || "Course deleted successfully.", "success");
                loadCourses();
            },
            error: function (xhr) {
                showCourseAlert(xhr.responseJSON?.message || "Failed to delete course.", "danger");
            }
        });
    });

    $("#refreshCoursesBtn").on("click", loadCourses);

    loadOptions();
    loadCourses();
});
