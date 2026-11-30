using ELearning.Domain.Enums;

namespace ELearning.Application.DTOs.Messaging;

public sealed class SendNotificationDto
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationType NotificationType { get; set; } = NotificationType.General;
    public NotificationTargetType TargetType { get; set; }
    public int? TargetId { get; set; }
    public string? LinkUrl { get; set; }
}
