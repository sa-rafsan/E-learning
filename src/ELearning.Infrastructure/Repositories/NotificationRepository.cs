using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Repositories;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Infrastructure.Repositories;

public sealed class NotificationRepository(ApplicationDbContext dbContext) : INotificationRepository
{
    public async Task<IReadOnlyList<UserNotification>> GetUserNotificationsAsync(
        int userId,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.UserNotifications
            .AsNoTracking()
            .Include(un => un.Notification)
            .Where(un => un.UserId == userId)
            .OrderByDescending(un => un.Notification!.CreatedAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public Task<int> GetUnreadCountAsync(int userId, CancellationToken cancellationToken = default)
    {
        return dbContext.UserNotifications
            .AsNoTracking()
            .CountAsync(un => un.UserId == userId && !un.IsRead, cancellationToken);
    }

    public async Task<IReadOnlyList<Notification>> GetSentNotificationsAsync(
        int senderUserId,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.SenderId == senderUserId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public Task<UserNotification?> GetUserNotificationAsync(
        int userId,
        int userNotificationId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserNotifications
            .SingleOrDefaultAsync(un => un.Id == userNotificationId && un.UserId == userId, cancellationToken);
    }

    public async Task<int> MarkAllAsReadAsync(
        int userId,
        DateTime readAtUtc,
        CancellationToken cancellationToken = default)
    {
        var unread = await dbContext.UserNotifications
            .Where(un => un.UserId == userId && !un.IsRead)
            .ToListAsync(cancellationToken);

        foreach (var item in unread)
        {
            item.IsRead = true;
            item.ReadAtUtc = readAtUtc;
        }

        if (unread.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return unread.Count;
    }

    public async Task<IReadOnlyList<int>> ResolveTargetUserIdsAsync(
        NotificationTargetType targetType,
        int? targetId,
        CancellationToken cancellationToken = default)
    {
        return targetType switch
        {
            NotificationTargetType.AllStudents => await dbContext.Users.AsNoTracking()
                .Where(u => u.Role == UserRole.Student && u.Status == UserStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken),

            NotificationTargetType.AllTeachers => await dbContext.Users.AsNoTracking()
                .Where(u => u.Role == UserRole.Teacher && u.Status == UserStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken),

            NotificationTargetType.Course when targetId.HasValue => await dbContext.CourseEnrollments.AsNoTracking()
                .Where(e => e.CourseId == targetId.Value && e.Student != null)
                .Select(e => e.Student!.UserId)
                .Distinct()
                .ToListAsync(cancellationToken),

            NotificationTargetType.Batch when targetId.HasValue => await dbContext.CourseEnrollments.AsNoTracking()
                .Where(e => e.CourseBatchId == targetId.Value && e.Student != null)
                .Select(e => e.Student!.UserId)
                .Distinct()
                .ToListAsync(cancellationToken),

            NotificationTargetType.User when targetId.HasValue => await dbContext.Users.AsNoTracking()
                .Where(u => u.Id == targetId.Value && u.Status == UserStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken),

            _ => []
        };
    }

    public async Task<IReadOnlyList<TargetOptionDto>> GetAllCoursesAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Courses.AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new TargetOptionDto
            {
                Id = c.Id,
                Label = string.IsNullOrWhiteSpace(c.CourseCode) ? c.Title : $"{c.CourseCode} - {c.Title}",
                Secondary = c.CourseCode,
                Count = c.Enrollments.Count
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TargetOptionDto>> GetAllBatchesAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.CourseBatches.AsNoTracking()
            .Where(b => b.Status == BatchStatus.Active)
            .OrderBy(b => b.BatchName)
            .Select(b => new TargetOptionDto
            {
                Id = b.Id,
                Label = b.Course != null ? $"{b.BatchName} ({b.Course.CourseCode})" : b.BatchName,
                Secondary = b.Course != null ? $"{b.Course.CourseCode} • {b.BatchCode}" : b.BatchCode,
                Count = b.Enrollments.Count
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ContactDto>> GetAllActiveUsersByRoleAsync(
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Users.AsNoTracking()
            .Where(u => u.Role == role && u.Status == UserStatus.Active)
            .OrderBy(u => u.FullName)
            .Select(u => new ContactDto
            {
                UserId = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Role = role.ToString()
            })
            .ToListAsync(cancellationToken);
    }

    public async Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken = default)
    {
        await dbContext.Notifications.AddAsync(notification, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
