using System.Security.Claims;
using ELearning.Application.Common;
using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Api.Controllers.Notifications;

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationsController(INotificationService notificationService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMyNotifications([FromQuery] int take = 40, CancellationToken cancellationToken = default)
    {
        var (userId, _) = GetIdentity();
        if (!userId.HasValue) return Unauthorized();

        var result = await notificationService.GetMyNotificationsAsync(userId.Value, take, cancellationToken);
        return ToActionResult(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Teacher)}")]
    [HttpGet("targets")]
    public async Task<IActionResult> GetTargets(CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await notificationService.GetNotificationTargetsAsync(userId.Value, role.Value, cancellationToken);
        return ToActionResult(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Teacher)}")]
    [HttpGet("sent")]
    public async Task<IActionResult> GetSent(CancellationToken cancellationToken)
    {
        var (userId, _) = GetIdentity();
        if (!userId.HasValue) return Unauthorized();

        var result = await notificationService.GetSentNotificationsAsync(userId.Value, cancellationToken);
        return ToActionResult(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Teacher)}")]
    [HttpPost("send")]
    public async Task<IActionResult> Send([FromBody] SendNotificationDto dto, CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await notificationService.SendNotificationAsync(userId.Value, role.Value, dto, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id, CancellationToken cancellationToken)
    {
        var (userId, _) = GetIdentity();
        if (!userId.HasValue) return Unauthorized();

        var result = await notificationService.MarkAsReadAsync(userId.Value, id, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var (userId, _) = GetIdentity();
        if (!userId.HasValue) return Unauthorized();

        var result = await notificationService.MarkAllAsReadAsync(userId.Value, cancellationToken);
        return ToActionResult(result);
    }

    private (int? UserId, UserRole? Role) GetIdentity()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var roleClaim = User.FindFirstValue(ClaimTypes.Role);
        int? userId = int.TryParse(idClaim, out var parsed) ? parsed : null;
        UserRole? role = Enum.TryParse<UserRole>(roleClaim, out var parsedRole) ? parsedRole : null;
        return (userId, role);
    }

    private IActionResult ToActionResult<T>(ServiceResult<T> result)
    {
        if (result.Succeeded) return StatusCode(result.StatusCode, result.Data);
        return StatusCode(result.StatusCode, new { message = result.ErrorMessage, errors = result.ValidationErrors });
    }
}
