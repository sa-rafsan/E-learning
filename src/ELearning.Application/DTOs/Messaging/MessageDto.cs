namespace ELearning.Application.DTOs.Messaging;

public sealed class MessageDto
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public int SenderId { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string SenderRole { get; set; } = string.Empty;
    public string? SenderImagePath { get; set; }
    public string MessageText { get; set; } = string.Empty;
    public string MessageType { get; set; } = "Text";
    public int? ReplyToMessageId { get; set; }
    public DateTime SentAtUtc { get; set; }
    public bool IsReadByOthers { get; set; }
    public IReadOnlyList<MessageAttachmentDto> Attachments { get; set; } = [];
}
