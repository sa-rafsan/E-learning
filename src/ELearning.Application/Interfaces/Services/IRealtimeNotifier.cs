using ELearning.Application.DTOs.Messaging;

namespace ELearning.Application.Interfaces.Services;

public interface IRealtimeNotifier
{
    Task BroadcastMessageAsync(
        int conversationId,
        IReadOnlyCollection<int> recipientUserIds,
        MessageDto message,
        CancellationToken cancellationToken = default);

    Task BroadcastMessagesReadAsync(
        int conversationId,
        int readerUserId,
        IReadOnlyCollection<int> messageIds,
        IReadOnlyCollection<int> participantUserIds,
        CancellationToken cancellationToken = default);

    Task BroadcastNotificationAsync(
        IReadOnlyCollection<int> userIds,
        NotificationDto notification,
        CancellationToken cancellationToken = default);

    Task BroadcastSupportStatusChangedAsync(
        int conversationId,
        string status,
        IReadOnlyCollection<int> participantUserIds,
        CancellationToken cancellationToken = default);
}
