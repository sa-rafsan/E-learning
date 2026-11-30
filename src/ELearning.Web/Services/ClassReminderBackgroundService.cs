using System.Collections.Concurrent;
using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Web.Services;

/// <summary>
/// Checks upcoming class schedules every minute and sends a 15-minute preparation reminder
/// notification to both the assigned teacher and enrolled students.
/// </summary>
public sealed class ClassReminderBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<ClassReminderBackgroundService> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<string, byte> _sentReminders = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndNotifyAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error checking upcoming class schedule reminders.");
            }

            await timer.WaitForNextTickAsync(stoppingToken);
        }
    }

    private async Task CheckAndNotifyAsync(CancellationToken cancellationToken)
    {
        var localNow = DateTime.Now;
        var today = localNow.Date;
        var currentTime = localNow.TimeOfDay;
        var windowStart = currentTime.Add(TimeSpan.FromMinutes(14));
        var windowEnd = currentTime.Add(TimeSpan.FromMinutes(16));

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notifier = scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>();

        var upcoming = await db.ClassSchedules
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.Teacher)
            .Include(s => s.ClassStudents)
                .ThenInclude(cs => cs.Student)
            .Where(s => s.IsActive && s.DayOfWeek == localNow.DayOfWeek && s.StartTime >= windowStart && s.StartTime <= windowEnd)
            .ToListAsync(cancellationToken);

        foreach (var sched in upcoming)
        {
            var key = $"{sched.Id}_{today:yyyyMMdd}";
            if (!_sentReminders.TryAdd(key, 1))
            {
                continue;
            }

            var recipientUserIds = new HashSet<int>();
            if (sched.Teacher is { UserId: > 0 })
            {
                recipientUserIds.Add(sched.Teacher.UserId);
            }

            if (sched.ClassStudents.Count > 0)
            {
                foreach (var cs in sched.ClassStudents)
                {
                    if (cs.Student is { UserId: > 0 })
                    {
                        recipientUserIds.Add(cs.Student.UserId);
                    }
                }
            }
            else
            {
                var enrolledUserIds = await db.CourseEnrollments
                    .AsNoTracking()
                    .Where(e => e.CourseId == sched.CourseId && (!sched.CourseBatchId.HasValue || e.CourseBatchId == sched.CourseBatchId))
                    .Select(e => e.Student != null ? e.Student.UserId : 0)
                    .Where(uid => uid > 0)
                    .ToListAsync(cancellationToken);

                foreach (var uid in enrolledUserIds)
                {
                    recipientUserIds.Add(uid);
                }
            }

            if (recipientUserIds.Count == 0) continue;

            var courseTitle = sched.Course?.Title ?? "Class";
            var startFormatted = DateTime.Today.Add(sched.StartTime).ToString("hh:mm tt");
            var roomText = string.IsNullOrWhiteSpace(sched.Room) ? "" : $" (Room: {sched.Room})";
            var title = $"Class Reminder: {courseTitle} in 15 mins";
            var message = $"Your {courseTitle} class starts at {startFormatted}{roomText}. Please prepare for class.";

            var notification = new Notification
            {
                SenderId = sched.CreatedByUserId > 0 ? sched.CreatedByUserId : 1,
                NotificationTitle = title,
                NotificationMessage = message,
                NotificationType = NotificationType.General,
                TargetType = NotificationTargetType.User,
                LinkUrl = "/Schedules",
                CreatedAtUtc = DateTime.UtcNow
            };

            foreach (var uid in recipientUserIds)
            {
                notification.UserNotifications.Add(new UserNotification
                {
                    UserId = uid,
                    IsRead = false
                });
            }

            await db.Notifications.AddAsync(notification, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            foreach (var un in notification.UserNotifications)
            {
                await notifier.BroadcastNotificationAsync([un.UserId], new NotificationDto
                {
                    Id = un.Id,
                    NotificationId = notification.Id,
                    Title = title,
                    Message = message,
                    NotificationType = notification.NotificationType.ToString(),
                    TargetType = notification.TargetType.ToString(),
                    LinkUrl = notification.LinkUrl,
                    IsRead = false,
                    CreatedAtUtc = notification.CreatedAtUtc,
                    ReadAtUtc = null,
                    SenderName = "Class Reminder"
                }, cancellationToken);
            }
        }
    }
}

