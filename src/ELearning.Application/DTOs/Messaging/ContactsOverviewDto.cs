namespace ELearning.Application.DTOs.Messaging;

public sealed class TargetOptionDto
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string? Secondary { get; set; }
    public int Count { get; set; }
}

public sealed class ContactsOverviewDto
{
    public IReadOnlyList<ContactDto> Contacts { get; set; } = [];
    public IReadOnlyList<TargetOptionDto> Courses { get; set; } = [];
    public IReadOnlyList<TargetOptionDto> Batches { get; set; } = [];
    public IReadOnlyList<ContactDto> Teachers { get; set; } = [];
}
