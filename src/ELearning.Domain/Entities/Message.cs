using ELearning.Domain.Enums;

namespace ELearning.Domain.Entities;

public class Message
{
    public int Id { get; set; }

    public int ConversationId { get; set; }

    public int SenderId { get; set; }

    public string MessageText { get; set; } = string.Empty;

    public MessageType MessageType { get; set; } = MessageType.Text;

    public int? ReplyToMessageId { get; set; }

    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? EditedAtUtc { get; set; }

    public bool IsDeleted { get; set; }

    public MessageConversation? Conversation { get; set; }

    public Message? ReplyToMessage { get; set; }

    public ICollection<MessageAttachment> Attachments { get; set; } = new List<MessageAttachment>();

    public ICollection<MessageReadReceipt> ReadReceipts { get; set; } = new List<MessageReadReceipt>();
}
