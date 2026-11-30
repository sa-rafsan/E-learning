namespace ELearning.Application.DTOs.Messaging;

public sealed class StartBatchConversationDto
{
    public int BatchId { get; set; }
    public string? Title { get; set; }
    public bool AllowReplies { get; set; } = true;
}
