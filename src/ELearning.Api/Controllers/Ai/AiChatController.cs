using System.Security.Claims;
using ELearning.Domain.Entities;
using ELearning.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace ELearning.Api.Controllers.Ai;

[ApiController]
[Authorize]
[Route("api/ai")]
public sealed class AiChatController(
    ApplicationDbContext db,
    IChatClient chatClient) : ControllerBase
{
    public sealed record AiChatHistoryItem(string Role, string Content);

    public sealed record AiChatRequest(
        string Message,
        List<AiChatHistoryItem>? History = null,
        string? CurrentPath = null);

    [HttpGet("history")]
    public async Task<IActionResult> GetHistory(CancellationToken cancellationToken)
    {
        var (_, userId, _, _, fullName) = GetUserContext();
        if (userId <= 0) return Unauthorized();

        var rows = await db.AiChatMessages
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(60)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new
            {
                role = m.Role,
                content = m.Content,
                intent = m.PredictedIntent,
                createdAtUtc = m.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return Ok(new
            {
                isAuthenticated = true,
                userId,
                messages = new[]
                {
                    new
                    {
                        role = "assistant",
                        content = $"Hi **{fullName}**! I'm your E-Learning AI Assistant. Ask me about your courses, class schedule, attendance, assignments, email/student ID, or notifications.",
                        intent = "greeting",
                        createdAtUtc = DateTime.UtcNow
                    }
                }
            });
        }

        return Ok(new { isAuthenticated = true, userId, messages = rows });
    }

    [HttpDelete("history")]
    public async Task<IActionResult> ClearHistory(CancellationToken cancellationToken)
    {
        var (_, userId, _, _, _) = GetUserContext();
        if (userId <= 0) return Unauthorized();

        var existing = await db.AiChatMessages
            .Where(m => m.UserId == userId)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            db.AiChatMessages.RemoveRange(existing);
            await db.SaveChangesAsync(cancellationToken);
        }

        return Ok(new { message = "Chat history cleared." });
    }

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] AiChatRequest req, CancellationToken cancellationToken)
    {
        var prompt = (req.Message ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(prompt))
        {
            return BadRequest(new { message = "Please enter a message." });
        }

        var (_, userId, email, role, fullName) = GetUserContext();
        if (userId <= 0) return Unauthorized();

        var recentDbHistory = await db.AiChatMessages.AsNoTracking()
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(10)
            .OrderBy(m => m.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var chatMessages = new List<ChatMessage>();
        foreach (var h in recentDbHistory)
        {
            var chatRole = string.Equals(h.Role, "user", StringComparison.OrdinalIgnoreCase)
                ? ChatRole.User
                : ChatRole.Assistant;
            chatMessages.Add(new ChatMessage(chatRole, h.Content));
        }
        chatMessages.Add(new ChatMessage(ChatRole.User, prompt));

        var chatOptions = new ChatOptions
        {
            AdditionalProperties = new AdditionalPropertiesDictionary
            {
                ["userId"] = userId,
                ["email"] = email ?? string.Empty,
                ["role"] = role,
                ["fullName"] = fullName
            }
        };

        var aiResponse = await chatClient.GetResponseAsync(chatMessages, chatOptions, cancellationToken);
        var reply = aiResponse.Text ?? "I couldn't process that right now.";
        var intent = aiResponse.AdditionalProperties?.TryGetValue("intent", out var iVal) == true ? iVal?.ToString() : "platform_help";
        var confidence = aiResponse.AdditionalProperties?.TryGetValue("confidence", out var cVal) == true && cVal is double d ? d : 0.0;

        var now = DateTime.UtcNow;
        db.AiChatMessages.Add(new AiChatMessage
        {
            UserId = userId,
            Role = "user",
            Content = prompt,
            PredictedIntent = intent,
            CreatedAtUtc = now
        });
        db.AiChatMessages.Add(new AiChatMessage
        {
            UserId = userId,
            Role = "assistant",
            Content = reply,
            PredictedIntent = intent,
            CreatedAtUtc = now.AddMilliseconds(1)
        });
        await db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            reply,
            intent,
            confidence,
            timestampUtc = now
        });
    }

    private (bool IsAuthenticated, int UserId, string? Email, string Role, string FullName) GetUserContext()
    {
        var isAuthenticated = User.Identity?.IsAuthenticated == true;
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var email = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email");
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "Guest";
        var fullName = User.Identity?.Name ?? "Learner";
        int.TryParse(userIdStr, out var userId);
        return (isAuthenticated, userId, email, role, fullName);
    }
}
