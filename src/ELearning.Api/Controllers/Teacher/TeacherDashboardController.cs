using System.Security.Claims;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Api.Controllers.Teacher;

[ApiController]
[Authorize(Roles = nameof(UserRole.Teacher))]
[Route("api/teacher/dashboard")]
public sealed class TeacherDashboardController(ApplicationDbContext dbContext) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview(
        [FromQuery] int? courseId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var teacher = await dbContext.Teachers
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.UserId == userId.Value, cancellationToken);

        if (teacher is null)
        {
            return Ok(new
            {
                courses = Array.Empty<object>(),
                enrolledStudents = Array.Empty<object>(),
                submissions = Array.Empty<object>(),
                forumPosts = Array.Empty<object>()
            });
        }

        var assignedBatchIds = await dbContext.BatchTeachers
            .AsNoTracking()
            .Where(bt => bt.TeacherId == teacher.Id)
            .Select(bt => bt.CourseBatchId)
            .ToListAsync(cancellationToken);

        var teacherCourses = await dbContext.Courses
            .AsNoTracking()
            .Where(c => c.TeacherId == teacher.Id || c.Batches.Any(b => assignedBatchIds.Contains(b.Id)))
            .OrderBy(c => c.Title)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.CourseCode,
                c.Category,
                c.DurationWeeks
            })
            .ToListAsync(cancellationToken);

        var teacherCourseIds = teacherCourses.Select(c => c.Id).ToList();
        var targetCourseIds = courseId.HasValue && teacherCourseIds.Contains(courseId.Value)
            ? new List<int> { courseId.Value }
            : teacherCourseIds;

        var enrollments = await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => targetCourseIds.Contains(e.CourseId) && e.Student != null && e.Course != null)
            .OrderBy(e => e.Course!.Title)
            .ThenBy(e => e.Student!.FullName)
            .Select(e => new
            {
                enrollmentId = e.Id,
                courseId = e.CourseId,
                courseTitle = e.Course!.Title,
                courseCode = e.Course.CourseCode,
                courseBatchId = e.CourseBatchId,
                batchName = e.Batch != null ? e.Batch.BatchName : null,
                batchCode = e.Batch != null ? e.Batch.BatchCode : null,
                studentDbId = e.StudentId,
                studentCode = e.Student!.StudentId,
                fullName = e.Student.FullName,
                email = e.Student.Email,
                batch = e.Student.Batch,
                section = e.Student.Section,
                department = e.Student.Department,
                imagePath = e.Student.ImagePath,
                enrolledAtUtc = e.EnrolledAtUtc
            })
            .ToListAsync(cancellationToken);

        var submissions = await dbContext.ActivitySubmissions
            .AsNoTracking()
            .Where(s => s.Activity != null
                        && s.Activity.Week != null
                        && targetCourseIds.Contains(s.Activity.Week.CourseId)
                        && s.Student != null)
            .OrderByDescending(s => s.SubmittedAtUtc)
            .Select(s => new
            {
                submissionId = s.Id,
                activityId = s.WeekActivityId,
                activityTitle = s.Activity!.Title,
                activityType = s.Activity.Type.ToString(),
                courseId = s.Activity.Week!.CourseId,
                courseTitle = s.Activity.Week.Course != null ? s.Activity.Week.Course.Title : string.Empty,
                courseCode = s.Activity.Week.Course != null ? s.Activity.Week.Course.CourseCode : string.Empty,
                weekNumber = s.Activity.Week.WeekNumber,
                weekTitle = s.Activity.Week.Title,
                batchName = s.Activity.Batch != null ? s.Activity.Batch.BatchName : null,
                studentDbId = s.StudentId,
                studentCode = s.Student!.StudentId,
                studentName = s.Student.FullName,
                studentBatch = s.Student.Batch,
                studentSection = s.Student.Section,
                s.SubmissionText,
                s.AttachmentPath,
                s.ObtainedMarks,
                maxMarks = s.Activity.MaxMarks,
                s.Feedback,
                s.IsAutoEvaluated,
                s.IsEvaluated,
                s.IsPublished,
                s.SubmittedAtUtc,
                s.EvaluatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var rawForumPosts = await dbContext.ForumPosts
            .AsNoTracking()
            .Where(p => p.Activity != null
                        && p.Activity.Week != null
                        && targetCourseIds.Contains(p.Activity.Week.CourseId))
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new
            {
                postId = p.Id,
                activityId = p.WeekActivityId,
                activityTitle = p.Activity!.Title,
                courseId = p.Activity.Week!.CourseId,
                courseTitle = p.Activity.Week.Course != null ? p.Activity.Week.Course.Title : string.Empty,
                courseCode = p.Activity.Week.Course != null ? p.Activity.Week.Course.CourseCode : string.Empty,
                weekNumber = p.Activity.Week.WeekNumber,
                weekTitle = p.Activity.Week.Title,
                p.UserId,
                p.AuthorName,
                p.AuthorRole,
                p.ParentPostId,
                p.Content,
                p.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var forumUserIds = rawForumPosts.Select(p => p.UserId).Distinct().ToList();
        var studentLookup = await dbContext.Students
            .AsNoTracking()
            .Where(s => forumUserIds.Contains(s.UserId))
            .Select(s => new { s.UserId, s.StudentId, s.Batch, s.Section })
            .ToDictionaryAsync(s => s.UserId, cancellationToken);

        var forumPosts = rawForumPosts.Select(p =>
        {
            studentLookup.TryGetValue(p.UserId, out var studentInfo);
            return new
            {
                p.postId,
                p.activityId,
                p.activityTitle,
                p.courseId,
                p.courseTitle,
                p.courseCode,
                p.weekNumber,
                p.weekTitle,
                p.UserId,
                p.AuthorName,
                p.AuthorRole,
                studentCode = studentInfo?.StudentId,
                studentBatch = studentInfo?.Batch,
                studentSection = studentInfo?.Section,
                p.ParentPostId,
                p.Content,
                p.CreatedAtUtc
            };
        }).ToList();

        var courseSummaries = teacherCourses.Select(c => new
        {
            c.Id,
            c.Title,
            c.CourseCode,
            c.Category,
            c.DurationWeeks,
            enrolledCount = enrollments.Count(e => e.courseId == c.Id),
            quizSubmissionCount = submissions.Count(s => s.courseId == c.Id && s.activityType == nameof(ActivityType.Quiz)),
            assignmentSubmissionCount = submissions.Count(s => s.courseId == c.Id && s.activityType == nameof(ActivityType.Assignment)),
            otherSubmissionCount = submissions.Count(s => s.courseId == c.Id && s.activityType != nameof(ActivityType.Quiz) && s.activityType != nameof(ActivityType.Assignment)),
            forumPostCount = forumPosts.Count(p => p.courseId == c.Id)
        }).ToList();

        return Ok(new
        {
            courses = courseSummaries,
            enrolledStudents = enrollments,
            submissions,
            forumPosts
        });
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var userId) ? userId : null;
    }
}
