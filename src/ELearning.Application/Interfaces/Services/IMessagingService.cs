using ELearning.Application.Common;
using ELearning.Application.DTOs.Messaging;
using ELearning.Domain.Enums;

namespace ELearning.Application.Interfaces.Services;

public interface IMessagingService
{
    Task<ServiceResult<ContactsOverviewDto>> GetAuthorizedContactsAsync(
        int currentUserId,
        UserRole currentRole,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<ConversationSummaryDto>>> GetConversationsAsync(
        int currentUserId,
        UserRole currentRole,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ConversationSummaryDto>> StartOrGetDirectConversationAsync(
        int currentUserId,
        UserRole currentRole,
        int targetUserId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ConversationSummaryDto>> StartOrGetCourseConversationAsync(
        int currentUserId,
        UserRole currentRole,
        StartCourseConversationDto dto,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ConversationSummaryDto>> StartOrGetBatchConversationAsync(
        int currentUserId,
        UserRole currentRole,
        StartBatchConversationDto dto,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ConversationSummaryDto>> StartOrGetSupportConversationAsync(
        int currentUserId,
        UserRole currentRole,
        StartSupportConversationDto? dto,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ConversationDetailDto>> GetConversationMessagesAsync(
        int currentUserId,
        UserRole currentRole,
        int conversationId,
        int? beforeMessageId,
        int take,
        string? search,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<MessageDto>> SendMessageAsync(
        int currentUserId,
        UserRole currentRole,
        int conversationId,
        SendMessageRequestDto dto,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<object>> MarkConversationReadAsync(
        int currentUserId,
        UserRole currentRole,
        int conversationId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SupportDashboardDto>> GetSupportInboxAsync(
        int adminUserId,
        string? roleFilter,
        string? statusFilter,
        string? search,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<object>> UpdateSupportStatusAsync(
        int adminUserId,
        int conversationId,
        SupportStatus status,
        CancellationToken cancellationToken = default);

    Task<bool> CanUserAccessConversationAsync(
        int userId,
        UserRole role,
        int conversationId,
        CancellationToken cancellationToken = default);
}
