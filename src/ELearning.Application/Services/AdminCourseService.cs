using ELearning.Application.Common;
using ELearning.Application.DTOs;
using ELearning.Application.Interfaces.Repositories;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Entities;
using FluentValidation;

namespace ELearning.Application.Services;

public sealed class AdminCourseService(
    IAdminCourseRepository courseRepository,
    IValidator<CreateCourseDto> createValidator) : IAdminCourseService
{
    public async Task<ServiceResult<IReadOnlyList<AdminCourseDto>>> GetCoursesAsync(
        CancellationToken cancellationToken = default)
    {
        var courses = await courseRepository.GetCoursesWithDetailsAsync(cancellationToken);
        return ServiceResult<IReadOnlyList<AdminCourseDto>>.Ok(courses.Select(MapToDto).ToList());
    }

    public async Task<ServiceResult<AdminCourseDto>> GetCourseByIdAsync(
        int courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await courseRepository.GetCourseWithEnrollmentsAsync(courseId, cancellationToken);
        if (course is null)
        {
            return ServiceResult<AdminCourseDto>.Fail("Course not found.", 404);
        }

        return ServiceResult<AdminCourseDto>.Ok(MapToDto(course));
    }

    public async Task<ServiceResult<AdminCourseDto>> CreateCourseAsync(
        CreateCourseDto dto,
        CancellationToken cancellationToken = default)
    {
        var validation = await createValidator.ValidateAsync(dto, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            return ServiceResult<AdminCourseDto>.Fail("Validation failed.", 400, errors);
        }

        Teacher? teacher = null;
        if (dto.TeacherId.HasValue && dto.TeacherId.Value > 0)
        {
            teacher = await courseRepository.GetTeacherByIdAsync(dto.TeacherId.Value, cancellationToken);
            if (teacher is null)
            {
                return ServiceResult<AdminCourseDto>.Fail("Selected teacher not found.", 404);
            }
        }

        var weeksCount = Math.Clamp(dto.DurationWeeks, 1, 52);
        var courseCode = string.IsNullOrWhiteSpace(dto.CourseCode)
            ? $"CRS-{DateTime.UtcNow:yyMMddHHmm}"
            : dto.CourseCode.Trim().ToUpperInvariant();

        var course = new Course
        {
            Title = dto.Title.Trim(),
            CourseCode = courseCode,
            Description = dto.Description.Trim(),
            Category = dto.Category.Trim(),
            DurationHours = dto.DurationHours,
            DurationWeeks = weeksCount,
            Status = dto.Status,
            IsPublished = dto.IsPublished,
            TeacherId = teacher?.Id,
            Instructor = teacher?.FullName ?? "TBA",
            ImagePath = string.IsNullOrWhiteSpace(dto.ImagePath) ? null : dto.ImagePath.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        for (var w = 1; w <= weeksCount; w++)
        {
            course.Weeks.Add(new CourseWeek
            {
                WeekNumber = w,
                Title = $"Week {w:D2}",
                AssignedTeacherId = teacher?.Id
            });
        }

        await courseRepository.AddCourseAsync(course, cancellationToken);
        await courseRepository.SaveChangesAsync(cancellationToken);

        course.Teacher = teacher;
        return ServiceResult<AdminCourseDto>.Ok(MapToDto(course), 201);
    }

    public async Task<ServiceResult<AdminCourseDto>> UpdateCourseAsync(
        int courseId,
        CreateCourseDto dto,
        CancellationToken cancellationToken = default)
    {
        var validation = await createValidator.ValidateAsync(dto, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            return ServiceResult<AdminCourseDto>.Fail("Validation failed.", 400, errors);
        }

        var course = await courseRepository.GetCourseWithEnrollmentsAsync(courseId, cancellationToken);
        if (course is null)
        {
            return ServiceResult<AdminCourseDto>.Fail("Course not found.", 404);
        }

        Teacher? teacher = null;
        if (dto.TeacherId.HasValue && dto.TeacherId.Value > 0)
        {
            teacher = await courseRepository.GetTeacherByIdAsync(dto.TeacherId.Value, cancellationToken);
            if (teacher is null)
            {
                return ServiceResult<AdminCourseDto>.Fail("Selected teacher not found.", 404);
            }
        }

        var weeksCount = Math.Clamp(dto.DurationWeeks, 1, 52);
        course.Title = dto.Title.Trim();
        if (!string.IsNullOrWhiteSpace(dto.CourseCode))
        {
            course.CourseCode = dto.CourseCode.Trim().ToUpperInvariant();
        }
        course.Description = dto.Description.Trim();
        course.Category = dto.Category.Trim();
        course.DurationHours = dto.DurationHours;
        course.DurationWeeks = weeksCount;
        course.Status = dto.Status;
        course.IsPublished = dto.IsPublished;
        course.TeacherId = teacher?.Id;
        course.Instructor = teacher?.FullName ?? "TBA";
        if (!string.IsNullOrWhiteSpace(dto.ImagePath))
        {
            course.ImagePath = dto.ImagePath.Trim();
        }

        var existingWeekNumbers = course.Weeks.Select(w => w.WeekNumber).ToHashSet();
        for (var w = 1; w <= weeksCount; w++)
        {
            if (!existingWeekNumbers.Contains(w))
            {
                course.Weeks.Add(new CourseWeek
                {
                    CourseId = course.Id,
                    WeekNumber = w,
                    Title = $"Week {w:D2}",
                    AssignedTeacherId = teacher?.Id
                });
            }
        }

        await courseRepository.SaveChangesAsync(cancellationToken);
        course.Teacher = teacher;
        return ServiceResult<AdminCourseDto>.Ok(MapToDto(course));
    }

    public async Task<ServiceResult<AdminCourseDto>> AssignTeacherAsync(
        int courseId,
        AssignCourseTeacherDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto.TeacherId <= 0)
        {
            return ServiceResult<AdminCourseDto>.Fail("Please select a valid teacher.", 400);
        }

        var course = await courseRepository.GetCourseWithEnrollmentsAsync(courseId, cancellationToken);
        if (course is null)
        {
            return ServiceResult<AdminCourseDto>.Fail("Course not found.", 404);
        }

        var teacher = await courseRepository.GetTeacherByIdAsync(dto.TeacherId, cancellationToken);
        if (teacher is null)
        {
            return ServiceResult<AdminCourseDto>.Fail("Teacher not found.", 404);
        }

        course.TeacherId = teacher.Id;
        course.Instructor = teacher.FullName;
        await courseRepository.SaveChangesAsync(cancellationToken);

        course.Teacher = teacher;
        return ServiceResult<AdminCourseDto>.Ok(MapToDto(course));
    }

    public async Task<ServiceResult<AdminCourseDto>> AssignStudentsAsync(
        int courseId,
        AssignCourseStudentsDto dto,
        CancellationToken cancellationToken = default)
    {
        var course = await courseRepository.GetCourseWithEnrollmentsAsync(courseId, cancellationToken);
        if (course is null)
        {
            return ServiceResult<AdminCourseDto>.Fail("Course not found.", 404);
        }

        var targetStudents = new List<Student>();

        if (!string.IsNullOrWhiteSpace(dto.Batch))
        {
            var batchStudents = await courseRepository.GetStudentsByBatchAndSectionAsync(
                dto.Batch.Trim(),
                string.IsNullOrWhiteSpace(dto.Section) ? null : dto.Section.Trim().ToUpperInvariant(),
                cancellationToken);
            targetStudents.AddRange(batchStudents);
        }

        if (dto.StudentIds is { Count: > 0 })
        {
            var selected = await courseRepository.GetStudentsByIdsAsync(dto.StudentIds, cancellationToken);
            targetStudents.AddRange(selected);
        }

        var distinctStudents = targetStudents
            .GroupBy(s => s.Id)
            .Select(g => g.First())
            .ToList();

        if (distinctStudents.Count == 0)
        {
            return ServiceResult<AdminCourseDto>.Fail(
                "Please select at least one student or a valid batch/section.",
                400);
        }

        var existingIds = course.Enrollments.Select(e => e.StudentId).ToHashSet();
        var now = DateTime.UtcNow;

        foreach (var student in distinctStudents)
        {
            if (!existingIds.Contains(student.Id))
            {
                course.Enrollments.Add(new CourseEnrollment
                {
                    CourseId = course.Id,
                    StudentId = student.Id,
                    EnrolledAtUtc = now
                });
            }
        }

        await courseRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<AdminCourseDto>.Ok(MapToDto(course));
    }

    public async Task<ServiceResult<object>> DeleteCourseAsync(
        int courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await courseRepository.GetCourseByIdForDeleteAsync(courseId, cancellationToken);
        if (course is null)
        {
            return ServiceResult<object>.Fail("Course not found.", 404);
        }

        var dependencyReason = await courseRepository.GetCourseDependencyReasonAsync(courseId, cancellationToken);
        if (!string.IsNullOrEmpty(dependencyReason))
        {
            return ServiceResult<object>.Fail(
                $"Cannot delete course '{course.Title}' because it has existing dependencies: {dependencyReason}.",
                400);
        }

        courseRepository.RemoveCourse(course);
        await courseRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<object>.Ok(new { message = $"Course '{course.Title}' deleted successfully." });
    }

    public Task<IReadOnlyList<Teacher>> GetTeacherOptionsAsync(CancellationToken cancellationToken = default)
    {
        return courseRepository.GetAllTeachersAsync(cancellationToken);
    }

    public Task<IReadOnlyList<Student>> GetStudentOptionsAsync(CancellationToken cancellationToken = default)
    {
        return courseRepository.GetAllStudentsAsync(cancellationToken);
    }

    private static AdminCourseDto MapToDto(Course course) => new()
    {
        Id = course.Id,
        Title = course.Title,
        CourseCode = course.CourseCode,
        Description = course.Description,
        Category = course.Category,
        DurationHours = course.DurationHours,
        DurationWeeks = course.DurationWeeks,
        Status = course.Status.ToString(),
        IsPublished = course.IsPublished,
        TeacherId = course.TeacherId,
        TeacherName = course.Teacher?.FullName ?? course.Instructor,
        ImagePath = course.ImagePath,
        EnrolledStudentsCount = course.Enrollments.Count,
        BatchesCount = course.Batches.Count,
        WeeksCount = course.Weeks.Count,
        EnrolledStudentIds = course.Enrollments.Select(e => e.StudentId).ToList()
    };
}

