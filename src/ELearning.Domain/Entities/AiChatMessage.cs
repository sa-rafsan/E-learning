namespace ELearning.Domain.Entities;

public class AiChatMessage
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public string Role { get; set; } = "user";

    public string Content { get; set; } = string.Empty;

    public string? PredictedIntent { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

