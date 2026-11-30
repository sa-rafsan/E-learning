using ELearning.Domain.Enums;

namespace ELearning.Domain.Entities;

public class Notification
{
    public int Id { get; set; }

    public int SenderId { get; set; }

    public string NotificationTitle { get; set; } = string.Empty;

    public string NotificationMessage { get; set; } = string.Empty;

    public NotificationType NotificationType { get; set; } = NotificationType.General;

    public NotificationTargetType TargetType { get; set; }

    public int? TargetId { get; set; }

    public string? LinkUrl { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<UserNotification> UserNotifications { get; set; } = new List<UserNotification>();
}
