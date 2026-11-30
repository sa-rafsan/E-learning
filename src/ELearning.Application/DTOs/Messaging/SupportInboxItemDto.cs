namespace ELearning.Application.DTOs.Messaging;

public sealed class SupportInboxItemDto
{
    public int ConversationId { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    public string? UserImagePath { get; set; }
    public bool IsOnline { get; set; }
    public string Status { get; set; } = "Open";
    public string? LastMessageText { get; set; }
    public DateTime? LastMessageAtUtc { get; set; }
    public int UnreadCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}
