namespace ELearning.Application.DTOs.Messaging;

public sealed class ContactDto
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? Designation { get; set; }
    public string? ImagePath { get; set; }
    public bool IsOnline { get; set; }
    public string? Subtitle { get; set; }
}
