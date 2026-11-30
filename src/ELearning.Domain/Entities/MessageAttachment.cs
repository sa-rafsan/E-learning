namespace ELearning.Domain.Entities;

public class MessageAttachment
{
    public int Id { get; set; }

    public int MessageId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string FilePath { get; set; } = string.Empty;

    public string FileType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;

    public Message? Message { get; set; }
}
