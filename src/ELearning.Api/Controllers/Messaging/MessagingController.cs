using System.Security.Claims;
using ELearning.Application.Common;
using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Api.Controllers.Messaging;

[ApiController]
[Authorize]
[Route("api/messaging")]
public sealed class MessagingController(
    IMessagingService messagingService,
    IWebHostEnvironment environment) : ControllerBase
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif", ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".txt", ".zip"
    };

    private const long MaxAttachmentBytes = 10 * 1024 * 1024;

    [HttpGet("contacts")]
    public async Task<IActionResult> GetContacts(CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.GetAuthorizedContactsAsync(userId.Value, role.Value, cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("conversations")]
    public async Task<IActionResult> GetConversations(CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.GetConversationsAsync(userId.Value, role.Value, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("conversations/direct")]
    public async Task<IActionResult> StartDirectConversation(
        [FromBody] StartDirectConversationDto dto,
        CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.StartOrGetDirectConversationAsync(userId.Value, role.Value, dto.TargetUserId, cancellationToken);
        return ToActionResult(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Teacher)},{nameof(UserRole.Admin)}")]
    [HttpPost("conversations/course")]
    public async Task<IActionResult> StartCourseConversation(
        [FromBody] StartCourseConversationDto dto,
        CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.StartOrGetCourseConversationAsync(userId.Value, role.Value, dto, cancellationToken);
        return ToActionResult(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Teacher)},{nameof(UserRole.Admin)}")]
    [HttpPost("conversations/batch")]
    public async Task<IActionResult> StartBatchConversation(
        [FromBody] StartBatchConversationDto dto,
        CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.StartOrGetBatchConversationAsync(userId.Value, role.Value, dto, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("conversations/support")]
    public async Task<IActionResult> StartSupportConversation(
        [FromBody] StartSupportConversationDto? dto,
        CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.StartOrGetSupportConversationAsync(userId.Value, role.Value, dto, cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("conversations/{conversationId:int}/messages")]
    public async Task<IActionResult> GetMessages(
        int conversationId,
        [FromQuery] int? beforeId,
        [FromQuery] int take = 35,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.GetConversationMessagesAsync(
            userId.Value, role.Value, conversationId, beforeId, take, search, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("conversations/{conversationId:int}/messages")]
    public async Task<IActionResult> SendMessage(
        int conversationId,
        [FromBody] SendMessageRequestDto dto,
        CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.SendMessageAsync(userId.Value, role.Value, conversationId, dto, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("conversations/{conversationId:int}/read")]
    public async Task<IActionResult> MarkRead(int conversationId, CancellationToken cancellationToken)
    {
        var (userId, role) = GetIdentity();
        if (!userId.HasValue || !role.HasValue) return Unauthorized();

        var result = await messagingService.MarkConversationReadAsync(userId.Value, role.Value, conversationId, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("upload")]
    public async Task<IActionResult> UploadAttachment(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { message = "Please select a file to attach." });
        }

        if (file.Length > MaxAttachmentBytes)
        {
            return BadRequest(new { message = "File size cannot exceed 10 MB." });
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return BadRequest(new { message = "Unsupported file type." });
        }

        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var uploadDir = Path.Combine(webRoot, "uploads", "messages");
        Directory.CreateDirectory(uploadDir);

        var storedName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadDir, storedName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream, cancellationToken);

        return Ok(new MessageAttachmentDto
        {
            FileName = Path.GetFileName(file.FileName),
            FilePath = $"/uploads/messages/{storedName}",
            FileType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileSize = file.Length
        });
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
        if (result.Succeeded)
        {
            return StatusCode(result.StatusCode, result.Data);
        }

        return StatusCode(result.StatusCode, new
        {
            message = result.ErrorMessage,
            errors = result.ValidationErrors
        });
    }
}
