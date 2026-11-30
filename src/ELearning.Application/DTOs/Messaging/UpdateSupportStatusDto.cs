using ELearning.Domain.Enums;

namespace ELearning.Application.DTOs.Messaging;

public sealed class UpdateSupportStatusDto
{
    public SupportStatus Status { get; set; }
}
