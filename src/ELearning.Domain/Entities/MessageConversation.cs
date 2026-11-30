using ELearning.Domain.Enums;

namespace ELearning.Domain.Entities;

public class MessageConversation
{
    public int Id { get; set; }

    public ConversationType ConversationType { get; set; }

    public string? Title { get; set; }

    public int? CourseId { get; set; }

    public int? BatchId { get; set; }

    public int CreatedByUserId { get; set; }

    public bool AllowReplies { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public bool IsActive { get; set; } = true;

    public Course? Course { get; set; }

    public CourseBatch? Batch { get; set; }

    public ICollection<MessageConversationParticipant> Participants { get; set; } = new List<MessageConversationParticipant>();

    public ICollection<Message> Messages { get; set; } = new List<Message>();

    public SupportConversationDetail? SupportDetail { get; set; }
}
