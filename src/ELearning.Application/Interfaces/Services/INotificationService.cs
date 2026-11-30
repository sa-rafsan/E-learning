using ELearning.Application.Common;
using ELearning.Application.DTOs.Messaging;
using ELearning.Domain.Enums;

namespace ELearning.Application.Interfaces.Services;

public interface INotificationService
{
    Task<ServiceResult<object>> GetMyNotificationsAsync(
        int userId,
        int take = 40,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ContactsOverviewDto>> GetNotificationTargetsAsync(
        int userId,
        UserRole role,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<object>> SendNotificationAsync(
        int senderUserId,
        UserRole senderRole,
        SendNotificationDto dto,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<NotificationDto>>> GetSentNotificationsAsync(
        int senderUserId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<object>> MarkAsReadAsync(
        int userId,
        int userNotificationId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<object>> MarkAllAsReadAsync(
        int userId,
        CancellationToken cancellationToken = default);
}
