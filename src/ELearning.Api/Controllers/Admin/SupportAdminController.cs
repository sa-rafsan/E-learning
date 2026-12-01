using System.Security.Claims;
using ELearning.Application.Common;
using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = nameof(UserRole.Admin))]
[Route("api/admin/support")]
public sealed class SupportAdminController(IMessagingService messagingService) : ControllerBase
{
    [HttpGet("conversations")]
    public async Task<IActionResult> GetSupportInbox(
        [FromQuery] string? role = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var adminId = GetCurrentUserId();
        if (!adminId.HasValue) return Unauthorized();

        var result = await messagingService.GetSupportInboxAsync(adminId.Value, role, status, search, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("conversations/{conversationId:int}/status")]
    public async Task<IActionResult> UpdateStatus(
        int conversationId,
        [FromBody] UpdateSupportStatusDto dto,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentUserId();
        if (!adminId.HasValue) return Unauthorized();

        var result = await messagingService.UpdateSupportStatusAsync(adminId.Value, conversationId, dto.Status, cancellationToken);
        return ToActionResult(result);
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }

    private IActionResult ToActionResult<T>(ServiceResult<T> result)
    {
        if (result.Succeeded) return StatusCode(result.StatusCode, result.Data);
        return StatusCode(result.StatusCode, new { message = result.ErrorMessage, errors = result.ValidationErrors });
    }
}
