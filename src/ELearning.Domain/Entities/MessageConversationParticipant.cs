namespace ELearning.Domain.Entities;

public class MessageConversationParticipant
{
    public int Id { get; set; }

    public int ConversationId { get; set; }

    public int UserId { get; set; }

    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? LastReadAtUtc { get; set; }

    public bool IsActive { get; set; } = true;

    public MessageConversation? Conversation { get; set; }
}
