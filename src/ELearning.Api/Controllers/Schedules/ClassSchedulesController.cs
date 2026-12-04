using System.Security.Claims;
using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Api.Controllers.Schedules;

[ApiController]
[Authorize]
[Route("api/schedules")]
public sealed class ClassSchedulesController(
    ApplicationDbContext dbContext,
    IRealtimeNotifier realtimeNotifier) : ControllerBase
{
    public sealed record SaveClassScheduleRequest(
        int CourseId,
        int? CourseBatchId,
        int? TeacherId,
        DayOfWeek DayOfWeek,
        string StartTime,
        string EndTime,
        string? Section,
        string? Room,
        string? Notes,
        List<int>? StudentIds,
        int? MasterBatchId = null,
        List<DayOfWeek>? DaysOfWeek = null);

    [HttpGet]
    public async Task<IActionResult> GetSchedules(CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var query = dbContext.ClassSchedules
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Course)
            .Include(s => s.Batch)
            .Include(s => s.Teacher)
            .Include(s => s.ClassStudents)
            .ThenInclude(cs => cs.Student)
            .Where(s => s.IsActive);

        if (role.Value == UserRole.Teacher)
        {
            var teacher = await dbContext.Teachers.AsNoTracking()
                .SingleOrDefaultAsync(t => t.UserId == userId.Value, cancellationToken);
            if (teacher is null) return Ok(Array.Empty<object>());

            var assignedBatchIds = await dbContext.BatchTeachers.AsNoTracking()
                .Where(bt => bt.TeacherId == teacher.Id)
                .Select(bt => bt.CourseBatchId)
                .ToListAsync(cancellationToken);

            query = query.Where(s =>
                s.TeacherId == teacher.Id ||
                (s.Course != null && s.Course.TeacherId == teacher.Id) ||
                (s.CourseBatchId.HasValue && assignedBatchIds.Contains(s.CourseBatchId.Value)));
        }
        else if (role.Value == UserRole.Student)
        {
            var student = await dbContext.Students.AsNoTracking()
                .SingleOrDefaultAsync(s => s.UserId == userId.Value, cancellationToken);
            if (student is null) return Ok(Array.Empty<object>());

            var enrolledCourses = await dbContext.CourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == student.Id)
                .Select(e => new { e.CourseId, e.CourseBatchId })
                .ToListAsync(cancellationToken);

            var courseIds = enrolledCourses.Select(x => x.CourseId).Distinct().ToList();
            var batchIds = enrolledCourses.Where(x => x.CourseBatchId.HasValue).Select(x => x.CourseBatchId!.Value).Distinct().ToList();

            query = query.Where(s =>
                s.ClassStudents.Any(cs => cs.StudentId == student.Id) ||
                (!s.ClassStudents.Any() && courseIds.Contains(s.CourseId) &&
                 (!s.CourseBatchId.HasValue || batchIds.Contains(s.CourseBatchId.Value))));
        }

        var items = await query
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .ToListAsync(cancellationToken);

        var result = items.Select(s => new
        {
            s.Id,
            s.CourseId,
            courseTitle = s.Course?.Title ?? string.Empty,
            courseCode = s.Course?.CourseCode ?? string.Empty,
            s.CourseBatchId,
            batchName = s.Batch?.BatchName,
            s.TeacherId,
            teacherName = s.Teacher?.FullName ?? s.Course?.Instructor ?? "TBA",
            dayOfWeek = (int)s.DayOfWeek,
            dayName = s.DayOfWeek.ToString(),
            startTime = s.StartTime.ToString(@"hh\:mm"),
            endTime = s.EndTime.ToString(@"hh\:mm"),
            s.Section,
            s.Room,
            s.Notes,
            studentIds = s.ClassStudents.Select(cs => cs.StudentId).ToList(),
            studentsCount = s.ClassStudents.Count,
            students = s.ClassStudents.Where(cs => cs.Student != null).Select(cs => new
            {
                id = cs.StudentId,
                studentCode = cs.Student!.StudentId,
                fullName = cs.Student.FullName,
                batch = cs.Student.Batch,
                section = cs.Student.Section
            }).ToList()
        }).ToList();

        return Ok(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Teacher)}")]
    [HttpGet("options")]
    public async Task<IActionResult> GetScheduleOptions(CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var courses = await dbContext.Courses.AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new { c.Id, c.Title, c.CourseCode, c.TeacherId })
            .ToListAsync(cancellationToken);

        var rawCourseBatches = await dbContext.CourseBatches.AsNoTracking()
            .AsSplitQuery()
            .Include(b => b.MasterBatch)
            .Include(b => b.BatchTeachers)
            .Include(b => b.BatchSections)
                .ThenInclude(bs => bs.MasterSection)
            .Where(b => b.Status == BatchStatus.Active)
            .OrderBy(b => b.BatchName)
            .ToListAsync(cancellationToken);

        var masterBatchRows = await dbContext.MasterBatches.AsNoTracking()
            .OrderBy(mb => mb.Name)
            .ToListAsync(cancellationToken);

        var masterBatches = masterBatchRows.Select(mb => new
        {
            mb.Id,
            mb.Name,
            mb.Code,
            sections = (mb.Sections ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray()
        }).ToList();

        var masterBatchMap = masterBatchRows.ToDictionary(mb => mb.Id);

        var batches = rawCourseBatches.Select(b =>
        {
            var linkedSecs = b.BatchSections
                .Where(bs => bs.MasterSection != null && !string.IsNullOrWhiteSpace(bs.MasterSection.Name))
                .Select(bs => bs.MasterSection!.Name.Trim())
                .ToList();

            var mb = b.MasterBatch ?? (b.MasterBatchId.HasValue && masterBatchMap.TryGetValue(b.MasterBatchId.Value, out var foundMb) ? foundMb : null);
            if (mb == null)
            {
                mb = masterBatchRows.FirstOrDefault(x =>
                    string.Equals(x.Code, b.BatchCode, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(x.Name, b.BatchName, StringComparison.OrdinalIgnoreCase));
            }

            if (linkedSecs.Count == 0 && mb != null && !string.IsNullOrWhiteSpace(mb.Sections))
            {
                linkedSecs = mb.Sections
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList();
            }

            return new
            {
                b.Id,
                b.CourseId,
                b.MasterBatchId,
                b.BatchName,
                b.BatchCode,
                teacherId = b.BatchTeachers
                    .Select(bt => (int?)bt.TeacherId)
                    .FirstOrDefault(),
                sections = linkedSecs.Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            };
        }).ToList();

        var teachers = await dbContext.Teachers.AsNoTracking()
            .OrderBy(t => t.FullName)
            .Select(t => new { t.Id, t.FullName, t.Department })
            .ToListAsync(cancellationToken);

        var students = await dbContext.Students.AsNoTracking()
            .OrderBy(s => s.FullName)
            .Select(s => new { s.Id, s.StudentId, s.FullName, s.Batch, s.Section })
            .ToListAsync(cancellationToken);

        var masterSections = await dbContext.MasterSections.AsNoTracking()
            .Select(s => s.Name)
            .ToListAsync(cancellationToken);

        var sections = masterSections
            .Concat(students.Where(s => !string.IsNullOrWhiteSpace(s.Section)).Select(s => s.Section!))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s)
            .ToList();

        var batchSections = await dbContext.CourseBatchSections.AsNoTracking()
            .Where(bs => bs.MasterSection != null)
            .Select(bs => new { bs.CourseBatchId, sectionName = bs.MasterSection!.Name })
            .ToListAsync(cancellationToken);

        var enrollments = await dbContext.CourseEnrollments.AsNoTracking()
            .Select(e => new { e.CourseId, e.CourseBatchId, e.StudentId })
            .ToListAsync(cancellationToken);

        return Ok(new { courses, batches, masterBatches, teachers, students, sections, batchSections, enrollments });
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPost]
    public async Task<IActionResult> CreateSchedule(
        [FromBody] SaveClassScheduleRequest req,
        CancellationToken cancellationToken)
    {
        var (userId, _) = GetIdentity();
        if (!userId.HasValue) return Unauthorized();

        if (req.CourseId <= 0 || !TimeSpan.TryParse(req.StartTime, out var start) || !TimeSpan.TryParse(req.EndTime, out var end))
        {
            return BadRequest(new { message = "Course, Start Time, and End Time are required." });
        }

        if (end <= start)
        {
            return BadRequest(new { message = "End Time must be after Start Time." });
        }

        var course = await dbContext.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == req.CourseId, cancellationToken);
        if (course is null) return NotFound(new { message = "Course not found." });

        var resolvedBatchId = await ResolveOrCreateCourseBatchIdAsync(req.CourseId, req.CourseBatchId, req.MasterBatchId, cancellationToken);

        var daysToCreate = (req.DaysOfWeek is { Count: > 0 } ? req.DaysOfWeek : [req.DayOfWeek])
            .Distinct()
            .ToList();

        var now = DateTime.UtcNow;
        var normalizedSection = string.IsNullOrWhiteSpace(req.Section) ? null : req.Section.Trim().ToUpperInvariant();
        var studentIds = await ResolveClassStudentIdsAsync(req.CourseId, resolvedBatchId, normalizedSection, req.StudentIds, cancellationToken);

        var createdSchedules = new List<ClassSchedule>(daysToCreate.Count);
        foreach (var day in daysToCreate)
        {
            var schedule = new ClassSchedule
            {
                CourseId = req.CourseId,
                CourseBatchId = resolvedBatchId,
                TeacherId = req.TeacherId ?? course.TeacherId,
                DayOfWeek = day,
                StartTime = start,
                EndTime = end,
                Section = normalizedSection,
                Room = string.IsNullOrWhiteSpace(req.Room) ? null : req.Room.Trim(),
                Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
                IsActive = true,
                CreatedByUserId = userId.Value,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            foreach (var sid in studentIds)
            {
                schedule.ClassStudents.Add(new ClassScheduleStudent
                {
                    StudentId = sid,
                    AssignedAtUtc = now
                });
            }

            createdSchedules.Add(schedule);
        }

        await dbContext.ClassSchedules.AddRangeAsync(createdSchedules, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var schedule in createdSchedules)
        {
            await NotifyClassStudentsAsync(
                userId.Value,
                schedule,
                course.Title,
                studentIds,
                isUpdate: false,
                cancellationToken);
        }

        return StatusCode(201, new
        {
            id = createdSchedules[0].Id,
            count = createdSchedules.Count,
            message = createdSchedules.Count > 1
                ? $"{createdSchedules.Count} class schedules created and students notified."
                : "Class schedule created and students notified."
        });
    }

    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Teacher)}")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateSchedule(
        int id,
        [FromBody] SaveClassScheduleRequest req,
        CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var schedule = await dbContext.ClassSchedules
            .Include(s => s.Course)
            .Include(s => s.ClassStudents)
            .SingleOrDefaultAsync(s => s.Id == id && s.IsActive, cancellationToken);

        if (schedule is null) return NotFound(new { message = "Schedule not found." });

        if (!TimeSpan.TryParse(req.StartTime, out var start) || !TimeSpan.TryParse(req.EndTime, out var end) || end <= start)
        {
            return BadRequest(new { message = "Valid Start Time and End Time (after Start Time) are required." });
        }

        if (role.Value == UserRole.Teacher)
        {
            var teacher = await dbContext.Teachers.AsNoTracking().SingleOrDefaultAsync(t => t.UserId == userId.Value, cancellationToken);
            if (teacher is null) return Forbid();

            var assignedBatchIds = await dbContext.BatchTeachers.AsNoTracking()
                .Where(bt => bt.TeacherId == teacher.Id)
                .Select(bt => bt.CourseBatchId)
                .ToListAsync(cancellationToken);

            var isAllowed = schedule.TeacherId == teacher.Id
                            || (schedule.Course != null && schedule.Course.TeacherId == teacher.Id)
                            || (schedule.CourseBatchId.HasValue && assignedBatchIds.Contains(schedule.CourseBatchId.Value));

            if (!isAllowed) return Forbid();
        }

        schedule.DayOfWeek = req.DayOfWeek;
        schedule.StartTime = start;
        schedule.EndTime = end;
        schedule.Room = string.IsNullOrWhiteSpace(req.Room) ? null : req.Room.Trim();
        schedule.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
        schedule.UpdatedAtUtc = DateTime.UtcNow;

        if (role.Value == UserRole.Admin)
        {
            schedule.CourseBatchId = await ResolveOrCreateCourseBatchIdAsync(schedule.CourseId, req.CourseBatchId, req.MasterBatchId, cancellationToken);
            schedule.TeacherId = req.TeacherId ?? schedule.TeacherId;
            schedule.Section = string.IsNullOrWhiteSpace(req.Section) ? null : req.Section.Trim().ToUpperInvariant();

            if (req.StudentIds is not null)
            {
                schedule.ClassStudents.Clear();
                foreach (var sid in req.StudentIds.Where(x => x > 0).Distinct())
                {
                    schedule.ClassStudents.Add(new ClassScheduleStudent { StudentId = sid, AssignedAtUtc = DateTime.UtcNow });
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var targetStudentIds = schedule.ClassStudents.Select(cs => cs.StudentId).ToList();
        if (targetStudentIds.Count == 0)
        {
            targetStudentIds = await ResolveClassStudentIdsAsync(schedule.CourseId, schedule.CourseBatchId, schedule.Section, null, cancellationToken);
        }

        await NotifyClassStudentsAsync(
            userId.Value,
            schedule,
            schedule.Course?.Title ?? "Course",
            targetStudentIds,
            isUpdate: true,
            cancellationToken);

        return Ok(new { message = "Class schedule updated and students notified." });
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteSchedule(int id, CancellationToken cancellationToken)
    {
        var schedule = await dbContext.ClassSchedules.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (schedule is null) return NotFound();

        dbContext.ClassSchedules.Remove(schedule);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new { message = "Class schedule removed." });
    }

    private async Task<int?> ResolveOrCreateCourseBatchIdAsync(
        int courseId,
        int? courseBatchId,
        int? masterBatchId,
        CancellationToken cancellationToken)
    {
        if (courseBatchId is > 0) return courseBatchId;
        if (masterBatchId is not > 0) return null;

        var existing = await dbContext.CourseBatches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.CourseId == courseId && b.MasterBatchId == masterBatchId.Value, cancellationToken);
        if (existing is not null) return existing.Id;

        var mb = await dbContext.MasterBatches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == masterBatchId.Value, cancellationToken);
        if (mb is null) return null;

        var code = mb.Code.Trim().ToUpperInvariant();
        var byCode = await dbContext.CourseBatches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.CourseId == courseId && b.BatchCode == code, cancellationToken);
        if (byCode is not null) return byCode.Id;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var created = new CourseBatch
        {
            CourseId = courseId,
            MasterBatchId = mb.Id,
            BatchName = mb.Name.Trim(),
            BatchCode = code,
            StartDate = today,
            EndDate = today.AddMonths(4),
            Status = BatchStatus.Active,
            CreatedAtUtc = DateTime.UtcNow
        };

        await dbContext.CourseBatches.AddAsync(created, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return created.Id;
    }

    private async Task<List<int>> ResolveClassStudentIdsAsync(
        int courseId,
        int? batchId,
        string? section,
        List<int>? explicitStudentIds,
        CancellationToken cancellationToken)
    {
        if (explicitStudentIds is { Count: > 0 })
        {
            return explicitStudentIds.Where(id => id > 0).Distinct().ToList();
        }

        var query = dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => e.CourseId == courseId && e.Student != null);

        if (batchId.HasValue)
        {
            query = query.Where(e => e.CourseBatchId == batchId.Value);
        }

        if (!string.IsNullOrWhiteSpace(section))
        {
            var normalizedSec = section.Trim().ToUpperInvariant();
            query = query.Where(e => e.Student!.Section != null && e.Student.Section.ToUpper() == normalizedSec);
        }

        var enrolledIds = await query.Select(e => e.StudentId).Distinct().ToListAsync(cancellationToken);
        if (enrolledIds.Count > 0 || !batchId.HasValue)
        {
            return enrolledIds;
        }

        var batch = await dbContext.CourseBatches.AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == batchId.Value, cancellationToken);
        if (batch is null) return [];

        var batchName = batch.BatchName.Trim().ToUpperInvariant();
        var batchCode = batch.BatchCode.Trim().ToUpperInvariant();
        var stuQuery = dbContext.Students.AsNoTracking()
            .Where(s => s.Batch != null && (s.Batch.ToUpper() == batchName || s.Batch.ToUpper() == batchCode));

        if (!string.IsNullOrWhiteSpace(section))
        {
            var normalizedSec = section.Trim().ToUpperInvariant();
            stuQuery = stuQuery.Where(s => s.Section != null && s.Section.ToUpper() == normalizedSec);
        }

        return await stuQuery.Select(s => s.Id).Distinct().ToListAsync(cancellationToken);
    }

    private async Task NotifyClassStudentsAsync(
        int senderUserId,
        ClassSchedule schedule,
        string courseTitle,
        IReadOnlyCollection<int> studentDbIds,
        bool isUpdate,
        CancellationToken cancellationToken)
    {
        if (studentDbIds.Count == 0) return;

        var recipientUserIds = await dbContext.Students
            .AsNoTracking()
            .Where(s => studentDbIds.Contains(s.Id))
            .Select(s => s.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (recipientUserIds.Count == 0) return;

        var now = DateTime.UtcNow;
        var title = isUpdate
            ? $"Class Schedule Updated: {courseTitle}"
            : $"New Class Scheduled: {courseTitle}";
        var roomText = string.IsNullOrWhiteSpace(schedule.Room) ? "" : $" in {schedule.Room}";
        var msg = $"{schedule.DayOfWeek} at {schedule.StartTime:hh\\:mm} - {schedule.EndTime:hh\\:mm}{roomText}.";

        var notif = new Notification
        {
            SenderId = senderUserId,
            NotificationTitle = title,
            NotificationMessage = msg,
            NotificationType = NotificationType.Announcement,
            TargetType = NotificationTargetType.Course,
            TargetId = schedule.CourseId,
            LinkUrl = "/Schedules",
            CreatedAtUtc = now,
            UserNotifications = recipientUserIds.Select(uid => new UserNotification
            {
                UserId = uid,
                IsRead = false
            }).ToList()
        };

        await dbContext.Notifications.AddAsync(notif, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var sender = await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == senderUserId, cancellationToken);
        var senderName = sender?.FullName ?? "Academic Portal";

        foreach (var un in notif.UserNotifications)
        {
            await realtimeNotifier.BroadcastNotificationAsync([un.UserId], new NotificationDto
            {
                Id = un.Id,
                NotificationId = notif.Id,
                Title = notif.NotificationTitle,
                Message = notif.NotificationMessage,
                NotificationType = notif.NotificationType.ToString(),
                TargetType = notif.TargetType.ToString(),
                LinkUrl = notif.LinkUrl,
                IsRead = false,
                CreatedAtUtc = now,
                SenderName = senderName
            }, cancellationToken);
        }
    }

    private (int? UserId, UserRole? Role) GetIdentity()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var roleClaim = User.FindFirstValue(ClaimTypes.Role);
        int? userId = int.TryParse(idClaim, out var parsed) ? parsed : null;
        UserRole? role = Enum.TryParse<UserRole>(roleClaim, out var parsedRole) ? parsedRole : null;
        return (userId, role);
    }
}
