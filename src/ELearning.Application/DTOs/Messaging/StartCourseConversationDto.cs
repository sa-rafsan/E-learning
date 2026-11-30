namespace ELearning.Application.DTOs.Messaging;

public sealed class StartCourseConversationDto
{
    public int CourseId { get; set; }
    public string? Title { get; set; }
    public bool AllowReplies { get; set; } = true;
}
