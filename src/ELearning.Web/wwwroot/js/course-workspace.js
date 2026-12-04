$(function () {
    const $root = $("#workspaceRoot");
    const courseId = $root.data("course-id");
    const canManage = $root.data("can-manage") === true || $root.data("can-manage") === "true";
    const isStudent = $root.data("is-student") === true || $root.data("is-student") === "true";

    let workspaceData = null;
    let quizTimerInterval = null;
    const openWeekIds = new Set();

    const activityModal = new UIModal(document.getElementById("activityDetailModal"));
    const editWeekModal = canManage ? new UIModal(document.getElementById("editWeekModal")) : null;
    const addTopicModal = canManage ? new UIModal(document.getElementById("addTopicModal")) : null;
    const addMaterialModal = canManage ? new UIModal(document.getElementById("addMaterialModal")) : null;
    const createActivityModal = canManage ? new UIModal(document.getElementById("createActivityModal")) : null;
    const submissionsModal = canManage ? new UIModal(document.getElementById("submissionsModal")) : null;

    function esc(t) { return $("<div>").text(t ?? "").html(); }

    function showToast(title, message, isError) {
        $("#adminToastContainer").html(`
            <div class="admin-toast-card ${isError ? "" : "toast-success"}" role="alert">
                <div class="fw-bold ${isError ? "text-danger" : "text-success"}">${isError ? "&#9888;" : "&#10003;"}</div>
                <div class="flex-grow-1"><div class="fw-bold small">${esc(title)}</div><div class="small text-muted">${esc(message)}</div></div>
                <button type="button" class="btn-close btn-sm" onclick="$('#adminToastContainer').empty()"></button>
            </div>`);
        setTimeout(() => $("#adminToastContainer").empty(), 4500);
    }

    $("[data-ws-tab]").on("click", function () {
        const tab = $(this).data("ws-tab");
        $(".admin-nav-link[data-ws-tab]").removeClass("active");
        $(`.admin-nav-link[data-ws-tab='${tab}']`).addClass("active");
        if (tab === "general") {
            $("#wsWeeksTab").addClass("d-none");
            $("#wsGeneralTab").removeClass("d-none");
        } else {
            $("#wsGeneralTab").addClass("d-none");
            $("#wsWeeksTab").removeClass("d-none");
        }
    });

    function loadWorkspace() {
        $.get(`/api/workspace/courses/${courseId}`).done(function (data) {
            workspaceData = data;
            const g = data.general;
            $("#wsCourseTitle").text(`${g.title} (${g.courseCode})`);
            $("#wsCourseSubtitle").text(`${g.category} • ${g.durationWeeks} Weeks • ${g.status}`);

            renderGeneral(g);
            renderWeeks(data.weeks);

            if (canManage) {
                const batchOpts = (g.batches || []).map(b => `<option value="${b.id}">${esc(b.batchName)} (${esc(b.batchCode)})</option>`).join("");
                $("#actBatchId").html(`<option value="">All Batches</option>${batchOpts}`);
            }
        }).fail(() => showToast("Error", "Unable to load course workspace.", true));
    }

    function renderGeneral(g) {
        const img = g.imagePath
            ? `<img src="${esc(g.imagePath)}" class="rounded object-fit-cover border" style="width:140px;height:96px;" alt="Course" />`
            : "";

        $("#wsGeneralCourseCard").html(`
            <div class="col-12">
                <div class="user-table-card p-4 d-flex flex-wrap gap-3 align-items-center">
                    ${img}
                    <div class="flex-grow-1">
                        <div class="d-flex flex-wrap gap-2 mb-1">
                            <span class="badge bg-primary-subtle text-primary">${esc(g.courseCode)}</span>
                            <span class="badge bg-secondary-subtle text-secondary">${esc(g.category)}</span>
                            <span class="badge bg-info-subtle text-info-emphasis">${g.durationWeeks} Weeks</span>
                        </div>
                        <h2 class="h5 fw-bold mb-1">${esc(g.title)}</h2>
                        <p class="text-muted small mb-0">${esc(g.description)}</p>
                    </div>
                </div>
            </div>`);

        const tHtml = (g.teachers || []).length
            ? g.teachers.map(t => {
                const quals = (t.qualifications || []).map(q => `<li>${esc(q.degreeName)} — ${esc(q.institutionName)} (${q.passingYear || "-"})</li>`).join("");
                const photo = t.imagePath
                    ? `<img src="${esc(t.imagePath)}" class="rounded-circle object-fit-cover border" style="width:52px;height:52px;" />`
                    : `<span class="dir-avatar" style="width:52px;height:52px;background:#f3e8ff;color:#7e22ce;">${esc((t.fullName || "T").substring(0, 2).toUpperCase())}</span>`;
                return `
                    <div class="col-md-6">
                        <div class="user-table-card p-3 h-100">
                            <div class="d-flex align-items-center gap-3 mb-2">
                                ${photo}
                                <div>
                                    <div class="fw-bold">${esc(t.fullName)}</div>
                                    <div class="small text-muted">${esc(t.email)} &bull; ${esc(t.phoneNumber || "-")}</div>
                                </div>
                            </div>
                            <div class="small text-muted mb-1"><strong>Specialization:</strong> ${esc(t.specialization || "-")}</div>
                            <div class="small text-muted mb-1"><strong>Experience:</strong> ${esc(t.professionalExperience || "-")}</div>
                            <div class="small text-muted mb-1"><strong>Location:</strong> ${esc(t.address || "-")} ${t.country ? `(${esc(t.country)})` : ""}</div>
                            ${quals ? `<div class="small mt-2"><strong>Qualifications:</strong><ul class="mb-0 ps-3">${quals}</ul></div>` : ""}
                        </div>
                    </div>`;
            }).join("")
            : '<div class="col-12 text-muted small">No teachers assigned yet.</div>';
        $("#wsGeneralTeachers").html(tHtml);

        const bHtml = (g.batches || []).length
            ? g.batches.map(b => {
                const tNames = (b.teachers || []).map(t => esc(t.fullName)).join(", ") || "TBA";
                return `
                    <div class="col-md-6">
                        <div class="user-table-card p-3 h-100">
                            <div class="d-flex justify-content-between align-items-center mb-1">
                                <strong>${esc(b.batchName)} (${esc(b.batchCode)})</strong>
                                <span class="badge bg-success-subtle text-success">${esc(b.status)}</span>
                            </div>
                            <div class="small text-muted mb-1"><strong>Teachers:</strong> ${tNames}</div>
                            <div class="small text-muted mb-1"><strong>Duration:</strong> ${b.startDate} to ${b.endDate}</div>
                            <div class="small text-muted mb-1"><strong>Schedule:</strong> ${esc(b.schedule || "-")}</div>
                            <div class="small text-muted"><strong>Enrolled Students:</strong> ${(b.enrolledStudents || []).length}</div>
                        </div>
                    </div>`;
            }).join("")
            : '<div class="col-12 text-muted small">No batches created yet.</div>';
        $("#wsGeneralBatches").html(bHtml);
    }

    function renderWeeks(weeks) {
        const html = weeks.map(w => {
            const topicsHtml = (w.topics || []).length
                ? w.topics.map(t => `
                    <li class="flex justify-between items-center gap-2 py-2 px-3 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 text-xs">
                        <span class="text-slate-700 dark:text-slate-200"><strong class="text-slate-900 dark:text-white">${t.order}. ${esc(t.title)}</strong> ${t.description ? `<span class="text-slate-500">— ${esc(t.description)}</span>` : ""}</span>
                        ${canManage ? `
                            <span class="flex items-center gap-2 shrink-0">
                                <button type="button" class="ui-btn ui-btn-outline ui-btn-xs btn-edit-topic" data-week-id="${w.id}" data-id="${t.id}" data-title="${esc(t.title)}" data-desc="${esc(t.description || "")}" data-order="${t.order}">Edit</button>
                                <button type="button" class="text-xs font-semibold text-rose-600 hover:text-rose-700 bg-transparent border-0 p-0 cursor-pointer btn-del-topic" data-id="${t.id}">Remove</button>
                            </span>` : ""}
                    </li>`).join("")
                : '<li class="text-slate-400 text-xs py-2">No topics added yet.</li>';

            const matsHtml = (w.materials || []).length
                ? w.materials.map(m => {
                    const href = m.filePath || m.externalUrl || "#";
                    return `
                        <div class="inline-flex items-center gap-2 px-3 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 text-xs">
                            <a href="${esc(href)}" target="_blank" class="font-semibold text-indigo-600 dark:text-indigo-400 hover:underline no-underline">${esc(m.title)} (${esc(m.materialType)})</a>
                            <button type="button" class="ui-btn ui-btn-outline ui-btn-xs btn-preview-mat" data-title="${esc(m.title)}" data-type="${esc(m.materialType)}" data-href="${esc(href)}" title="Preview"><svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z"/><circle cx="12" cy="12" r="3"/></svg></button>
                            ${canManage ? `
                                <button type="button" class="ui-btn ui-btn-outline ui-btn-xs btn-edit-mat" data-week-id="${w.id}" data-id="${m.id}" data-title="${esc(m.title)}" data-type="${esc(m.materialType)}" data-url="${esc(m.externalUrl || "")}" title="Edit"><svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M17 3a2.85 2.83 0 1 1 4 4L7.5 20.5 2 22l1.5-5.5Z"/><path d="m15 5 4 4"/></svg></button>
                                <button type="button" class="ui-btn ui-btn-outline ui-btn-xs text-rose-600 border-rose-200 hover:bg-rose-50 btn-del-mat" data-id="${m.id}" title="Delete"><svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18"/><path d="M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6"/><path d="M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2"/></svg></button>
                            ` : ""}
                        </div>`;
                }).join("")
                : '<span class="text-slate-400 text-xs">No learning materials yet.</span>';

            const actsHtml = (w.activities || []).length
                ? w.activities.map(a => {
                    const subBadge = a.mySubmission
                        ? `<span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-emerald-50 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300">${a.mySubmission.isEvaluated ? `Marks: ${a.mySubmission.obtainedMarks}/${a.maxMarks}` : "Submitted"}</span>`
                        : "";
                    const lockText = !a.isUnlocked ? `<span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-slate-100 text-slate-600">Opens ${new Date(a.startAtUtc).toLocaleString()}</span>` : "";
                    return `
                        <div class="flex flex-wrap justify-between items-center gap-3 p-3 rounded-xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900">
                            <div class="min-w-0 flex-1">
                                <div class="flex flex-wrap items-center gap-1.5">
                                    <span class="px-2 py-0.5 rounded-md text-[10px] font-bold bg-indigo-50 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">${esc(a.type)}</span>
                                    <strong class="text-xs font-bold text-slate-900 dark:text-white">${esc(a.title)}</strong> ${subBadge} ${lockText}
                                </div>
                                <div class="text-[11px] text-slate-500 dark:text-slate-400 mt-1">
                                    Start: ${new Date(a.startAtUtc).toLocaleString()} &bull; Deadline: ${new Date(a.submissionDeadlineUtc || a.endAtUtc).toLocaleString()} &bull; Max: ${a.maxMarks}
                                </div>
                            </div>
                            <div class="flex flex-wrap items-center gap-1.5 shrink-0">
                                <button type="button" class="ui-btn ui-btn-outline ui-btn-xs btn-open-activity" data-id="${a.id}" title="${isStudent ? "Open" : "Preview"}" ${!a.isUnlocked && isStudent ? "disabled" : ""}>
                                    ${isStudent ? "Open" : `<svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z"/><circle cx="12" cy="12" r="3"/></svg>`}
                                </button>
                                ${canManage ? `
                                    <button type="button" class="ui-btn ui-btn-outline ui-btn-xs btn-edit-act" data-week-id="${w.id}" data-id="${a.id}" title="Edit"><svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M17 3a2.85 2.83 0 1 1 4 4L7.5 20.5 2 22l1.5-5.5Z"/><path d="m15 5 4 4"/></svg></button>
                                    ${a.submissionsCount === 0 ? `<button type="button" class="ui-btn ui-btn-outline ui-btn-xs text-rose-600 border-rose-200 hover:bg-rose-50 btn-del-act" data-id="${a.id}" title="Delete"><svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18"/><path d="M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6"/><path d="M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2"/></svg></button>` : ""}
                                    <button type="button" class="ui-btn ui-btn-primary ui-btn-xs btn-view-subs" data-id="${a.id}">Submissions (${a.submissionsCount})</button>
                                ` : ""}
                            </div>
                        </div>`;
                }).join("")
                : '<div class="text-slate-400 text-xs py-2">No activities scheduled for this week.</div>';

            const isOpen = openWeekIds.has(w.id);
            const topicCount = (w.topics || []).length;
            const matCount = (w.materials || []).length;
            const actCount = (w.activities || []).length;

            return `
                <div class="ui-card overflow-hidden" data-week-card="${w.id}">
                    <div class="flex flex-wrap justify-between items-center gap-3 p-4 bg-slate-50 dark:bg-slate-800/60 hover:bg-slate-100 dark:hover:bg-slate-800 transition">
                        <button type="button"
                                class="flex-1 min-w-0 text-left flex items-start gap-3 bg-transparent border-0 p-0 cursor-pointer btn-toggle-week"
                                data-week-id="${w.id}"
                                aria-expanded="${isOpen}">
                            <span class="px-2.5 py-1 rounded-md bg-slate-900 dark:bg-slate-700 text-white text-xs font-bold shrink-0">Week ${String(w.weekNumber).padStart(2, "0")}</span>
                            <div class="min-w-0 flex-1">
                                <div class="flex flex-wrap items-center gap-2">
                                    <h3 class="text-sm font-bold text-slate-900 dark:text-white mb-0">${esc(w.title)}</h3>
                                    <span class="text-xs text-slate-500 dark:text-slate-400">${topicCount} Topics &bull; ${matCount} Materials &bull; ${actCount} Activities</span>
                                </div>
                                ${w.description ? `<div class="text-xs text-slate-500 dark:text-slate-400 mt-0.5">${esc(w.description)}</div>` : ""}
                                ${w.learningObjectives ? `<div class="text-xs text-blue-600 dark:text-blue-400 mt-1"><strong>Objectives:</strong> ${esc(w.learningObjectives)}</div>` : ""}
                            </div>
                        </button>
                        <div class="flex flex-wrap items-center gap-1.5 shrink-0">
                            ${canManage ? `
                                <button type="button" class="ui-btn ui-btn-outline ui-btn-sm btn-edit-week" data-week-id="${w.id}">Edit Week</button>
                                <button type="button" class="ui-btn ui-btn-outline ui-btn-sm btn-add-topic" data-week-id="${w.id}">+ Topic</button>
                                <button type="button" class="ui-btn ui-btn-outline ui-btn-sm btn-add-mat" data-week-id="${w.id}">+ Material</button>
                                <button type="button" class="ui-btn ui-btn-primary ui-btn-sm btn-add-act" data-week-id="${w.id}">+ Activity</button>
                            ` : ""}
                            <button type="button"
                                    class="ui-btn ui-btn-outline ui-btn-sm btn-toggle-week"
                                    data-week-id="${w.id}"
                                    aria-expanded="${isOpen}">
                                <span class="week-toggle-label">${isOpen ? "Close" : "Open"}</span>
                                <span class="week-toggle-icon">${isOpen ? "&#9652;" : "&#9662;"}</span>
                            </button>
                        </div>
                    </div>
                    <div id="wsWeekCollapse_${w.id}" class="${isOpen ? "" : "hidden"} border-t border-slate-200 dark:border-slate-800 p-4">
                        <div class="row g-3">
                            <div class="col-md-6">
                                <div class="small fw-bold text-uppercase text-muted mb-1">Topics</div>
                                <ul class="list-unstyled mb-3">${topicsHtml}</ul>
                                <div class="small fw-bold text-uppercase text-muted mb-1">Learning Materials</div>
                                <div>${matsHtml}</div>
                            </div>
                            <div class="col-md-6">
                                <div class="small fw-bold text-uppercase text-muted mb-1">Weekly Activities &amp; Assessments</div>
                                ${actsHtml}
                            </div>
                        </div>
                    </div>
                </div>`;
        }).join("");
        $("#wsWeeksContainer").html(html);
    }

    $(document).on("click", ".btn-toggle-week", function () {
        const wId = Number($(this).data("week-id"));
        const $panel = $(`#wsWeekCollapse_${wId}`);
        const $card = $(`[data-week-card='${wId}']`);
        const isCurrentlyHidden = $panel.hasClass("hidden");

        if (isCurrentlyHidden) {
            $panel.removeClass("hidden");
            openWeekIds.add(wId);
        } else {
            $panel.addClass("hidden");
            openWeekIds.delete(wId);
        }

        $card.find(".btn-toggle-week").attr("aria-expanded", isCurrentlyHidden);
        $card.find(".week-toggle-label").text(isCurrentlyHidden ? "Close" : "Open");
        $card.find(".week-toggle-icon").html(isCurrentlyHidden ? "&#9652;" : "&#9662;");
    });

    if (canManage) {
        $(document).on("click", ".btn-edit-week", function () {
            const wId = $(this).data("week-id");
            const w = workspaceData.weeks.find(x => x.id === wId);
            if (!w) return;
            $("#editWeekId").val(w.id);
            $("#editWeekTitle").val(w.title);
            $("#editWeekDesc").val(w.description || "");
            $("#editWeekObj").val(w.learningObjectives || "");
            $("#editWeekStart").val(w.startDate || "");
            $("#editWeekEnd").val(w.endDate || "");
            editWeekModal.show();
        });

        $("#editWeekForm").on("submit", function (e) {
            e.preventDefault();
            const wId = $("#editWeekId").val();
            $.ajax({
                url: `/api/workspace/weeks/${wId}`,
                method: "PUT",
                contentType: "application/json",
                data: JSON.stringify({
                    title: $("#editWeekTitle").val(),
                    description: $("#editWeekDesc").val(),
                    learningObjectives: $("#editWeekObj").val(),
                    startDate: $("#editWeekStart").val() || null,
                    endDate: $("#editWeekEnd").val() || null
                }),
                success: () => { editWeekModal.hide(); showToast("Updated", "Week updated.", false); loadWorkspace(); }
            });
        });

        $(document).on("click", ".btn-add-topic", function () {
            $("#addTopicForm")[0].reset();
            $("#topicWeekId").val($(this).data("week-id"));
            addTopicModal.show();
        });

        $("#addTopicForm").on("submit", function (e) {
            e.preventDefault();
            const wId = $("#topicWeekId").val();
            $.ajax({
                url: `/api/workspace/weeks/${wId}/topics`,
                method: "POST",
                contentType: "application/json",
                data: JSON.stringify({
                    title: $("#topicTitle").val(),
                    description: $("#topicDesc").val(),
                    order: parseInt($("#topicOrder").val(), 10) || 1
                }),
                success: () => { addTopicModal.hide(); showToast("Added", "Topic added.", false); loadWorkspace(); }
            });
        });

        $(document).on("click", ".btn-del-topic", function () {
            $.ajax({ url: `/api/workspace/topics/${$(this).data("id")}`, method: "DELETE", success: loadWorkspace });
        });

        let editMaterialId = null;

        $(document).on("click", ".btn-add-mat", function () {
            editMaterialId = null;
            $("#addMaterialForm")[0].reset();
            $("#matWeekId").val($(this).data("week-id"));
            $("#matFilePath").val("");
            addMaterialModal.show();
        });

        $(document).on("click", ".btn-edit-mat", function () {
            editMaterialId = $(this).data("id");
            $("#addMaterialForm")[0].reset();
            $("#matWeekId").val($(this).data("week-id"));
            $("#matTitle").val($(this).data("title") || "");
            $("#matType").val($(this).data("type") || "File");
            $("#matUrl").val($(this).data("url") || "");
            $("#matFilePath").val("");
            addMaterialModal.show();
        });

        $(document).on("click", ".btn-del-mat", function () {
            const mId = $(this).data("id");
            if (!confirm("Delete this learning material?")) return;
            $.ajax({
                url: `/api/workspace/materials/${mId}`,
                method: "DELETE",
                success: () => { showToast("Deleted", "Material deleted.", false); loadWorkspace(); },
                error: xhr => showToast("Error", xhr.responseJSON?.message || "Unable to delete material.", true)
            });
        });

        $("#matFileInput").on("change", function () {
            if (!this.files[0]) return;
            const fd = new FormData();
            fd.append("file", this.files[0]);
            $.ajax({
                url: "/api/workspace/upload",
                method: "POST",
                data: fd,
                processData: false,
                contentType: false,
                success: res => $("#matFilePath").val(res.filePath)
            });
        });

        $("#addMaterialForm").on("submit", function (e) {
            e.preventDefault();
            const wId = $("#matWeekId").val();
            $.ajax({
                url: editMaterialId ? `/api/workspace/materials/${editMaterialId}` : `/api/workspace/weeks/${wId}/materials`,
                method: editMaterialId ? "PUT" : "POST",
                contentType: "application/json",
                data: JSON.stringify({
                    title: $("#matTitle").val(),
                    materialType: $("#matType").val(),
                    filePath: $("#matFilePath").val() || null,
                    externalUrl: $("#matUrl").val() || null
                }),
                success: () => { editMaterialId = null; addMaterialModal.hide(); showToast("Saved", "Material saved.", false); loadWorkspace(); }
            });
        });

        $(document).on("click", ".btn-add-act", function () {
            $("#createActivityForm")[0].reset();
            $("#actWeekId").val($(this).data("week-id"));
            $("#actAttachmentPath").val("");
            $("#actQuestionsContainer").empty();
            const now = new Date();
            const later = new Date(now.getTime() + 7 * 86400000);
            $("#actStart").val(now.toISOString().slice(0, 16));
            $("#actEnd").val(later.toISOString().slice(0, 16));
            $("#actQuestionsSection").addClass("d-none");
            createActivityModal.show();
        });

        $("#actType").on("change", function () {
            const v = $(this).val();
            if (v === "3" || v === "5") $("#actQuestionsSection").removeClass("d-none");
            else $("#actQuestionsSection").addClass("d-none");
        });

        function syncQuestionMaxMarks() {
            const rows = $("#actQuestionsContainer .act-q-row");
            if (!rows.length) return;
            let total = 0;
            rows.each(function () {
                total += parseFloat($(this).find(".q-marks").val()) || 0;
            });
            $("#actMaxMarks").val(total);
        }

        $(document).on("input change", "#actQuestionsContainer .q-marks", syncQuestionMaxMarks);

        $("#addActQuestionBtn").on("click", function () {
            $("#actQuestionsContainer").append(`
                <div class="p-3 rounded-xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 space-y-2 act-q-row">
                    <div class="grid grid-cols-1 md:grid-cols-12 gap-2 items-center">
                        <div class="md:col-span-6"><input type="text" class="ui-input text-xs py-1.5 q-text" placeholder="Question text..." required /></div>
                        <div class="md:col-span-3">
                            <select class="ui-select text-xs py-1.5 q-type">
                                <option value="1">MCQ</option><option value="2">True/False</option><option value="3">Short Answer</option>
                            </select>
                        </div>
                        <div class="md:col-span-2"><input type="number" class="ui-input text-xs py-1.5 q-marks" value="5" placeholder="Marks" /></div>
                        <div class="md:col-span-1 flex justify-end">
                            <button type="button" class="ui-btn ui-btn-outline ui-btn-xs text-rose-600 border-rose-200 hover:bg-rose-50 btn-remove-q-row" title="Remove Question">&times;</button>
                        </div>
                    </div>
                    <div class="grid grid-cols-1 md:grid-cols-12 gap-2">
                        <div class="md:col-span-2"><input type="text" class="ui-input text-xs py-1.5 q-a" placeholder="Option A" /></div>
                        <div class="md:col-span-2"><input type="text" class="ui-input text-xs py-1.5 q-b" placeholder="Option B" /></div>
                        <div class="md:col-span-2"><input type="text" class="ui-input text-xs py-1.5 q-c" placeholder="Option C" /></div>
                        <div class="md:col-span-2"><input type="text" class="ui-input text-xs py-1.5 q-d" placeholder="Option D" /></div>
                        <div class="md:col-span-4"><input type="text" class="ui-input text-xs py-1.5 q-ans" placeholder="Correct Answer (e.g. Option A)" /></div>
                    </div>
                </div>`);
            syncQuestionMaxMarks();
        });

        $(document).on("click", ".btn-remove-q-row", function () {
            $(this).closest(".act-q-row").remove();
            syncQuestionMaxMarks();
        });

        $(document).on("click", ".btn-del-act", function () {
            const aId = $(this).data("id");
            if (!confirm("Delete this activity? This cannot be undone.")) return;
            $.ajax({
                url: `/api/workspace/activities/${aId}`,
                method: "DELETE",
                success: () => { showToast("Deleted", "Activity deleted.", false); loadWorkspace(); },
                error: xhr => showToast("Error", xhr.responseJSON?.message || "Unable to delete activity.", true)
            });
        });

        $("#actFileInput").on("change", function () {
            if (!this.files[0]) return;
            const fd = new FormData();
            fd.append("file", this.files[0]);
            $.ajax({
                url: "/api/workspace/upload",
                method: "POST",
                data: fd,
                processData: false,
                contentType: false,
                success: res => $("#actAttachmentPath").val(res.filePath)
            });
        });

        $("#createActivityForm").on("submit", function (e) {
            e.preventDefault();
            const wId = $("#actWeekId").val();
            const questions = [];
            $(".act-q-row").each(function () {
                const qt = ($(this).find(".q-text").val() || "").trim();
                if (!qt) return;
                questions.push({
                    questionText: qt,
                    type: parseInt($(this).find(".q-type").val(), 10),
                    marks: parseFloat($(this).find(".q-marks").val()) || 1,
                    optionA: $(this).find(".q-a").val() || null,
                    optionB: $(this).find(".q-b").val() || null,
                    optionC: $(this).find(".q-c").val() || null,
                    optionD: $(this).find(".q-d").val() || null,
                    correctOption: $(this).find(".q-ans").val() || null
                });
            });

        $.ajax({
                url: editActivityId ? `/api/workspace/activities/${editActivityId}` : `/api/workspace/weeks/${wId}/activities`,
                method: editActivityId ? "PUT" : "POST",
                contentType: "application/json",
                data: JSON.stringify({
                    courseBatchId: $("#actBatchId").val() ? parseInt($("#actBatchId").val(), 10) : null,
                    type: parseInt($("#actType").val(), 10),
                    status: parseInt($("#actStatus").val(), 10),
                    title: $("#actTitle").val(),
                    instructions: $("#actInstructions").val(),
                    startAtUtc: new Date($("#actStart").val()).toISOString(),
                    endAtUtc: new Date($("#actEnd").val()).toISOString(),
                    maxMarks: parseFloat($("#actMaxMarks").val()) || 100,
                    timeLimitMinutes: $("#actTimeLimit").val() ? parseInt($("#actTimeLimit").val(), 10) : null,
                    allowLateSubmission: $("#actAllowLate").is(":checked"),
                    attachmentPath: $("#actAttachmentPath").val() || null,
                    questions
                }),
                success: () => { editActivityId = null; createActivityModal.hide(); showToast("Saved", "Activity saved.", false); loadWorkspace(); },
                error: xhr => showToast("Error", xhr.responseJSON?.message || "Unable to save activity.", true)
            });
        });

        let editActivityId = null;

        $(document).on("click", ".btn-edit-act", function () {
            const wId = $(this).data("week-id");
            const aId = $(this).data("id");

            $.get(`/api/workspace/activities/${aId}`).done(function (detail) {
                editActivityId = detail.id;
                $("#actWeekId").val(wId);
                $("#actBatchId").val(detail.courseBatchId ? String(detail.courseBatchId) : "");
                const typeMap = { Assignment: "1", LabReport: "2", Quiz: "3", Forum: "4", Examination: "5" };
                if (detail.type && typeMap[detail.type] !== undefined) $("#actType").val(typeMap[detail.type]).trigger("change");
                const statusMap = { Draft: "1", Scheduled: "2", Published: "3", Active: "4" };
                if (detail.status && statusMap[detail.status] !== undefined) $("#actStatus").val(statusMap[detail.status]);
                $("#actTitle").val(detail.title || "");
                $("#actInstructions").val(detail.instructions || "");
                $("#actMaxMarks").val(detail.maxMarks ?? 100);
                $("#actTimeLimit").val(detail.timeLimitMinutes ?? "");
                $("#actAllowLate").prop("checked", Boolean(detail.allowLateSubmission));
                $("#actAttachmentPath").val(detail.attachmentPath || "");
                $("#actCurrentAttachmentNote").remove();
                if (detail.attachmentPath) {
                    const fileName = detail.attachmentPath.split("/").pop();
                    $("#actFileInput").after(`<div id="actCurrentAttachmentNote" class="text-[11px] text-indigo-600 mt-1">Current: <a href="${esc(detail.attachmentPath)}" target="_blank" class="underline">${esc(fileName)}</a></div>`);
                }
                if (detail.startAtUtc) $("#actStart").val(new Date(detail.startAtUtc).toISOString().slice(0, 16));
                if (detail.endAtUtc) $("#actEnd").val(new Date(detail.endAtUtc).toISOString().slice(0, 16));
                $("#actQuestionsContainer").empty();
                (detail.questions || []).forEach(q => {
                    $("#addActQuestionBtn").trigger("click");
                    const $last = $("#actQuestionsContainer .act-q-row").last();
                    const qTypeMap = { MultipleChoice: "1", TrueFalse: "2", ShortAnswer: "3" };
                    $last.find(".q-text").val(q.questionText || "");
                    if (q.type && qTypeMap[q.type] !== undefined) $last.find(".q-type").val(qTypeMap[q.type]);
                    $last.find(".q-marks").val(q.marks ?? 1);
                    $last.find(".q-a").val(q.optionA || "");
                    $last.find(".q-b").val(q.optionB || "");
                    $last.find(".q-c").val(q.optionC || "");
                    $last.find(".q-d").val(q.optionD || "");
                    $last.find(".q-ans").val(q.correctOption || "");
                });
                createActivityModal.show();
            });
        });

        $(document).on("click", ".btn-view-subs", function () {
            const aId = $(this).data("id");
            $.get(`/api/workspace/activities/${aId}/submissions`).done(function (subs) {
                if (!subs.length) {
                    $("#submissionsModalBody").html('<div class="text-muted small">No submissions yet.</div>');
                    submissionsModal.show();
                    return;
                }
                const html = subs.map(s => `
                    <div class="border rounded p-3 mb-2">
                        <div class="d-flex justify-content-between">
                            <strong>${esc(s.studentName)} (${esc(s.studentCode)})</strong>
                            <span class="small text-muted">${new Date(s.submittedAtUtc).toLocaleString()}</span>
                        </div>
                        <div class="small my-2">${esc(s.submissionText || "")}</div>
                        ${s.attachmentPath ? `<a href="${esc(s.attachmentPath)}" target="_blank" class="btn btn-sm btn-outline-primary mb-2">Download Attachment</a>` : ""}
                        <div class="row g-2 align-items-end">
                            <div class="col-md-3"><label class="small">Marks</label><input type="number" class="form-control form-control-sm eval-marks" value="${s.obtainedMarks ?? ""}" /></div>
                            <div class="col-md-6"><label class="small">Feedback</label><input type="text" class="form-control form-control-sm eval-fb" value="${esc(s.feedback || "")}" /></div>
                            <div class="col-md-3"><button type="button" class="btn btn-sm btn-dark w-100 btn-save-eval" data-sub-id="${s.id}">Save &amp; Publish</button></div>
                        </div>
                    </div>`).join("");
                $("#submissionsModalBody").html(html);
                submissionsModal.show();
            });
        });

        $(document).on("click", ".btn-save-eval", function () {
            const $card = $(this).closest(".border");
            const subId = $(this).data("sub-id");
            $.ajax({
                url: `/api/workspace/submissions/${subId}/evaluate`,
                method: "POST",
                contentType: "application/json",
                data: JSON.stringify({
                    obtainedMarks: parseFloat($card.find(".eval-marks").val()) || 0,
                    feedback: $card.find(".eval-fb").val(),
                    isPublished: true
                }),
                success: () => { showToast("Evaluated", "Marks & feedback published.", false); loadWorkspace(); }
            });
        });
    }

    $(document).on("click", ".btn-preview-mat", function () {
        const title = $(this).data("title") || "Material";
        const type = $(this).data("type") || "";
        const href = $(this).data("href") || "#";
        $("#actDetailTitle").text(`${type}: ${title}`);
        let body = "";
        const lower = String(href).toLowerCase();
        if (/\.(png|jpe?g|webp|gif|bmp|svg)(\?|$)/.test(lower)) {
            body += `<div class="mb-3"><img src="${esc(href)}" alt="Preview" class="max-h-96 w-auto rounded-xl border border-slate-200 dark:border-slate-700" /></div>`;
        } else if (/\.pdf(\?|$)/.test(lower)) {
            body += `<div class="mb-3"><iframe src="${esc(href)}" class="w-full h-96 rounded-xl border border-slate-200 dark:border-slate-700"></iframe></div>`;
        }
        body += `<p class="mb-0"><a href="${esc(href)}" target="_blank" download class="ui-btn ui-btn-outline ui-btn-sm">Download</a></p>`;
        $("#actDetailBody").html(body);
        activityModal.show();
    });

    $(document).on("click", ".btn-open-activity", function () {
        clearInterval(quizTimerInterval);
        const aId = $(this).data("id");
        $.get(`/api/workspace/activities/${aId}`).done(function (a) {
            $("#actDetailTitle").text(`${a.type}: ${a.title}`);
            let body = `<p class="small text-muted">${esc(a.instructions || "")}</p>`;
            if (a.attachmentPath) {
                const lowerPath = a.attachmentPath.toLowerCase();
                if (/\.(png|jpe?g|webp|gif|bmp|svg)(\?|$)/.test(lowerPath)) {
                    body += `<div class="mb-3"><img src="${esc(a.attachmentPath)}" alt="Attachment Preview" class="max-h-80 w-auto rounded-xl border border-slate-200 dark:border-slate-700" /></div>`;
                } else if (/\.pdf(\?|$)/.test(lowerPath)) {
                    body += `<div class="mb-3"><iframe src="${esc(a.attachmentPath)}" class="w-full h-72 rounded-xl border border-slate-200 dark:border-slate-700"></iframe></div>`;
                }
                body += `<p class="mb-3"><a href="${esc(a.attachmentPath)}" target="_blank" download class="ui-btn ui-btn-outline ui-btn-sm">Download Attachment</a></p>`;
            }

            if (a.type === "Forum") {
                const posts = (a.forumPosts || []).map(p => `
                    <div class="border rounded p-2 mb-2 bg-light">
                        <div class="small fw-bold">${esc(p.authorName)} <span class="badge bg-secondary-subtle text-secondary">${esc(p.authorRole)}</span></div>
                        <div class="small">${esc(p.content)}</div>
                    </div>`).join("");
                body += `<div id="forumPostsList">${posts || '<div class="text-muted small mb-2">No discussions yet.</div>'}</div>
                    <form id="forumReplyForm" data-act-id="${a.id}" class="mt-3">
                        <textarea class="form-control mb-2" id="forumContent" rows="2" placeholder="Write a comment..." required></textarea>
                        <button type="submit" class="btn btn-primary btn-sm">Post Comment</button>
                    </form>`;
            } else if (!isStudent) {
                body += `<div class="text-xs text-slate-500 mb-3">
                    Start: ${new Date(a.startAtUtc).toLocaleString()} &bull; Deadline: ${new Date(a.submissionDeadlineUtc || a.endAtUtc).toLocaleString()} &bull; Max Marks: ${a.maxMarks}
                    ${a.timeLimitMinutes ? ` &bull; Time Limit: ${a.timeLimitMinutes} mins` : ""}
                </div>`;
                if (a.questions && a.questions.length) {
                    body += a.questions.map((q, idx) => `
                        <div class="p-3 rounded-xl border border-slate-200 dark:border-slate-700 bg-slate-50/50 dark:bg-slate-900/50 mb-2">
                            <div class="text-xs font-bold text-slate-900 dark:text-white mb-1">${idx + 1}. ${esc(q.questionText)} <span class="text-slate-400 font-normal">(${q.marks} pts)</span></div>
                            ${q.type === "ShortAnswer"
                                ? `<div class="text-xs text-slate-500 italic">Short Answer</div>`
                                : `<ul class="list-disc pl-5 text-xs text-slate-700 dark:text-slate-300 space-y-0.5 mb-0">
                                    ${[q.optionA, q.optionB, q.optionC, q.optionD].filter(Boolean).map(opt => `<li>${esc(opt)}${q.correctOption && opt === q.correctOption ? ' <span class="text-emerald-600 font-semibold">(Correct)</span>' : ""}</li>`).join("")}
                                   </ul>`}
                        </div>`).join("");
                } else if (!a.instructions && !a.attachmentPath) {
                    body += `<div class="text-xs text-slate-400 py-4 text-center">No questions or instructions added yet.</div>`;
                }
                if (!a.attachmentPath) {
                    body += `<div class="mt-3 flex justify-end gap-2">
                        <button type="button" class="ui-btn ui-btn-outline ui-btn-sm js-download-activity-preview">Download Preview</button>
                    </div>`;
                }
            } else if (isStudent) {
                if (a.isBlockedByAttendance) {
                    const pct = typeof a.attendancePercentage === "number" ? `${a.attendancePercentage.toFixed(1)}%` : "below 70%";
                    body += `<div class="ui-alert ui-alert-danger mb-3">
                        <div class="font-semibold">Exam Access Restricted (${pct} Attendance)</div>
                        <div class="text-xs mt-1">${esc(a.blockReason || "Minimum 70% attendance is required to sit for an examination.")}</div>
                    </div>`;
                } else {
                    if (a.mySubmission) {
                        body += `<div class="alert alert-success small">
                            Submitted at ${new Date(a.mySubmission.submittedAtUtc).toLocaleString()}.
                            ${a.mySubmission.isEvaluated ? `<strong>Marks: ${a.mySubmission.obtainedMarks}/${a.maxMarks}</strong>` : "Pending evaluation."}
                            ${a.mySubmission.feedback ? `<div>Feedback: ${esc(a.mySubmission.feedback)}</div>` : ""}
                        </div>`;
                    }

                    if (a.timeLimitMinutes && !a.mySubmission) {
                        body += `<div class="alert alert-warning small fw-bold" id="quizTimerBanner">Time Remaining: ${a.timeLimitMinutes}:00</div>`;
                    }

                    let qHtml = "";
                    if (a.questions && a.questions.length) {
                        qHtml = a.questions.map((q, idx) => `
                            <div class="border rounded p-2 mb-2 q-answer-box" data-q-id="${q.id}">
                                <div class="small fw-semibold mb-1">${idx + 1}. ${esc(q.questionText)} (${q.marks} pts)</div>
                                ${q.type === "ShortAnswer"
                                    ? `<input type="text" class="form-control form-control-sm q-ans-input" placeholder="Your answer..." />`
                                    : [q.optionA, q.optionB, q.optionC, q.optionD].filter(Boolean).map(opt => `
                                        <div class="form-check small">
                                            <input class="form-check-input q-ans-radio" type="radio" name="q_${q.id}" value="${esc(opt)}" />
                                            <label class="form-check-label">${esc(opt)}</label>
                                        </div>`).join("")}
                            </div>`).join("");
                    }

                    body += `<form id="studentSubmitActivityForm" data-act-id="${a.id}">
                        ${qHtml}
                        ${(!a.questions || !a.questions.length) ? `
                            <div class="mb-2"><label class="small fw-semibold">Submission Text</label><textarea class="form-control" id="subText" rows="3"></textarea></div>
                            <div class="mb-2"><label class="small fw-semibold">Upload File (Optional)</label><input type="file" class="form-control form-control-sm" id="subFileInput" /><input type="hidden" id="subFilePath" /></div>` : ""}
                        <button type="submit" class="btn btn-primary btn-sm mt-2">Submit</button>
                    </form>`;
                }

                if (a.timeLimitMinutes && !a.mySubmission) {
                    let secs = a.timeLimitMinutes * 60;
                    quizTimerInterval = setInterval(function () {
                        secs--;
                        const m = Math.floor(secs / 60), s = secs % 60;
                        $("#quizTimerBanner").text(`Time Remaining: ${m}:${String(s).padStart(2, "0")}`);
                        if (secs <= 0) {
                            clearInterval(quizTimerInterval);
                            $("#studentSubmitActivityForm").trigger("submit");
                        }
                    }, 1000);
                }
            }

            $("#actDetailBody").html(body);
            $(".js-download-activity-preview").off("click").on("click", function () {
                const lines = [`${a.type}: ${a.title}`, a.instructions ? `Instructions: ${a.instructions}` : "", ""];
                (a.questions || []).forEach((q, idx) => {
                    lines.push(`${idx + 1}. ${q.questionText} (${q.marks} pts)`);
                    [q.optionA, q.optionB, q.optionC, q.optionD].filter(Boolean).forEach(opt => lines.push(`   - ${opt}`));
                });
                const blob = new Blob([lines.join("\n")], { type: "text/plain;charset=utf-8" });
                const url = URL.createObjectURL(blob);
                const link = document.createElement("a");
                link.href = url;
                link.download = `${(a.title || "activity").replace(/[^a-z0-9]/gi, "_")}.txt`;
                link.click();
                URL.revokeObjectURL(url);
            });
            activityModal.show();
        }).fail(xhr => showToast("Unavailable", xhr.responseJSON?.message || "Cannot open activity.", true));
    });

    $(document).on("change", "#subFileInput", function () {
        if (!this.files[0]) return;
        const fd = new FormData();
        fd.append("file", this.files[0]);
        $.ajax({
            url: "/api/workspace/upload",
            method: "POST",
            data: fd,
            processData: false,
            contentType: false,
            success: res => $("#subFilePath").val(res.filePath)
        });
    });

    $(document).on("submit", "#studentSubmitActivityForm", function (e) {
        e.preventDefault();
        clearInterval(quizTimerInterval);
        const aId = $(this).data("act-id");
        const answers = {};
        $(".q-answer-box").each(function () {
            const qId = $(this).data("q-id");
            const radioVal = $(this).find(".q-ans-radio:checked").val();
            const textVal = $(this).find(".q-ans-input").val();
            if (radioVal || textVal) answers[qId] = radioVal || textVal;
        });

        $.ajax({
            url: `/api/workspace/activities/${aId}/submit`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({
                submissionText: $("#subText").val() || null,
                attachmentPath: $("#subFilePath").val() || null,
                answers
            }),
            success: res => {
                activityModal.hide();
                showToast("Submitted", res.isAutoEvaluated ? `Auto-graded: ${res.obtainedMarks} marks.` : "Submission received.", false);
                loadWorkspace();
            },
            error: xhr => showToast("Error", xhr.responseJSON?.message || "Submission failed.", true)
        });
    });

    $(document).on("submit", "#forumReplyForm", function (e) {
        e.preventDefault();
        const aId = $(this).data("act-id");
        $.ajax({
            url: `/api/workspace/activities/${aId}/forum`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({ content: $("#forumContent").val() }),
            success: () => { activityModal.hide(); showToast("Posted", "Comment added to forum.", false); }
        });
    });

    loadWorkspace();
});

