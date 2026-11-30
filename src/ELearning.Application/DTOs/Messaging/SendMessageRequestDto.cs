namespace ELearning.Application.DTOs.Messaging;

public sealed class SendMessageRequestDto
{
    public string? MessageText { get; set; }
    public int? ReplyToMessageId { get; set; }
    public List<MessageAttachmentDto>? Attachments { get; set; }
}
