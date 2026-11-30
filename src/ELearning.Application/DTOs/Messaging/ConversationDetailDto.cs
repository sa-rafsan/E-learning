namespace ELearning.Application.DTOs.Messaging;

public sealed class ConversationDetailDto
{
    public ConversationSummaryDto Conversation { get; set; } = new();
    public IReadOnlyList<MessageDto> Messages { get; set; } = [];
    public IReadOnlyList<MessageAttachmentDto> SharedAttachments { get; set; } = [];
    public IReadOnlyList<string> ContextCourses { get; set; } = [];
    public IReadOnlyList<string> ContextBatches { get; set; } = [];
    public bool HasMoreMessages { get; set; }
}
