using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Services;
using ELearning.Web.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ELearning.Web.Services;

public sealed class SignalRRealtimeNotifier(IHubContext<MessagingHub> hubContext) : IRealtimeNotifier
{
    public async Task BroadcastMessageAsync(
        int conversationId,
        IReadOnlyCollection<int> recipientUserIds,
        MessageDto message,
        CancellationToken cancellationToken = default)
    {
        var groups = recipientUserIds.Select(id => $"user:{id}").Distinct().ToList();
        if (groups.Count > 0)
        {
            await hubContext.Clients.Groups(groups)
                .SendAsync("ReceiveMessage", message, cancellationToken);
        }
    }

    public async Task BroadcastMessagesReadAsync(
        int conversationId,
        int readerUserId,
        IReadOnlyCollection<int> messageIds,
        IReadOnlyCollection<int> participantUserIds,
        CancellationToken cancellationToken = default)
    {
        var groups = participantUserIds.Select(id => $"user:{id}").Distinct().ToList();
        if (groups.Count > 0)
        {
            await hubContext.Clients.Groups(groups)
                .SendAsync("MessagesRead", new
                {
                    conversationId,
                    readerUserId,
                    messageIds
                }, cancellationToken);
        }
    }

    public async Task BroadcastNotificationAsync(
        IReadOnlyCollection<int> userIds,
        NotificationDto notification,
        CancellationToken cancellationToken = default)
    {
        var groups = userIds.Select(id => $"user:{id}").Distinct().ToList();
        if (groups.Count > 0)
        {
            await hubContext.Clients.Groups(groups)
                .SendAsync("ReceiveNotification", notification, cancellationToken);
        }
    }

    public async Task BroadcastSupportStatusChangedAsync(
        int conversationId,
        string status,
        IReadOnlyCollection<int> participantUserIds,
        CancellationToken cancellationToken = default)
    {
        var groups = participantUserIds.Select(id => $"user:{id}").Append("role:Admin").Distinct().ToList();
        await hubContext.Clients.Groups(groups)
            .SendAsync("SupportStatusChanged", new { conversationId, status }, cancellationToken);
    }
}
