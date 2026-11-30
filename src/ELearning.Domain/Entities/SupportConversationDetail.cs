using ELearning.Domain.Enums;

namespace ELearning.Domain.Entities;

public class SupportConversationDetail
{
    public int Id { get; set; }

    public int ConversationId { get; set; }

    public SupportStatus Status { get; set; } = SupportStatus.Open;

    public int? AssignedAdminId { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public MessageConversation? Conversation { get; set; }
}
