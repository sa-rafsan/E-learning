using ELearning.Application.Common;
using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Repositories;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;

namespace ELearning.Application.Services;

public sealed class NotificationService(
    INotificationRepository notificationRepository,
    IMessagingRepository messagingRepository,
    IRealtimeNotifier realtimeNotifier) : INotificationService
{
    public async Task<ServiceResult<object>> GetMyNotificationsAsync(
        int userId,
        int take = 40,
        CancellationToken cancellationToken = default)
    {
        var list = await notificationRepository.GetUserNotificationsAsync(userId, Math.Clamp(take, 5, 100), cancellationToken);
        var unreadCount = await notificationRepository.GetUnreadCountAsync(userId, cancellationToken);

        var senderIds = list.Where(x => x.Notification != null).Select(x => x.Notification!.SenderId).Distinct().ToList();
        var userMap = await messagingRepository.GetUserInfoMapAsync(senderIds, cancellationToken);

        var items = list.Select(un =>
        {
            var n = un.Notification!;
            var senderName = n.NotificationType == NotificationType.SupportReply
                ? "Platform Support"
                : (userMap.TryGetValue(n.SenderId, out var info) ? info.FullName : "System");

            return new NotificationDto
            {
                Id = un.Id,
                NotificationId = n.Id,
                Title = n.NotificationTitle,
                Message = n.NotificationMessage,
                NotificationType = n.NotificationType.ToString(),
                TargetType = n.TargetType.ToString(),
                LinkUrl = n.LinkUrl,
                IsRead = un.IsRead,
                CreatedAtUtc = n.CreatedAtUtc,
                ReadAtUtc = un.ReadAtUtc,
                SenderName = senderName
            };
        }).ToList();

        return ServiceResult<object>.Ok(new { unreadCount, items });
    }

    public async Task<ServiceResult<ContactsOverviewDto>> GetNotificationTargetsAsync(
        int userId,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        if (role == UserRole.Admin)
        {
            return ServiceResult<ContactsOverviewDto>.Ok(new ContactsOverviewDto
            {
                Contacts = await notificationRepository.GetAllActiveUsersByRoleAsync(UserRole.Student, cancellationToken),
                Teachers = await notificationRepository.GetAllActiveUsersByRoleAsync(UserRole.Teacher, cancellationToken),
                Courses = await notificationRepository.GetAllCoursesAsync(cancellationToken),
                Batches = await notificationRepository.GetAllBatchesAsync(cancellationToken)
            });
        }

        if (role == UserRole.Teacher)
        {
            return ServiceResult<ContactsOverviewDto>.Ok(new ContactsOverviewDto
            {
                Contacts = await messagingRepository.GetTeacherAuthorizedStudentsAsync(userId, cancellationToken),
                Courses = await messagingRepository.GetTeacherAuthorizedCoursesAsync(userId, cancellationToken),
                Batches = await messagingRepository.GetTeacherAuthorizedBatchesAsync(userId, cancellationToken)
            });
        }

        return ServiceResult<ContactsOverviewDto>.Ok(new ContactsOverviewDto());
    }

    public async Task<ServiceResult<object>> SendNotificationAsync(
        int senderUserId,
        UserRole senderRole,
        SendNotificationDto dto,
        CancellationToken cancellationToken = default)
    {
        if (senderRole == UserRole.Student)
        {
            return ServiceResult<object>.Fail("Students cannot broadcast notifications.", 403);
        }

        var title = (dto.Title ?? string.Empty).Trim();
        var message = (dto.Message ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(message))
        {
            return ServiceResult<object>.Fail("Title and message are required.", 400);
        }

        if (senderRole == UserRole.Teacher)
        {
            if (dto.TargetType == NotificationTargetType.AllStudents || dto.TargetType == NotificationTargetType.AllTeachers)
            {
                return ServiceResult<object>.Fail("Teachers can only notify their authorized students, courses, or batches.", 403);
            }

            if (dto.TargetType == NotificationTargetType.Course &&
                (!dto.TargetId.HasValue || !await messagingRepository.IsTeacherAuthorizedForCourseAsync(senderUserId, dto.TargetId.Value, cancellationToken)))
            {
                return ServiceResult<object>.Fail("You are not authorized to notify this course.", 403);
            }

            if (dto.TargetType == NotificationTargetType.Batch &&
                (!dto.TargetId.HasValue || !await messagingRepository.IsTeacherAuthorizedForBatchAsync(senderUserId, dto.TargetId.Value, cancellationToken)))
            {
                return ServiceResult<object>.Fail("You are not authorized to notify this batch.", 403);
            }

            if (dto.TargetType == NotificationTargetType.User &&
                (!dto.TargetId.HasValue || !await messagingRepository.IsTeacherAuthorizedForStudentAsync(senderUserId, dto.TargetId.Value, cancellationToken)))
            {
                return ServiceResult<object>.Fail("You can only notify students in your assigned courses or batches.", 403);
            }
        }

        var recipientIds = (await notificationRepository.ResolveTargetUserIdsAsync(dto.TargetType, dto.TargetId, cancellationToken))
            .Where(id => id != senderUserId)
            .Distinct()
            .ToList();

        if (recipientIds.Count == 0)
        {
            return ServiceResult<object>.Fail("No active recipients found for the selected target.", 400);
        }

        var now = DateTime.UtcNow;
        var notification = new Notification
        {
            SenderId = senderUserId,
            NotificationTitle = title,
            NotificationMessage = message,
            NotificationType = dto.NotificationType,
            TargetType = dto.TargetType,
            TargetId = dto.TargetId,
            LinkUrl = string.IsNullOrWhiteSpace(dto.LinkUrl) ? "/Notifications" : dto.LinkUrl.Trim(),
            CreatedAtUtc = now,
            UserNotifications = recipientIds.Select(uid => new UserNotification
            {
                UserId = uid,
                IsRead = false
            }).ToList()
        };

        await notificationRepository.AddNotificationAsync(notification, cancellationToken);
        await notificationRepository.SaveChangesAsync(cancellationToken);

        var sender = await messagingRepository.GetUserSummaryAsync(senderUserId, cancellationToken);
        var senderName = sender?.FullName ?? "Platform";

        foreach (var un in notification.UserNotifications)
        {
            await realtimeNotifier.BroadcastNotificationAsync([un.UserId], new NotificationDto
            {
                Id = un.Id,
                NotificationId = notification.Id,
                Title = notification.NotificationTitle,
                Message = notification.NotificationMessage,
                NotificationType = notification.NotificationType.ToString(),
                TargetType = notification.TargetType.ToString(),
                LinkUrl = notification.LinkUrl,
                IsRead = false,
                CreatedAtUtc = now,
                SenderName = senderName
            }, cancellationToken);
        }

        return ServiceResult<object>.Ok(new
        {
            notificationId = notification.Id,
            recipientCount = recipientIds.Count,
            message = $"Notification sent to {recipientIds.Count} recipient(s)."
        }, 201);
    }

    public async Task<ServiceResult<IReadOnlyList<NotificationDto>>> GetSentNotificationsAsync(
        int senderUserId,
        CancellationToken cancellationToken = default)
    {
        var list = await notificationRepository.GetSentNotificationsAsync(senderUserId, 50, cancellationToken);
        var dtos = list.Select(n => new NotificationDto
        {
            Id = n.Id,
            NotificationId = n.Id,
            Title = n.NotificationTitle,
            Message = n.NotificationMessage,
            NotificationType = n.NotificationType.ToString(),
            TargetType = n.TargetType.ToString(),
            LinkUrl = n.LinkUrl,
            CreatedAtUtc = n.CreatedAtUtc
        }).ToList();

        return ServiceResult<IReadOnlyList<NotificationDto>>.Ok(dtos);
    }

    public async Task<ServiceResult<object>> MarkAsReadAsync(
        int userId,
        int userNotificationId,
        CancellationToken cancellationToken = default)
    {
        var item = await notificationRepository.GetUserNotificationAsync(userId, userNotificationId, cancellationToken);
        if (item is null)
        {
            return ServiceResult<object>.Fail("Notification not found.", 404);
        }

        if (!item.IsRead)
        {
            item.IsRead = true;
            item.ReadAtUtc = DateTime.UtcNow;
            await notificationRepository.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<object>.Ok(new { message = "Marked as read." });
    }

    public async Task<ServiceResult<object>> MarkAllAsReadAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var updated = await notificationRepository.MarkAllAsReadAsync(userId, DateTime.UtcNow, cancellationToken);
        return ServiceResult<object>.Ok(new { markedCount = updated });
    }
}
