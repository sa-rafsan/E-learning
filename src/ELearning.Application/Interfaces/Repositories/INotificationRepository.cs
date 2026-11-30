using ELearning.Application.DTOs.Messaging;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;

namespace ELearning.Application.Interfaces.Repositories;

public interface INotificationRepository
{
    Task<IReadOnlyList<UserNotification>> GetUserNotificationsAsync(int userId, int take, CancellationToken cancellationToken = default);
    Task<int> GetUnreadCountAsync(int userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Notification>> GetSentNotificationsAsync(int senderUserId, int take, CancellationToken cancellationToken = default);
    Task<UserNotification?> GetUserNotificationAsync(int userId, int userNotificationId, CancellationToken cancellationToken = default);
    Task<int> MarkAllAsReadAsync(int userId, DateTime readAtUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<int>> ResolveTargetUserIdsAsync(NotificationTargetType targetType, int? targetId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TargetOptionDto>> GetAllCoursesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TargetOptionDto>> GetAllBatchesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ContactDto>> GetAllActiveUsersByRoleAsync(UserRole role, CancellationToken cancellationToken = default);
    Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
