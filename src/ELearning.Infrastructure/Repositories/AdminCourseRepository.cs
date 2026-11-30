using ELearning.Application.Interfaces.Repositories;
using ELearning.Domain.Entities;
using ELearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Infrastructure.Repositories;

public sealed class AdminCourseRepository(ApplicationDbContext dbContext) : IAdminCourseRepository
{
    public async Task<IReadOnlyList<Course>> GetCoursesWithDetailsAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Courses
            .AsNoTracking()
            .Include(c => c.Teacher)
            .Include(c => c.Enrollments)
            .Include(c => c.Batches)
            .Include(c => c.Weeks)
            .OrderByDescending(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Course?> GetCourseWithEnrollmentsAsync(
        int courseId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Courses
            .Include(c => c.Teacher)
            .Include(c => c.Enrollments)
            .Include(c => c.Batches)
            .Include(c => c.Weeks)
            .SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken);
    }

    public Task<Teacher?> GetTeacherByIdAsync(int teacherId, CancellationToken cancellationToken = default)
    {
        return dbContext.Teachers
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == teacherId, cancellationToken);
    }

    public async Task<IReadOnlyList<Teacher>> GetAllTeachersAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Teachers
            .AsNoTracking()
            .OrderBy(t => t.FullName)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Student>> GetAllStudentsAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Students
            .AsNoTracking()
            .OrderBy(s => s.StudentId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Student>> GetStudentsByIdsAsync(
        IEnumerable<int> studentIds,
        CancellationToken cancellationToken = default)
    {
        var ids = studentIds.Distinct().ToList();
        return await dbContext.Students
            .AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Student>> GetStudentsByBatchAndSectionAsync(
        string batch,
        string? section,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Students
            .AsNoTracking()
            .Where(s => s.Batch == batch);

        if (!string.IsNullOrWhiteSpace(section))
        {
            query = query.Where(s => s.Section == section);
        }

        return await query.OrderBy(s => s.StudentId).ToListAsync(cancellationToken);
    }

    public async Task AddCourseAsync(Course course, CancellationToken cancellationToken = default)
    {
        await dbContext.Courses.AddAsync(course, cancellationToken);
    }

    public Task<Course?> GetCourseByIdForDeleteAsync(int courseId, CancellationToken cancellationToken = default)
    {
        return dbContext.Courses
            .SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken);
    }

    public async Task<string?> GetCourseDependencyReasonAsync(int courseId, CancellationToken cancellationToken = default)
    {
        var reasons = new List<string>();

        if (await dbContext.CourseEnrollments.AnyAsync(e => e.CourseId == courseId, cancellationToken))
            reasons.Add("enrolled students");

        if (await dbContext.CourseBatches.AnyAsync(b => b.CourseId == courseId, cancellationToken))
            reasons.Add("batches");

        if (await dbContext.AttendanceSessions.AnyAsync(s => s.CourseId == courseId, cancellationToken))
            reasons.Add("attendance sessions");

        if (await dbContext.Lessons.AnyAsync(l => l.CourseId == courseId, cancellationToken))
            reasons.Add("lessons");

        var hasWeekContent =
            await dbContext.WeekTopics.AnyAsync(t => t.Week != null && t.Week.CourseId == courseId, cancellationToken) ||
            await dbContext.WeekMaterials.AnyAsync(m => m.Week != null && m.Week.CourseId == courseId, cancellationToken) ||
            await dbContext.WeekActivities.AnyAsync(a => a.Week != null && a.Week.CourseId == courseId, cancellationToken);

        if (hasWeekContent)
            reasons.Add("weekly topics/materials/activities");

        return reasons.Count > 0 ? string.Join(", ", reasons) : null;
    }

    public void RemoveCourse(Course course)
    {
        dbContext.Courses.Remove(course);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}

