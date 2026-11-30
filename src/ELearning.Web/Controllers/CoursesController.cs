using System.Security.Claims;
using ELearning.Application.DTOs;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Web.Controllers;

public class CoursesController(ICourseService courseService, ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? search, CancellationToken cancellationToken)
    {
        ViewData["SearchTerm"] = search;

        if (User.Identity?.IsAuthenticated != true)
        {
            var publicCourses = await courseService.GetPublishedCoursesAsync(search, cancellationToken);
            return View(publicCourses);
        }

        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var email = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email");
        int.TryParse(userIdStr, out var userId);

        var query = db.Courses.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchTerm = search.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var searchPattern = $"%{searchTerm}%";
            query = query.Where(course =>
                EF.Functions.Like(course.Title, searchPattern, "\\") ||
                EF.Functions.Like(course.Description, searchPattern, "\\") ||
                EF.Functions.Like(course.Instructor, searchPattern, "\\") ||
                EF.Functions.Like(course.Category, searchPattern, "\\"));
        }

        if (User.IsInRole(nameof(UserRole.Admin)))
        {
            // Admin sees all courses added in the system.
        }
        else if (User.IsInRole(nameof(UserRole.Teacher)))
        {
            var teacher = await db.Teachers.AsNoTracking()
                .FirstOrDefaultAsync(t => (userId > 0 && t.UserId == userId) || (!string.IsNullOrEmpty(email) && t.Email == email), cancellationToken);

            if (teacher is null)
            {
                ViewData["CourseImages"] = new Dictionary<int, string?>();
                return View(Array.Empty<CourseSummaryDto>());
            }

            var directCourseIds = await db.Courses.AsNoTracking()
                .Where(c => c.TeacherId == teacher.Id)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            var batchCourseIds = await db.BatchTeachers.AsNoTracking()
                .Where(bt => bt.TeacherId == teacher.Id && bt.Batch != null)
                .Select(bt => bt.Batch!.CourseId)
                .ToListAsync(cancellationToken);

            var assignedCourseIds = directCourseIds.Concat(batchCourseIds).Distinct().ToList();
            query = query.Where(c => assignedCourseIds.Contains(c.Id));
        }
        else if (User.IsInRole(nameof(UserRole.Student)))
        {
            var student = await db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => (userId > 0 && s.UserId == userId) || (!string.IsNullOrEmpty(email) && s.Email == email), cancellationToken);

            if (student is null)
            {
                ViewData["CourseImages"] = new Dictionary<int, string?>();
                return View(Array.Empty<CourseSummaryDto>());
            }

            var enrolledIds = await db.CourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == student.Id)
                .Select(e => e.CourseId)
                .Distinct()
                .ToListAsync(cancellationToken);

            query = query.Where(c => enrolledIds.Contains(c.Id));
        }
        else
        {
            query = query.Where(c => c.IsPublished);
        }

        var rows = await query
            .OrderBy(c => c.Title)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Description,
                c.Instructor,
                c.Category,
                c.DurationHours,
                LessonCount = c.Lessons.Count,
                c.ImagePath
            })
            .ToListAsync(cancellationToken);

        ViewData["CourseImages"] = rows.ToDictionary(c => c.Id, c => c.ImagePath);
        var courses = rows.Select(c => new CourseSummaryDto(
            c.Id,
            c.Title,
            c.Description,
            c.Instructor,
            c.Category,
            c.DurationHours,
            c.LessonCount)).ToList();

        return View(courses);
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var course = await courseService.GetPublishedCourseAsync(id, cancellationToken);
        if (course is null)
        {
            return NotFound();
        }

        return View(course);
    }
}
