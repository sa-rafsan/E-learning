namespace ELearning.Application.DTOs.Messaging;

public sealed class ConversationSummaryDto
{
    public int Id { get; set; }
    public string ConversationType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int? CourseId { get; set; }
    public int? BatchId { get; set; }
    public string? CourseTitle { get; set; }
    public string? BatchName { get; set; }
    public bool AllowReplies { get; set; }
    public int? OtherUserId { get; set; }
    public string? OtherUserName { get; set; }
    public string? OtherUserRole { get; set; }
    public string? OtherUserDesignation { get; set; }
    public string? OtherUserImagePath { get; set; }
    public bool IsOnline { get; set; }
    public string? LastMessageText { get; set; }
    public DateTime? LastMessageAtUtc { get; set; }
    public int UnreadCount { get; set; }
    public string? SupportStatus { get; set; }
    public int ParticipantCount { get; set; }
}
