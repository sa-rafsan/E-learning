using ELearning.Application.DTOs.Messaging;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;

namespace ELearning.Application.Interfaces.Repositories;

public interface IMessagingRepository
{
    Task<User?> GetUserSummaryAsync(int userId, CancellationToken cancellationToken = default);
    Task<Dictionary<int, (string FullName, string Email, UserRole Role, string? Designation, string? ImagePath)>> GetUserInfoMapAsync(
        IEnumerable<int> userIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ContactDto>> GetStudentAuthorizedTeachersAsync(int studentUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ContactDto>> GetTeacherAuthorizedStudentsAsync(int teacherUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TargetOptionDto>> GetTeacherAuthorizedCoursesAsync(int teacherUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TargetOptionDto>> GetTeacherAuthorizedBatchesAsync(int teacherUserId, CancellationToken cancellationToken = default);

    Task<bool> IsTeacherAuthorizedForStudentAsync(int teacherUserId, int studentUserId, CancellationToken cancellationToken = default);
    Task<bool> IsTeacherAuthorizedForCourseAsync(int teacherUserId, int courseId, CancellationToken cancellationToken = default);
    Task<bool> IsTeacherAuthorizedForBatchAsync(int teacherUserId, int batchId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<int>> GetCourseParticipantUserIdsAsync(int courseId, int teacherUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<int>> GetBatchParticipantUserIdsAsync(int batchId, int teacherUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<int>> GetAdminUserIdsAsync(CancellationToken cancellationToken = default);

    Task<MessageConversation?> GetDirectConversationAsync(int userId1, int userId2, CancellationToken cancellationToken = default);
    Task<MessageConversation?> GetCourseConversationAsync(int courseId, CancellationToken cancellationToken = default);
    Task<MessageConversation?> GetBatchConversationAsync(int batchId, CancellationToken cancellationToken = default);
    Task<MessageConversation?> GetSupportConversationByUserAsync(int userId, CancellationToken cancellationToken = default);
    Task<MessageConversation?> GetConversationWithDetailsAsync(int conversationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MessageConversation>> GetUserConversationsAsync(int userId, bool includeAllSupportForAdmin, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MessageConversation>> GetAllSupportConversationsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Message>> GetMessagesAsync(int conversationId, int? beforeMessageId, int take, string? search, CancellationToken cancellationToken = default);
    Task<bool> HasOlderMessagesAsync(int conversationId, int oldestMessageId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MessageAttachment>> GetConversationAttachmentsAsync(int conversationId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<string> Courses, IReadOnlyList<string> Batches)> GetUserAcademicContextAsync(int userId, UserRole role, CancellationToken cancellationToken = default);

    Task AddConversationAsync(MessageConversation conversation, CancellationToken cancellationToken = default);
    Task AddMessageAsync(Message message, CancellationToken cancellationToken = default);
    Task<int> MarkUnreadMessagesAsReadAsync(int conversationId, int userId, DateTime readAtUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<int>> GetUnreadMessageIdsAsync(int conversationId, int userId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
