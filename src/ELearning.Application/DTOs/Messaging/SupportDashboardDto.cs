namespace ELearning.Application.DTOs.Messaging;

public sealed class SupportDashboardDto
{
    public int TotalConversations { get; set; }
    public int OpenConversations { get; set; }
    public int UnreadMessages { get; set; }
    public int ResolvedConversations { get; set; }
    public IReadOnlyList<SupportInboxItemDto> Conversations { get; set; } = [];
}
