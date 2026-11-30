namespace ELearning.Domain.Entities;

public class MessageReadReceipt
{
    public int Id { get; set; }

    public int MessageId { get; set; }

    public int UserId { get; set; }

    public DateTime ReadAtUtc { get; set; } = DateTime.UtcNow;

    public Message? Message { get; set; }
}
