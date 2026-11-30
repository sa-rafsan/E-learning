$(function () {
    let dashboardData = {
        courses: [],
        enrolledStudents: [],
        submissions: [],
        forumPosts: []
    };
    let activeSubType = "all";

    function escapeHtml(text) {
        return $("<div>").text(text ?? "").html();
    }

    function formatDate(iso) {
        if (!iso) return "-";
        const s = String(iso);
        const d = new Date(/(?:Z|[+-]\d{2}:\d{2})$/i.test(s) ? s : s + "Z");
        return Number.isNaN(d.getTime()) ? "-" : d.toLocaleString();
    }

    function showDashboardAlert(message, type) {
        $("#attendanceAlertContainer").html(`
            <div class="ui-alert ui-alert-${type === "danger" ? "danger" : "success"} mb-3">
                <span>${escapeHtml(message)}</span>
                <button type="button" class="text-current opacity-60 hover:opacity-100 bg-transparent border-0 cursor-pointer" data-ui-dismiss="alert" aria-label="Close">&times;</button>
            </div>`);
    }

    function populateCourseFilters(courses) {
        const options = ['<option value="">All Courses</option>']
            .concat(courses.map(c => `<option value="${c.id}">${escapeHtml(c.courseCode ? `${c.courseCode} - ${c.title}` : c.title)}</option>`))
            .join("");

        const prevEnrolled = $("#enrolledCourseFilter").val();
        const prevSub = $("#submissionCourseFilter").val();

        $("#enrolledCourseFilter").html(options).val(prevEnrolled || "");
        $("#submissionCourseFilter").html(options).val(prevSub || "");
    }

    function renderKpis(data) {
        $("#kpiTeacherCourses").text(data.courses.length);
        $("#kpiEnrolledStudents").text(data.enrolledStudents.length);
        $("#kpiActivitySubmissions").text(data.submissions.length);
        $("#kpiForumPosts").text(data.forumPosts.length);
    }

    function renderEnrolledStudents() {
        const courseFilter = $("#enrolledCourseFilter").val();
        const search = ($("#enrolledSearchInput").val() || "").trim().toLowerCase();

        const filteredCourses = dashboardData.courses.filter(c => !courseFilter || String(c.id) === String(courseFilter));
        if (!filteredCourses.length) {
            $("#courseWiseEnrolledContainer").html('<div class="text-center py-4 text-muted small">No assigned courses found.</div>');
            return;
        }

        const sectionsHtml = filteredCourses.map(course => {
            const students = dashboardData.enrolledStudents.filter(e => {
                if (e.courseId !== course.id) return false;
                if (!search) return true;
                return (e.fullName || "").toLowerCase().includes(search)
                    || (e.studentCode || "").toLowerCase().includes(search)
                    || (e.email || "").toLowerCase().includes(search)
                    || (e.batchName || "").toLowerCase().includes(search);
            });

            const rowsHtml = students.length
                ? students.map((s, idx) => `
                    <tr>
                        <td class="text-muted">${idx + 1}</td>
                        <td>
                            <div class="fw-semibold text-dark">${escapeHtml(s.fullName)}</div>
                            <div class="text-muted" style="font-size:0.75rem;">${escapeHtml(s.studentCode)}</div>
                        </td>
                        <td class="small">${escapeHtml(s.email)}</td>
                        <td class="small">${escapeHtml([s.batch, s.section ? `Sec ${s.section}` : ""].filter(Boolean).join(" / ") || "-")}</td>
                        <td class="small">${s.batchName ? `<span class="badge bg-light text-dark border">${escapeHtml(s.batchName)}</span>` : '<span class="text-muted">-</span>'}</td>
                        <td class="small text-muted">${formatDate(s.enrolledAtUtc)}</td>
                    </tr>`).join("")
                : '<tr><td colspan="6" class="text-center py-3 text-muted small">No enrolled students match this filter.</td></tr>';

            return `
                <div class="border rounded mb-3 overflow-hidden">
                    <div class="bg-light px-3 py-2 d-flex flex-wrap justify-content-between align-items-center gap-2 border-bottom">
                        <div>
                            <span class="badge bg-primary-subtle text-primary me-1">${escapeHtml(course.courseCode || "COURSE")}</span>
                            <span class="fw-bold text-dark">${escapeHtml(course.title)}</span>
                            <span class="text-muted small ms-2">${students.length} enrolled</span>
                        </div>
                        <a href="/Workspace/Course/${course.id}" class="btn btn-outline-primary btn-sm">Open Workspace</a>
                    </div>
                    <div class="table-responsive">
                        <table class="table table-hover align-middle dir-table mb-0">
                            <thead class="table-light">
                                <tr>
                                    <th>#</th>
                                    <th>Student</th>
                                    <th>Email</th>
                                    <th>Batch / Section</th>
                                    <th>Course Batch</th>
                                    <th>Enrolled At</th>
                                </tr>
                            </thead>
                            <tbody>${rowsHtml}</tbody>
                        </table>
                    </div>
                </div>`;
        }).join("");

        $("#courseWiseEnrolledContainer").html(sectionsHtml);
    }

    function activityBadge(type) {
        switch (type) {
            case "Quiz": return '<span class="badge bg-info-subtle text-info-emphasis">Quiz</span>';
            case "Assignment": return '<span class="badge bg-primary-subtle text-primary">Assignment</span>';
            case "LabReport": return '<span class="badge bg-secondary-subtle text-secondary">Lab Report</span>';
            case "Examination": return '<span class="badge bg-warning-subtle text-warning-emphasis">Exam</span>';
            default: return `<span class="badge bg-light text-dark border">${escapeHtml(type)}</span>`;
        }
    }

    function renderSubmissionsAndForum() {
        const courseFilter = $("#submissionCourseFilter").val();
        const search = ($("#submissionSearchInput").val() || "").trim().toLowerCase();

        const showSubmissions = activeSubType !== "Forum";
        const showForum = activeSubType === "all" || activeSubType === "Forum";

        $("#submissionsSectionWrap").toggleClass("d-none", !showSubmissions);
        $("#forumSectionWrap").toggleClass("d-none", !showForum);

        if (showSubmissions) {
            const filteredSubs = dashboardData.submissions.filter(s => {
                if (courseFilter && String(s.courseId) !== String(courseFilter)) return false;
                if (activeSubType !== "all" && s.activityType !== activeSubType) return false;
                if (!search) return true;
                return (s.studentName || "").toLowerCase().includes(search)
                    || (s.studentCode || "").toLowerCase().includes(search)
                    || (s.activityTitle || "").toLowerCase().includes(search)
                    || (s.courseTitle || "").toLowerCase().includes(search);
            });

            if (!filteredSubs.length) {
                $("#teacherSubmissionsBody").html('<tr><td colspan="6" class="text-center py-3 text-muted small">No quiz or assignment submissions found.</td></tr>');
            } else {
                const subRows = filteredSubs.map(s => {
                    const scoreBadge = s.isEvaluated
                        ? `<span class="badge bg-success-subtle text-success">${s.obtainedMarks ?? 0} / ${s.maxMarks}</span>`
                        : '<span class="badge bg-warning-subtle text-warning-emphasis">Pending Review</span>';
                    const pubBadge = s.isPublished
                        ? '<span class="badge bg-primary-subtle text-primary ms-1">Published</span>'
                        : '';
                    return `
                        <tr>
                            <td>
                                <div class="fw-semibold text-dark">${escapeHtml(s.studentName)}</div>
                                <div class="text-muted" style="font-size:0.75rem;">${escapeHtml(s.studentCode)} ${s.studentBatch ? `&bull; ${escapeHtml(s.studentBatch)}` : ""} ${s.studentSection ? `Sec ${escapeHtml(s.studentSection)}` : ""}</div>
                            </td>
                            <td>
                                <div class="small fw-semibold">${escapeHtml(s.courseTitle)}</div>
                                <div class="text-muted" style="font-size:0.75rem;">Week ${s.weekNumber}: ${escapeHtml(s.weekTitle)}</div>
                            </td>
                            <td>
                                ${activityBadge(s.activityType)}
                                <div class="small fw-semibold mt-1">${escapeHtml(s.activityTitle)}</div>
                                ${s.attachmentPath ? `<a href="${escapeHtml(s.attachmentPath)}" target="_blank" class="small text-decoration-none">View Attachment</a>` : ""}
                            </td>
                            <td class="small text-muted">${formatDate(s.submittedAtUtc)}</td>
                            <td>${scoreBadge}${pubBadge}</td>
                            <td class="text-end">
                                <button type="button" class="btn btn-outline-primary btn-sm js-open-eval-modal" data-sub-id="${s.submissionId}">Evaluate</button>
                                <a href="/Workspace/Course/${s.courseId}" class="btn btn-link btn-sm text-decoration-none">Workspace</a>
                            </td>
                        </tr>`;
                }).join("");
                $("#teacherSubmissionsBody").html(subRows);
            }
        }

        if (showForum) {
            const filteredPosts = dashboardData.forumPosts.filter(p => {
                if (courseFilter && String(p.courseId) !== String(courseFilter)) return false;
                if (!search) return true;
                return (p.authorName || "").toLowerCase().includes(search)
                    || (p.studentCode || "").toLowerCase().includes(search)
                    || (p.activityTitle || "").toLowerCase().includes(search)
                    || (p.content || "").toLowerCase().includes(search)
                    || (p.courseTitle || "").toLowerCase().includes(search);
            });

            if (!filteredPosts.length) {
                $("#teacherForumBody").html('<tr><td colspan="5" class="text-center py-3 text-muted small">No forum posts found.</td></tr>');
            } else {
                const postRows = filteredPosts.map(p => `
                    <tr>
                        <td>
                            <div class="fw-semibold text-dark">${escapeHtml(p.authorName)}</div>
                            <div class="text-muted" style="font-size:0.75rem;">
                                <span class="badge bg-light text-dark border">${escapeHtml(p.authorRole)}</span>
                                ${p.studentCode ? escapeHtml(p.studentCode) : ""}
                            </div>
                        </td>
                        <td>
                            <div class="small fw-semibold">${escapeHtml(p.courseTitle)}</div>
                            <div class="text-muted" style="font-size:0.75rem;">Week ${p.weekNumber} &bull; ${escapeHtml(p.activityTitle)}</div>
                        </td>
                        <td class="small" style="max-width: 360px;">${escapeHtml(p.content)}</td>
                        <td class="small text-muted">${formatDate(p.createdAtUtc)}</td>
                        <td class="text-end">
                            <a href="/Workspace/Course/${p.courseId}" class="btn btn-outline-secondary btn-sm">Open Forum</a>
                        </td>
                    </tr>`).join("");
                $("#teacherForumBody").html(postRows);
            }
        }
    }

    function loadTeacherDashboard() {
        $.get("/api/teacher/dashboard/overview")
            .done(function (data) {
                dashboardData = data;
                renderKpis(data);
                populateCourseFilters(data.courses || []);
                renderEnrolledStudents();
                renderSubmissionsAndForum();
            })
            .fail(function (xhr) {
                showDashboardAlert(xhr.responseJSON?.message || "Failed to load teacher dashboard data.", "danger");
            });
    }

    $("#enrolledCourseFilter, #enrolledSearchInput").on("change keyup", renderEnrolledStudents);
    $("#submissionCourseFilter, #submissionSearchInput").on("change keyup", renderSubmissionsAndForum);

    $("[data-sub-type]").on("click", function () {
        activeSubType = $(this).data("sub-type");
        $("[data-sub-type]").removeClass("btn-primary active").addClass("btn-outline-primary");
        $(this).removeClass("btn-outline-primary").addClass("btn-primary active");
        renderSubmissionsAndForum();
    });

    $(document).on("click", ".js-open-eval-modal", function () {
        const subId = parseInt($(this).data("sub-id"), 10);
        const sub = dashboardData.submissions.find(x => x.submissionId === subId);
        if (!sub) return;

        $("#evalSubmissionId").val(sub.submissionId);
        $("#evalSubmissionMeta").text(`${sub.studentName} (${sub.studentCode}) • ${sub.courseTitle} • ${sub.activityTitle}`);
        $("#evalSubmissionContent").html(sub.submissionText
            ? escapeHtml(sub.submissionText)
            : (sub.attachmentPath ? `<a href="${escapeHtml(sub.attachmentPath)}" target="_blank">Open Submitted Attachment</a>` : '<span class="text-muted">No text response (quiz/attachment submission).</span>'));
        $("#evalMaxMarksLabel").text(`(Max: ${sub.maxMarks})`);
        $("#evalObtainedMarks").attr("max", sub.maxMarks).val(sub.obtainedMarks ?? "");
        $("#evalFeedback").val(sub.feedback || "");
        $("#evalIsPublished").prop("checked", sub.isPublished !== false);

        const modal = UIModal.getOrCreateInstance(document.getElementById("evaluateSubmissionModal"));
        modal.show();
    });

    $("#evaluateSubmissionForm").on("submit", function (e) {
        e.preventDefault();
        const submissionId = $("#evalSubmissionId").val();
        const obtainedMarks = parseFloat($("#evalObtainedMarks").val());
        const feedback = ($("#evalFeedback").val() || "").trim();
        const isPublished = $("#evalIsPublished").is(":checked");

        $.ajax({
            url: `/api/workspace/submissions/${submissionId}/evaluate`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({ obtainedMarks, feedback, isPublished }),
            success: function () {
                UIModal.getOrCreateInstance(document.getElementById("evaluateSubmissionModal")).hide();
                showDashboardAlert("Evaluation saved successfully.", "success");
                loadTeacherDashboard();
            },
            error: function (xhr) {
                showDashboardAlert(xhr.responseJSON?.message || "Failed to save evaluation.", "danger");
            }
        });
    });

    loadTeacherDashboard();
});
