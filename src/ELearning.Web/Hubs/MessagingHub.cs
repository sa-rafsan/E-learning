using System.Security.Claims;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ELearning.Web.Hubs;

[Authorize]
public sealed class MessagingHub(
    IUserPresenceService presenceService,
    IMessagingService messagingService) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (userId.HasValue)
        {
            var wasOnline = presenceService.IsOnline(userId.Value);
            presenceService.UserConnected(userId.Value, Context.ConnectionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId.Value}");

            if (Context.User?.IsInRole(nameof(UserRole.Admin)) == true)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, "role:Admin");
            }

            if (!wasOnline)
            {
                await Clients.All.SendAsync("UserPresenceChanged", userId.Value, true);
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        if (userId.HasValue)
        {
            presenceService.UserDisconnected(userId.Value, Context.ConnectionId);
            if (!presenceService.IsOnline(userId.Value))
            {
                await Clients.All.SendAsync("UserPresenceChanged", userId.Value, false);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinConversation(int conversationId)
    {
        var userId = GetUserId();
        var role = GetUserRole();
        if (!userId.HasValue || !role.HasValue) return;

        if (await messagingService.CanUserAccessConversationAsync(userId.Value, role.Value, conversationId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"conv:{conversationId}");
        }
    }

    public async Task LeaveConversation(int conversationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"conv:{conversationId}");
    }

    public async Task SendTyping(int conversationId, bool isTyping)
    {
        var userId = GetUserId();
        var role = GetUserRole();
        if (!userId.HasValue || !role.HasValue) return;

        if (!await messagingService.CanUserAccessConversationAsync(userId.Value, role.Value, conversationId))
        {
            return;
        }

        var displayName = Context.User?.Identity?.Name ?? "User";
        await Clients.OthersInGroup($"conv:{conversationId}")
            .SendAsync("UserTyping", new
            {
                conversationId,
                userId = userId.Value,
                userName = displayName,
                isTyping
            });
    }

    private int? GetUserId()
    {
        var claim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }

    private UserRole? GetUserRole()
    {
        var claim = Context.User?.FindFirstValue(ClaimTypes.Role);
        return Enum.TryParse<UserRole>(claim, out var role) ? role : null;
    }
}
