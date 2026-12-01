using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace ELearning.Api.Services;

/// <summary>
/// Microsoft.Extensions.AI <see cref="IChatClient"/> implementation that first analyzes the current question
/// (entities, intent, constraints) using ML.NET + live database entity matching, then generates a grounded answer.
/// </summary>
public sealed class ELearningAiChatClient(
    IServiceScopeFactory scopeFactory,
    AiIntentMlService mlService,
    PythonAiReasonerService pythonReasoner) : IChatClient
{
    public ChatClientMetadata Metadata { get; } = new("ELearning.LocalML.ChatClient", null, "mlnet-grounded-v3");

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var messageList = messages.ToList();
        var question = messageList.LastOrDefault(m => m.Role == ChatRole.User)?.Text?.Trim() ?? string.Empty;

        var userId = GetProp<int>(options, "userId");
        var email = GetProp<string>(options, "email");
        var role = GetProp<string>(options, "role") ?? "Student";
        var fullName = GetProp<string>(options, "fullName") ?? "User";

        if (string.IsNullOrWhiteSpace(question))
        {
            return BuildResponse("Please type a question so I can help you.", "platform_help", 1.0f);
        }

        if (IsWriteAttempt(question))
        {
            const string readOnlyMsg = "I have read-only access to the database, so I cannot create, update, or delete records. I can look up and answer questions about your courses, schedules, attendance, notifications, or platform data.";
            return BuildResponse(readOnlyMsg, "read_only_policy", 1.0f);
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Step 1: Think & analyze the CURRENT question (Python NLP + ML.NET + live DB entity matching)
        var pyAnalysis = await pythonReasoner.AnalyzeAsync(question, cancellationToken);
        var mlInput = !string.IsNullOrWhiteSpace(pyAnalysis?.Normalized) ? pyAnalysis.Normalized : question;
        var (mlIntent, mlConfidence, secondIntent, secondConfidence) = mlService.PredictIntent(mlInput);

        // Combine Python TF-IDF/typo-corrected intent with ML.NET prediction
        var effectiveIntent = (pyAnalysis?.Confidence ?? 0f) >= mlConfidence && !string.IsNullOrWhiteSpace(pyAnalysis?.Intent)
            ? pyAnalysis!.Intent!
            : mlIntent;
        var effectiveConfidence = Math.Max(mlConfidence, pyAnalysis?.Confidence ?? 0f);

        var analysis = await AnalyzeCurrentQuestionAsync(
            db,
            question,
            effectiveIntent,
            effectiveConfidence,
            pyAnalysis?.SecondIntent ?? secondIntent,
            Math.Max(secondConfidence, pyAnalysis?.SecondConfidence ?? 0f),
            pyAnalysis,
            cancellationToken);

        // Step 2: Execute the grounded Microsoft.Extensions.AI AIFunction / handler for the analyzed plan
        var reply = await ExecuteAnalyzedPlanAsync(db, analysis, userId, email, role, fullName, messageList, cancellationToken);

        return BuildResponse(reply, analysis.ResolvedIntent, analysis.Confidence);
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken);
        yield return new ChatResponseUpdate(ChatRole.Assistant, response.Text);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
        => serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

    private sealed record QuestionAnalysis(
        string RawQuestion,
        string ResolvedIntent,
        float Confidence,
        string? BatchTerm,
        string? SectionTerm,
        int? MatchedCourseId,
        string? MatchedCourseLabel,
        bool AsksCount,
        bool AsksEmail,
        bool AsksStudentId,
        bool AsksPhone,
        bool AsksTeacher,
        bool AsksSchedule,
        bool AsksOwnInfo);

    private static async Task<QuestionAnalysis> AnalyzeCurrentQuestionAsync(
        ApplicationDbContext db,
        string question,
        string mlIntent,
        float mlConfidence,
        string? secondIntent,
        float secondConfidence,
        PythonAiReasonerService.PythonAnalysisResult? py,
        CancellationToken ct)
    {
        var q = (py?.Normalized ?? question).ToLowerInvariant();

        var asksCount = (py?.AsksCount ?? false) || q.Contains("how many") || q.Contains("total") || q.Contains("count") || q.Contains("koto");
        var asksEmail = (py?.AsksEmail ?? false) || q.Contains("email") || q.Contains("mail");
        var asksStudentId = (py?.AsksStudentId ?? false) || q.Contains("student id") || q.Contains("studentid") || Regex.IsMatch(q, @"\bid\b");
        var asksPhone = (py?.AsksPhone ?? false) || q.Contains("phone") || q.Contains("mobile") || q.Contains("contact number");
        var asksTeacher = (py?.AsksTeacher ?? false) || q.Contains("teacher") || q.Contains("instructor") || q.Contains("faculty") || q.Contains("teaches");
        var asksSchedule = (py?.AsksSchedule ?? false) || q.Contains("schedule") || q.Contains("routine") || q.Contains("timetable") || q.Contains("room") || q.Contains("today") || q.Contains("tomorrow");
        var asksOwnInfo = (py?.AsksOwnInfo ?? false) || q.Contains("my ") || q.Contains("amar ") || q.Contains("who am i");

        var batchMatch = Regex.Match(q, @"\bbatch\s*[:\-]?\s*([a-z0-9\-]+)", RegexOptions.IgnoreCase);
        var sectionMatch = Regex.Match(q, @"\b(?:section|sec)\s*[:\-]?\s*([a-z0-9]+)", RegexOptions.IgnoreCase);
        var batchTerm = py?.BatchTerm ?? (batchMatch.Success ? batchMatch.Groups[1].Value.Trim() : null);
        var sectionTerm = py?.SectionTerm ?? (sectionMatch.Success ? sectionMatch.Groups[1].Value.Trim() : null);

        // Check if the current question mentions a specific course from the DB
        int? matchedCourseId = null;
        string? matchedCourseLabel = null;
        var allCourses = await db.Courses.AsNoTracking()
            .Select(c => new { c.Id, c.CourseCode, c.Title })
            .ToListAsync(ct);

        foreach (var c in allCourses)
        {
            if ((!string.IsNullOrWhiteSpace(c.CourseCode) && q.Contains(c.CourseCode.ToLowerInvariant())) ||
                (!string.IsNullOrWhiteSpace(c.Title) && c.Title.Length >= 4 && q.Contains(c.Title.ToLowerInvariant())))
            {
                matchedCourseId = c.Id;
                matchedCourseLabel = $"{c.CourseCode} — {c.Title}";
                break;
            }
        }

        // Priority reasoning based on the CURRENT question's explicit entities & signals
        var resolvedIntent = mlIntent;
        var confidence = mlConfidence;

        if (asksOwnInfo && (asksEmail || asksStudentId || asksPhone) && !q.Contains("change") && !q.Contains("update"))
        {
            resolvedIntent = "my_profile";
            confidence = Math.Max(confidence, 0.9f);
        }
        else if (!asksOwnInfo && (asksEmail || asksStudentId || asksPhone) && !q.Contains("change") && !q.Contains("password"))
        {
            resolvedIntent = "search_lookup";
            confidence = Math.Max(confidence, 0.9f);
        }
        else if (matchedCourseId.HasValue && (asksTeacher || asksCount || asksSchedule || q.Contains("detail") || q.Contains("about") || q.Contains("week")))
        {
            resolvedIntent = "course_specific";
            confidence = Math.Max(confidence, 0.92f);
        }
        else if ((batchTerm != null || sectionTerm != null) && !asksSchedule)
        {
            resolvedIntent = "platform_stats";
            confidence = Math.Max(confidence, 0.9f);
        }
        else if ((batchTerm != null || sectionTerm != null) && asksSchedule)
        {
            resolvedIntent = "class_schedule";
            confidence = Math.Max(confidence, 0.9f);
        }
        else if (asksCount && (q.Contains("student") || q.Contains("teacher") || q.Contains("course") || q.Contains("batch") || q.Contains("platform") || q.Contains("platfrom")) && !q.Contains("attend") && !q.Contains("absent"))
        {
            resolvedIntent = "platform_stats";
            confidence = Math.Max(confidence, 0.88f);
        }
        else if (secondIntent == "platform_stats" && secondConfidence >= mlConfidence * 0.75f && (q.Contains("student") || q.Contains("teacher")))
        {
            resolvedIntent = "platform_stats";
        }
        else if (q.Contains("notification") || q.Contains("alert") || q.Contains("unread"))
        {
            resolvedIntent = "notifications";
            confidence = Math.Max(confidence, 0.85f);
        }
        else if (q.Contains("attendance") || q.Contains("absent") || q.Contains("present"))
        {
            resolvedIntent = "attendance";
            confidence = Math.Max(confidence, 0.85f);
        }
        else if (q.Contains("quiz") || q.Contains("assignment") || q.Contains("exam") || q.Contains("marks") || q.Contains("grade") || q.Contains("deadline"))
        {
            resolvedIntent = "assignments_quizzes";
            confidence = Math.Max(confidence, 0.85f);
        }
        else if (asksSchedule && !q.Contains("how to") && !q.Contains("how do i"))
        {
            resolvedIntent = "class_schedule";
            confidence = Math.Max(confidence, 0.85f);
        }
        else if (q.Contains("course") && (q.Contains("my ") || q.Contains("enrolled") || q.Contains("assigned") || q.Contains("list") || q.Contains("show")) && !asksCount)
        {
            resolvedIntent = "my_courses";
            confidence = Math.Max(confidence, 0.85f);
        }

        // If confidence is still low, avoid guessing a wrong DB handler
        if (confidence < 0.35f && !matchedCourseId.HasValue)
        {
            resolvedIntent = "uncertain";
        }

        return new QuestionAnalysis(
            question,
            resolvedIntent,
            confidence,
            batchTerm,
            sectionTerm,
            matchedCourseId,
            matchedCourseLabel,
            asksCount,
            asksEmail,
            asksStudentId,
            asksPhone,
            asksTeacher,
            asksSchedule,
            asksOwnInfo);
    }

    private async Task<string> ExecuteAnalyzedPlanAsync(
        ApplicationDbContext db,
        QuestionAnalysis a,
        int userId,
        string? email,
        string role,
        string fullName,
        List<ChatMessage> history,
        CancellationToken ct)
    {
        var tools = new Dictionary<string, AIFunction>(StringComparer.OrdinalIgnoreCase)
        {
            ["my_profile"] = AIFunctionFactory.Create(() => GetMyProfileAsync(db, userId, email, role, fullName, ct)),
            ["my_courses"] = AIFunctionFactory.Create(() => GetMyCoursesAsync(db, userId, email, role, ct)),
            ["course_specific"] = AIFunctionFactory.Create(() => GetCourseSpecificAnswerAsync(db, a, ct)),
            ["class_schedule"] = AIFunctionFactory.Create(() => GetClassScheduleAsync(db, a, userId, email, role, ct)),
            ["attendance"] = AIFunctionFactory.Create(() => GetAttendanceSummaryAsync(db, userId, email, role, ct)),
            ["assignments_quizzes"] = AIFunctionFactory.Create(() => GetAssignmentsAndGradesAsync(db, userId, email, role, ct)),
            ["notifications"] = AIFunctionFactory.Create(() => GetUnreadNotificationsAsync(db, userId, ct)),
            ["platform_stats"] = AIFunctionFactory.Create(() => GetPlatformStatsAsync(db, a, role, ct)),
            ["search_lookup"] = AIFunctionFactory.Create(() => SearchLookupAsync(db, a, userId, email, role, fullName, ct))
        };

        if (tools.TryGetValue(a.ResolvedIntent, out var tool))
        {
            var result = await tool.InvokeAsync(new AIFunctionArguments(), ct);
            return result?.ToString() ?? "I couldn't retrieve that information right now.";
        }

        return await HandleConversationalIntentAsync(db, a, userId, email, role, fullName, history, ct);
    }

    private async Task<string> HandleConversationalIntentAsync(
        ApplicationDbContext db,
        QuestionAnalysis a,
        int userId,
        string? email,
        string role,
        string fullName,
        List<ChatMessage> history,
        CancellationToken ct)
    {
        switch (a.ResolvedIntent)
        {
            case "greeting":
                return $"Hello **{fullName}**! You're signed in as **{role}**. Ask me any specific question about your courses, class schedule, attendance, assignments/grades, email/student ID, or batch counts.";

            case "thanks_bye":
                return $"You're welcome, **{fullName}**! Let me know anytime you need help.";

            case "messages_support":
                var unreadMsgs = userId > 0
                    ? await db.Messages.AsNoTracking()
                        .CountAsync(m => m.SenderId != userId && !m.ReadReceipts.Any(r => r.UserId == userId), ct)
                    : 0;
                return $"You can chat with teachers, classmates, or Platform Support from the Messages menu.{(unreadMsgs > 0 ? $" You currently have **{unreadMsgs}** unread message(s)." : "")}";

            case "profile_password":
                return "You can update your profile photo, phone number, or change your password from **My Profile & Password** in the sidebar.";

            case "admin_how_to":
                var q = a.RawQuestion.ToLowerInvariant();
                if (q.Contains("schedule") || q.Contains("routine"))
                    return "To add a class schedule: open **Class Schedule**, click **+ Add Class Schedule**, choose Course, Batch, Teacher, and Section (batch & section students auto-select, and you can also check extra students from other batches), then save.";
                if (q.Contains("batch") || q.Contains("section"))
                    return "To manage Batches & Sections: configure Master Batches and Sections in **Settings**, then assign them to a course under **Courses → Manage**.";
                if (q.Contains("enroll") || q.Contains("course"))
                    return "To create a course and enroll students: add the course in **Courses**, then click **Manage** to create a batch, assign teachers, and enroll students.";
                return "I have read-only database access. You can manage Teachers, Students, Courses, Settings, and Class Schedules from the Admin sidebar.";

            default:
                // Try direct entity search before saying we're unsure
                var trySearch = await SearchLookupAsync(db, a, userId, email, role, fullName, ct);
                if (!trySearch.StartsWith("I couldn't find", StringComparison.OrdinalIgnoreCase) &&
                    !trySearch.StartsWith("As a student,", StringComparison.OrdinalIgnoreCase))
                {
                    return trySearch;
                }

                return $"I want to make sure I answer your exact question, **{fullName}**. Could you clarify what you're looking for?\n• **Courses & Teachers**: e.g. \"Show my courses\" or \"Who teaches Artificial Intelligence?\"\n• **Schedule**: e.g. \"My schedule today\" or \"Full week routine\"\n• **Students & Batches**: e.g. \"How many students in Batch 70 Section B?\" or \"Email of Student 001\"\n• **Personal Info**: e.g. \"What is my student ID and email?\" or \"My attendance\"";
        }
    }

    private static async Task<string> GetCourseSpecificAnswerAsync(
        ApplicationDbContext db,
        QuestionAnalysis a,
        CancellationToken ct)
    {
        if (!a.MatchedCourseId.HasValue) return "Could you specify the course name or code?";

        var course = await db.Courses.AsNoTracking()
            .Include(c => c.Teacher)
            .Include(c => c.Batches).ThenInclude(b => b.BatchTeachers).ThenInclude(bt => bt.Teacher)
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == a.MatchedCourseId.Value, ct);

        if (course is null) return "I couldn't find that course in the database.";

        if (a.AsksTeacher)
        {
            var teachers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(course.Instructor) && course.Instructor != "TBA") teachers.Add(course.Instructor);
            if (course.Teacher is not null) teachers.Add($"{course.Teacher.FullName} ({course.Teacher.Email})");
            foreach (var bt in course.Batches.SelectMany(b => b.BatchTeachers))
            {
                if (bt.Teacher is not null) teachers.Add($"{bt.Teacher.FullName} ({bt.Teacher.Email})");
            }
            return teachers.Count > 0
                ? $"**{course.CourseCode} — {course.Title}** is taught by:\n{string.Join("\n", teachers.Select(t => $"• {t}"))}"
                : $"No teacher is assigned to **{course.CourseCode} — {course.Title}** yet.";
        }

        if (a.AsksCount)
        {
            var enrolledCount = course.Enrollments.Select(e => e.StudentId).Distinct().Count();
            return $"**{course.CourseCode} — {course.Title}** currently has **{enrolledCount} enrolled student(s)** across **{course.Batches.Count} batch(es)**.";
        }

        if (a.AsksSchedule)
        {
            var scheds = await db.ClassSchedules.AsNoTracking()
                .Where(s => s.IsActive && s.CourseId == course.Id)
                .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
                .Take(8)
                .Select(s => $"• **{s.DayOfWeek}** {s.StartTime:hh\\:mm}–{s.EndTime:hh\\:mm}{(string.IsNullOrEmpty(s.Room) ? "" : $" (Room: {s.Room})")}{(string.IsNullOrEmpty(s.Section) ? "" : $" • Sec {s.Section}")}")
                .ToListAsync(ct);

            return scheds.Count > 0
                ? $"**Schedule for {course.CourseCode} — {course.Title}**\n{string.Join("\n", scheds)}"
                : $"No active class schedules found for **{course.CourseCode} — {course.Title}**.";
        }

        return $"**{course.CourseCode} — {course.Title}**\n• Category: {course.Category}\n• Instructor: {course.Instructor}\n• Duration: {course.DurationWeeks} weeks ({course.DurationHours} hrs)\n• Batches: {course.Batches.Count} • Enrolled Students: {course.Enrollments.Select(e => e.StudentId).Distinct().Count()}";
    }

    private static T? GetProp<T>(ChatOptions? options, string key)
    {
        if (options?.AdditionalProperties is null || !options.AdditionalProperties.TryGetValue(key, out var val) || val is null)
            return default;
        return val is T typed ? typed : default;
    }

    private static ChatResponse BuildResponse(string text, string intent, float confidence)
    {
        var msg = new ChatMessage(ChatRole.Assistant, text);
        return new ChatResponse(msg)
        {
            ModelId = "mlnet-grounded-v3",
            AdditionalProperties = new AdditionalPropertiesDictionary
            {
                ["intent"] = intent,
                ["confidence"] = Math.Round(confidence, 3)
            }
        };
    }

    private static bool IsWriteAttempt(string prompt)
    {
        var q = prompt.ToLowerInvariant();
        string[] writeVerbs =
        [
            "create ", "add ", "insert ", "update ", "edit ", "modify ", "change ",
            "delete ", "remove ", "drop ", "enroll ", "mark me ", "set ", "reset ",
            "banai", "add koro", "delete koro", "update koro", "change koro"
        ];
        var isHowTo = q.StartsWith("how ") || q.StartsWith("kivabe") || q.Contains("how to") || q.Contains("how do i");
        if (isHowTo) return false;

        return writeVerbs.Any(v => q.Contains(v)) &&
               (q.Contains("student") || q.Contains("teacher") || q.Contains("course") ||
                q.Contains("batch") || q.Contains("schedule") || q.Contains("routine") ||
                q.Contains("attendance") || q.Contains("grade") || q.Contains("marks") ||
                q.Contains("notification") || q.Contains("database") || q.Contains("record"));
    }

    private static async Task<string> GetMyProfileAsync(
        ApplicationDbContext db,
        int userId,
        string? email,
        string role,
        string fullName,
        CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (role == nameof(UserRole.Student))
        {
            var stu = await db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => (userId > 0 && s.UserId == userId) || (!string.IsNullOrEmpty(email) && s.Email == email), ct);
            if (stu is not null)
                return $"**Your Profile**\n• Name: **{stu.FullName}**\n• Student ID: **{stu.StudentId}**\n• Email: {stu.Email}\n• Batch / Section: {stu.Batch ?? "-"} / {stu.Section ?? "-"}\n• Department: {stu.Department ?? "-"}\n• Phone: {stu.PhoneNumber ?? "-"}";
        }
        else if (role == nameof(UserRole.Teacher))
        {
            var tea = await db.Teachers.AsNoTracking()
                .FirstOrDefaultAsync(t => (userId > 0 && t.UserId == userId) || (!string.IsNullOrEmpty(email) && t.Email == email), ct);
            if (tea is not null)
                return $"**Your Profile**\n• Name: **{tea.FullName}**\n• Role: Teacher\n• Email: {tea.Email}\n• Department: {tea.Department ?? "-"}\n• Designation: {tea.Designation ?? "-"}\n• Phone: {tea.PhoneNumber ?? "-"}";
        }

        return $"**Your Account**\n• Name: **{user?.FullName ?? fullName}**\n• Role: {role}\n• Email: {user?.Email ?? email ?? "-"}";
    }

    private static async Task<string> GetMyCoursesAsync(
        ApplicationDbContext db,
        int userId,
        string? email,
        string role,
        CancellationToken ct)
    {
        if (role == nameof(UserRole.Student))
        {
            var student = await db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => (userId > 0 && s.UserId == userId) || (!string.IsNullOrEmpty(email) && s.Email == email), ct);
            if (student is null) return "No student profile is linked to your account yet.";

            var enrolled = await db.CourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == student.Id && e.Course != null)
                .Select(e => new { e.Course!.CourseCode, e.Course.Title, e.Course.Instructor, e.Course.DurationWeeks })
                .Distinct()
                .ToListAsync(ct);

            return enrolled.Count > 0
                ? $"**Your Enrolled Courses ({enrolled.Count})**\n{string.Join("\n", enrolled.Select((c, i) => $"{i + 1}. **{c.CourseCode}** — {c.Title}\n   Instructor: {c.Instructor} • Duration: {c.DurationWeeks} weeks"))}"
                : "You are not enrolled in any courses yet.";
        }

        if (role == nameof(UserRole.Teacher))
        {
            var teacher = await db.Teachers.AsNoTracking()
                .FirstOrDefaultAsync(t => (userId > 0 && t.UserId == userId) || (!string.IsNullOrEmpty(email) && t.Email == email), ct);
            if (teacher is null) return "No teacher profile is linked to your account yet.";

            var direct = await db.Courses.AsNoTracking()
                .Where(c => c.TeacherId == teacher.Id)
                .Select(c => $"**{c.CourseCode}** — {c.Title} ({c.DurationWeeks} weeks)")
                .ToListAsync(ct);
            var batchCourses = await db.BatchTeachers.AsNoTracking()
                .Where(bt => bt.TeacherId == teacher.Id && bt.Batch != null && bt.Batch.Course != null)
                .Select(bt => $"**{bt.Batch!.Course!.CourseCode}** — {bt.Batch.Course.Title} ({bt.Batch.Course.DurationWeeks} weeks)")
                .ToListAsync(ct);

            var all = direct.Concat(batchCourses).Distinct().ToList();
            return all.Count > 0
                ? $"**Your Assigned Courses ({all.Count})**\n{string.Join("\n", all.Select((c, i) => $"{i + 1}. {c}"))}"
                : "You don't have any assigned courses yet.";
        }

        var allCourses = await db.Courses.AsNoTracking()
            .OrderBy(c => c.Title)
            .Take(10)
            .Select(c => $"**{c.CourseCode}** — {c.Title} ({c.Instructor})")
            .ToListAsync(ct);
        var total = await db.Courses.CountAsync(ct);
        return total > 0
            ? $"**All Courses ({total})**\n{string.Join("\n", allCourses.Select((c, i) => $"{i + 1}. {c}"))}"
            : "There are currently 0 courses in the system.";
    }

    private static async Task<string> GetClassScheduleAsync(
        ApplicationDbContext db,
        QuestionAnalysis a,
        int userId,
        string? email,
        string role,
        CancellationToken ct)
    {
        var prompt = a.RawQuestion;
        var showFullWeek = prompt.Contains("week", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("all", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("full", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("timetable", StringComparison.OrdinalIgnoreCase);

        DayOfWeek? targetDay = null;
        if (!showFullWeek)
        {
            targetDay = prompt.Contains("tomorrow", StringComparison.OrdinalIgnoreCase)
                ? DateTime.Now.AddDays(1).DayOfWeek
                : Enum.GetValues<DayOfWeek>().FirstOrDefault(d => prompt.Contains(d.ToString(), StringComparison.OrdinalIgnoreCase));
            if (targetDay == default && !prompt.Contains("sunday", StringComparison.OrdinalIgnoreCase))
            {
                targetDay = DateTime.Now.DayOfWeek;
            }
        }

        var query = db.ClassSchedules.AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.Batch)
            .Where(s => s.IsActive && (!targetDay.HasValue || s.DayOfWeek == targetDay.Value));

        if (!string.IsNullOrEmpty(a.BatchTerm))
        {
            var bLower = a.BatchTerm.ToLowerInvariant();
            query = query.Where(s => s.Batch != null && (s.Batch.BatchName.ToLower().Contains(bLower) || s.Batch.BatchCode.ToLower().Contains(bLower)));
        }
        if (!string.IsNullOrEmpty(a.SectionTerm))
        {
            var secUpper = a.SectionTerm.ToUpperInvariant();
            query = query.Where(s => s.Section != null && s.Section.ToUpper() == secUpper);
        }

        if (role == nameof(UserRole.Student))
        {
            var student = await db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => (userId > 0 && s.UserId == userId) || (!string.IsNullOrEmpty(email) && s.Email == email), ct);
            if (student is null) return "No student profile found.";

            var enrolled = await db.CourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == student.Id)
                .Select(e => new { e.CourseId, e.CourseBatchId })
                .ToListAsync(ct);
            var cIds = enrolled.Select(x => x.CourseId).Distinct().ToList();
            var bIds = enrolled.Where(x => x.CourseBatchId.HasValue).Select(x => x.CourseBatchId!.Value).Distinct().ToList();

            query = query.Where(s =>
                s.ClassStudents.Any(cs => cs.StudentId == student.Id) ||
                (!s.ClassStudents.Any() && cIds.Contains(s.CourseId) && (!s.CourseBatchId.HasValue || bIds.Contains(s.CourseBatchId.Value))));
        }
        else if (role == nameof(UserRole.Teacher))
        {
            var teacher = await db.Teachers.AsNoTracking()
                .FirstOrDefaultAsync(t => (userId > 0 && t.UserId == userId) || (!string.IsNullOrEmpty(email) && t.Email == email), ct);
            if (teacher is null) return "No teacher profile found.";

            query = query.Where(s => s.TeacherId == teacher.Id || (s.Course != null && s.Course.TeacherId == teacher.Id));
        }

        var classes = await query
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .Take(10)
            .Select(s => $"{(showFullWeek ? $"**{s.DayOfWeek}** • " : "")}**{s.Course!.CourseCode}** — {s.Course.Title} ({s.StartTime:hh\\:mm}–{s.EndTime:hh\\:mm}{(string.IsNullOrEmpty(s.Room) ? "" : $", Room: {s.Room}")})")
            .ToListAsync(ct);

        var label = targetDay.HasValue ? targetDay.Value.ToString() : "This Week";
        return classes.Count > 0
            ? $"**Class Schedule ({label})**\n{string.Join("\n", classes.Select((c, i) => $"{i + 1}. {c}"))}"
            : $"You have no classes scheduled for {label}.";
    }

    private static async Task<string> GetAttendanceSummaryAsync(
        ApplicationDbContext db,
        int userId,
        string? email,
        string role,
        CancellationToken ct)
    {
        if (role == nameof(UserRole.Student))
        {
            var student = await db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => (userId > 0 && s.UserId == userId) || (!string.IsNullOrEmpty(email) && s.Email == email), ct);
            if (student is null) return "No student profile found.";

            var records = await db.AttendanceRecords.AsNoTracking()
                .Where(r => r.StudentId == student.Id)
                .Select(r => r.Status)
                .ToListAsync(ct);

            var total = records.Count;
            if (total == 0) return "No attendance sessions have been recorded for you yet. You need at least 70% attendance for exam eligibility.";

            var present = records.Count(s => s == AttendanceStatus.Present);
            var late = records.Count(s => s == AttendanceStatus.Late);
            var absent = records.Count(s => s == AttendanceStatus.Absent);
            var pct = Math.Round((present + late) * 100.0 / total, 1);

            return $"**Attendance Summary: {pct}%**\n• Present: {present}\n• Late: {late}\n• Absent: {absent}\n• Total Sessions: {total}\n{(pct >= 70 ? "Status: Eligible for examinations (70%+ met)." : "Warning: Below the 70% minimum exam eligibility threshold.")}";
        }

        return "Students must maintain at least **70% attendance** per course to remain eligible for examinations.";
    }

    private static async Task<string> GetAssignmentsAndGradesAsync(
        ApplicationDbContext db,
        int userId,
        string? email,
        string role,
        CancellationToken ct)
    {
        if (role == nameof(UserRole.Student))
        {
            var student = await db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => (userId > 0 && s.UserId == userId) || (!string.IsNullOrEmpty(email) && s.Email == email), ct);
            if (student is null) return "No student profile found.";

            var enrolledCourseIds = await db.CourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == student.Id)
                .Select(e => e.CourseId)
                .Distinct()
                .ToListAsync(ct);

            var now = DateTime.UtcNow;
            var upcoming = await db.WeekActivities.AsNoTracking()
                .Include(a => a.Week)
                .Where(a => a.Week != null && enrolledCourseIds.Contains(a.Week.CourseId) && a.EndAtUtc >= now)
                .OrderBy(a => a.EndAtUtc)
                .Take(5)
                .Select(a => $"**{a.Title}** ({a.Type}) — Due {a.EndAtUtc:MMM dd, HH:mm} UTC • Max Marks: {a.MaxMarks}")
                .ToListAsync(ct);

            var grades = await db.ActivitySubmissions.AsNoTracking()
                .Include(s => s.Activity)
                .Where(s => s.StudentId == student.Id && s.IsEvaluated && s.IsPublished && s.Activity != null)
                .OrderByDescending(s => s.SubmittedAtUtc)
                .Take(5)
                .Select(s => $"**{s.Activity!.Title}**: {s.ObtainedMarks}/{s.Activity.MaxMarks}")
                .ToListAsync(ct);

            var parts = new List<string>();
            if (upcoming.Count > 0)
                parts.Add($"**Upcoming Quizzes & Assignments ({upcoming.Count})**\n{string.Join("\n", upcoming.Select((u, i) => $"{i + 1}. {u}"))}");
            if (grades.Count > 0)
                parts.Add($"**Recent Graded Results**\n{string.Join("\n", grades.Select(g => $"• {g}"))}");

            return parts.Count > 0
                ? string.Join("\n\n", parts)
                : "You have no upcoming quiz or assignment deadlines right now.";
        }

        return "You have no pending quiz or assignment deadlines to display.";
    }

    private static async Task<string> GetUnreadNotificationsAsync(
        ApplicationDbContext db,
        int userId,
        CancellationToken ct)
    {
        if (userId <= 0) return "Please sign in to view your notifications.";

        var unreadItems = await db.UserNotifications.AsNoTracking()
            .Include(n => n.Notification)
            .Where(n => n.UserId == userId && !n.IsRead && n.Notification != null)
            .OrderByDescending(n => n.Notification!.CreatedAtUtc)
            .Take(5)
            .Select(n => new { n.Notification!.NotificationTitle, n.Notification.NotificationMessage })
            .ToListAsync(ct);

        if (unreadItems.Count > 0)
        {
            var lines = unreadItems.Select((n, idx) => $"{idx + 1}. **{n.NotificationTitle}**: {n.NotificationMessage}");
            return $"**Unread Notifications ({unreadItems.Count})**\n{string.Join("\n", lines)}";
        }

        var latest = await db.UserNotifications.AsNoTracking()
            .Include(n => n.Notification)
            .Where(n => n.UserId == userId && n.Notification != null)
            .OrderByDescending(n => n.Notification!.CreatedAtUtc)
            .Select(n => new { n.Notification!.NotificationTitle, n.Notification.NotificationMessage })
            .FirstOrDefaultAsync(ct);

        return latest is not null
            ? $"You have **0** unread notifications.\nMost recent: **{latest.NotificationTitle}** — {latest.NotificationMessage}"
            : "You have **0** notifications right now.";
    }

    private static async Task<string> GetPlatformStatsAsync(
        ApplicationDbContext db,
        QuestionAnalysis a,
        string role,
        CancellationToken ct)
    {
        var q = a.RawQuestion.ToLowerInvariant();

        if (!string.IsNullOrEmpty(a.BatchTerm) || !string.IsNullOrEmpty(a.SectionTerm))
        {
            var stuQuery = db.Students.AsNoTracking().AsQueryable();
            if (!string.IsNullOrEmpty(a.BatchTerm))
            {
                var bLower = a.BatchTerm.ToLowerInvariant();
                stuQuery = stuQuery.Where(s => s.Batch != null && s.Batch.ToLower().Contains(bLower));
            }
            if (!string.IsNullOrEmpty(a.SectionTerm))
            {
                var secUpper = a.SectionTerm.ToUpperInvariant();
                stuQuery = stuQuery.Where(s => s.Section != null && s.Section.ToUpper() == secUpper);
            }

            var matchedCount = await stuQuery.CountAsync(ct);
            var filterLabel = string.Join(" ", new[]
            {
                a.BatchTerm != null ? $"Batch {a.BatchTerm.ToUpperInvariant()}" : null,
                a.SectionTerm != null ? $"Section {a.SectionTerm.ToUpperInvariant()}" : null
            }.Where(x => x != null));

            if (matchedCount == 0)
                return $"There are **0** students found in **{filterLabel}**.";

            if (role == nameof(UserRole.Admin) || role == nameof(UserRole.Teacher))
            {
                var sample = await stuQuery.OrderBy(s => s.FullName).Take(5).Select(s => $"{s.FullName} ({s.StudentId})").ToListAsync(ct);
                return $"**{filterLabel}** has **{matchedCount} student(s)**.\n• Sample: {string.Join(", ", sample)}{(matchedCount > 5 ? $" (+{matchedCount - 5} more)" : "")}";
            }

            return $"**{filterLabel}** currently has **{matchedCount} student(s)**.";
        }

        var stuTotal = await db.Students.CountAsync(ct);
        var teaTotal = await db.Teachers.CountAsync(ct);
        var crsTotal = await db.Courses.CountAsync(ct);
        var batchTotal = await db.MasterBatches.CountAsync(ct);
        var schedTotal = await db.ClassSchedules.CountAsync(s => s.IsActive, ct);

        if (q.Contains("student") && !q.Contains("teacher") && !q.Contains("course"))
        {
            var activeStu = await db.Users.CountAsync(u => u.Role == UserRole.Student && u.Status == UserStatus.Active, ct);
            var inactiveStu = Math.Max(0, stuTotal - activeStu);
            return $"There are currently **{stuTotal} student(s)** on the platform ({activeStu} Active, {inactiveStu} Inactive).";
        }

        if (q.Contains("teacher") && !q.Contains("student") && !q.Contains("course"))
        {
            var activeTea = await db.Users.CountAsync(u => u.Role == UserRole.Teacher && u.Status == UserStatus.Active, ct);
            return $"There are currently **{teaTotal} teacher(s)** on the platform ({activeTea} Active).";
        }

        if (q.Contains("batch") || q.Contains("section"))
        {
            var batches = await db.MasterBatches.AsNoTracking()
                .OrderBy(b => b.Name).Take(10)
                .Select(b => $"**{b.Name}** ({b.Code}: Sections {b.Sections})")
                .ToListAsync(ct);

            return batches.Count > 0
                ? $"**Master Batches ({batchTotal})**\n{string.Join("\n", batches.Select((b, i) => $"{i + 1}. {b}"))}"
                : "No batches are configured yet.";
        }

        return $"**Platform Summary**\n• Students: {stuTotal}\n• Teachers: {teaTotal}\n• Courses: {crsTotal}\n• Batches: {batchTotal}\n• Active Schedules: {schedTotal}";
    }

    private static async Task<string> SearchLookupAsync(
        ApplicationDbContext db,
        QuestionAnalysis a,
        int userId,
        string? email,
        string role,
        string fullName,
        CancellationToken ct)
    {
        var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "what", "is", "the", "are", "who", "teaches", "find", "search", "for", "show", "give", "me",
            "tell", "about", "details", "of", "email", "address", "student", "teacher", "course", "id",
            "number", "phone", "please", "can", "you", "get", "ki", "koto", "er", "ar", "name"
        };

        var terms = Regex.Split(a.RawQuestion, @"[\s,\?\!\:\;]+")
            .Where(t => t.Length >= 2 && !stopWords.Contains(t))
            .ToArray();

        if (terms.Length == 0)
            return await GetMyProfileAsync(db, userId, email, role, fullName, ct);

        var canLookupStudents = role == nameof(UserRole.Admin) || role == nameof(UserRole.Teacher);

        foreach (var term in terms)
        {
            if (canLookupStudents)
            {
                var stuMatches = await db.Students.AsNoTracking()
                    .Where(s => s.FullName.Contains(term) || s.StudentId.Contains(term) || s.Email.Contains(term))
                    .OrderBy(s => s.FullName).Take(5)
                    .Select(s => new { s.FullName, s.StudentId, s.Email, s.Batch, s.Section, s.PhoneNumber })
                    .ToListAsync(ct);

                if (stuMatches.Count > 0)
                {
                    var lines = stuMatches.Select((s, i) =>
                        $"{i + 1}. **{s.FullName}** (ID: **{s.StudentId}**)\n   Email: {s.Email} • Phone: {s.PhoneNumber ?? "-"} • Batch/Sec: {s.Batch ?? "-"} / {s.Section ?? "-"}");
                    return $"**Matching Student(s)**\n{string.Join("\n", lines)}";
                }
            }

            var teacher = await db.Teachers.AsNoTracking()
                .Where(t => t.FullName.Contains(term) || t.Email.Contains(term) || (t.Department != null && t.Department.Contains(term)))
                .Select(t => new { t.FullName, t.Email, t.Department, t.Specialization, t.PhoneNumber })
                .FirstOrDefaultAsync(ct);
            if (teacher is not null)
                return $"**Teacher Details**\n• Name: **{teacher.FullName}**\n• Email: {teacher.Email}\n• Phone: {teacher.PhoneNumber ?? "-"}\n• Department: {teacher.Department ?? "-"}\n• Specialization: {teacher.Specialization ?? "-"}";

            var course = await db.Courses.AsNoTracking()
                .Where(c => c.Title.Contains(term) || c.CourseCode.Contains(term))
                .Select(c => new { c.CourseCode, c.Title, c.Instructor, c.DurationWeeks })
                .FirstOrDefaultAsync(ct);
            if (course is not null)
                return $"**Course Details**\n• Code: **{course.CourseCode}**\n• Title: {course.Title}\n• Instructor: {course.Instructor}\n• Duration: {course.DurationWeeks} weeks";
        }

        if (!canLookupStudents)
            return "As a student, I can show your own email and student ID (ask \"what is my email and student id?\") or look up teachers and courses.";

        return "I couldn't find a matching student, teacher, or course. Try searching by full name, student ID, or course code.";
    }
}
