namespace ELearning.Domain.Entities;

public class UserNotification
{
    public int Id { get; set; }

    public int NotificationId { get; set; }

    public int UserId { get; set; }

    public bool IsRead { get; set; }

    public DateTime? ReadAtUtc { get; set; }

    public Notification? Notification { get; set; }
}
