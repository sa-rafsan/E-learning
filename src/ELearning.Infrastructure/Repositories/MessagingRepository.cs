using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Repositories;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Infrastructure.Repositories;

public sealed class MessagingRepository(ApplicationDbContext dbContext) : IMessagingRepository
{
    public async Task<User?> GetUserSummaryAsync(int userId, CancellationToken cancellationToken = default)
    {
        var appUser = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (appUser is null) return null;

        return new User
        {
            Id = appUser.Id,
            FullName = appUser.FullName,
            Email = appUser.Email ?? string.Empty,
            Role = appUser.Role,
            Status = appUser.Status
        };
    }

    public async Task<Dictionary<int, (string FullName, string Email, UserRole Role, string? Designation, string? ImagePath)>> GetUserInfoMapAsync(
        IEnumerable<int> userIds,
        CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var users = await dbContext.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new
            {
                u.Id,
                u.FullName,
                Email = u.Email ?? string.Empty,
                u.Role,
                TeacherDesignation = u.TeacherProfile != null ? u.TeacherProfile.Designation : null,
                TeacherImage = u.TeacherProfile != null ? u.TeacherProfile.ImagePath : null,
                StudentImage = u.StudentProfile != null ? u.StudentProfile.ImagePath : null,
                StudentCode = u.StudentProfile != null ? u.StudentProfile.StudentId : null
            })
            .ToListAsync(cancellationToken);

        return users.ToDictionary(
            u => u.Id,
            u => (
                u.FullName,
                u.Email,
                u.Role,
                u.Role == UserRole.Teacher ? u.TeacherDesignation : (u.Role == UserRole.Student ? u.StudentCode : "Platform Support"),
                u.Role == UserRole.Teacher ? u.TeacherImage : u.StudentImage
            ));
    }

    public async Task<IReadOnlyList<ContactDto>> GetStudentAuthorizedTeachersAsync(
        int studentUserId,
        CancellationToken cancellationToken = default)
    {
        var student = await dbContext.Students
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == studentUserId, cancellationToken);

        if (student is null) return [];

        var enrollments = await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => e.StudentId == student.Id)
            .Select(e => new { e.CourseId, e.CourseBatchId })
            .ToListAsync(cancellationToken);

        if (enrollments.Count == 0) return [];

        var courseIds = enrollments.Select(e => e.CourseId).Distinct().ToList();
        var batchIds = enrollments.Where(e => e.CourseBatchId.HasValue).Select(e => e.CourseBatchId!.Value).Distinct().ToList();

        var directTeacherIds = await dbContext.Courses
            .AsNoTracking()
            .Where(c => courseIds.Contains(c.Id) && c.TeacherId.HasValue)
            .Select(c => c.TeacherId!.Value)
            .ToListAsync(cancellationToken);

        var batchTeacherIds = await dbContext.BatchTeachers
            .AsNoTracking()
            .Where(bt => batchIds.Contains(bt.CourseBatchId) || (bt.Batch != null && courseIds.Contains(bt.Batch.CourseId)))
            .Select(bt => bt.TeacherId)
            .ToListAsync(cancellationToken);

        var allTeacherIds = directTeacherIds.Concat(batchTeacherIds).Distinct().ToList();
        if (allTeacherIds.Count == 0) return [];

        return await dbContext.Teachers
            .AsNoTracking()
            .Where(t => allTeacherIds.Contains(t.Id))
            .OrderBy(t => t.FullName)
            .Select(t => new ContactDto
            {
                UserId = t.UserId,
                FullName = t.FullName,
                Email = t.Email,
                Role = nameof(UserRole.Teacher),
                Designation = t.Designation ?? t.Department,
                ImagePath = t.ImagePath,
                Subtitle = t.Department
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ContactDto>> GetTeacherAuthorizedStudentsAsync(
        int teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var teacher = await dbContext.Teachers
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.UserId == teacherUserId, cancellationToken);

        if (teacher is null) return [];

        var assignedBatchIds = await dbContext.BatchTeachers
            .AsNoTracking()
            .Where(bt => bt.TeacherId == teacher.Id)
            .Select(bt => bt.CourseBatchId)
            .ToListAsync(cancellationToken);

        var assignedCourseIds = await dbContext.Courses
            .AsNoTracking()
            .Where(c => c.TeacherId == teacher.Id || c.Batches.Any(b => assignedBatchIds.Contains(b.Id)))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (assignedCourseIds.Count == 0) return [];

        var studentIds = await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => assignedCourseIds.Contains(e.CourseId))
            .Select(e => e.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (studentIds.Count == 0) return [];

        return await dbContext.Students
            .AsNoTracking()
            .Where(s => studentIds.Contains(s.Id))
            .OrderBy(s => s.FullName)
            .Select(s => new ContactDto
            {
                UserId = s.UserId,
                FullName = s.FullName,
                Email = s.Email,
                Role = nameof(UserRole.Student),
                Designation = s.StudentId,
                ImagePath = s.ImagePath,
                Subtitle = string.IsNullOrWhiteSpace(s.Batch) ? s.Department : $"Batch {s.Batch} {s.Section}".Trim()
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TargetOptionDto>> GetTeacherAuthorizedCoursesAsync(
        int teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var teacher = await dbContext.Teachers
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.UserId == teacherUserId, cancellationToken);

        if (teacher is null) return [];

        var assignedBatchIds = await dbContext.BatchTeachers
            .AsNoTracking()
            .Where(bt => bt.TeacherId == teacher.Id)
            .Select(bt => bt.CourseBatchId)
            .ToListAsync(cancellationToken);

        return await dbContext.Courses
            .AsNoTracking()
            .Where(c => c.TeacherId == teacher.Id || c.Batches.Any(b => assignedBatchIds.Contains(b.Id)))
            .OrderBy(c => c.Title)
            .Select(c => new TargetOptionDto
            {
                Id = c.Id,
                Label = string.IsNullOrWhiteSpace(c.CourseCode) ? c.Title : $"{c.CourseCode} - {c.Title}",
                Secondary = c.CourseCode,
                Count = c.Enrollments.Count
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TargetOptionDto>> GetTeacherAuthorizedBatchesAsync(
        int teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var teacher = await dbContext.Teachers
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.UserId == teacherUserId, cancellationToken);

        if (teacher is null) return [];

        var assignedBatchIds = await dbContext.BatchTeachers
            .AsNoTracking()
            .Where(bt => bt.TeacherId == teacher.Id)
            .Select(bt => bt.CourseBatchId)
            .ToListAsync(cancellationToken);

        return await dbContext.CourseBatches
            .AsNoTracking()
            .Where(b => b.Status == BatchStatus.Active
                        && (assignedBatchIds.Contains(b.Id) || (b.Course != null && b.Course.TeacherId == teacher.Id)))
            .OrderBy(b => b.BatchName)
            .Select(b => new TargetOptionDto
            {
                Id = b.Id,
                Label = b.Course != null ? $"{b.BatchName} ({b.Course.CourseCode})" : b.BatchName,
                Secondary = b.Course != null ? $"{b.Course.CourseCode} • {b.BatchCode}" : b.BatchCode,
                Count = b.Enrollments.Count
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsTeacherAuthorizedForStudentAsync(
        int teacherUserId,
        int studentUserId,
        CancellationToken cancellationToken = default)
    {
        var students = await GetTeacherAuthorizedStudentsAsync(teacherUserId, cancellationToken);
        return students.Any(s => s.UserId == studentUserId);
    }

    public async Task<bool> IsTeacherAuthorizedForCourseAsync(
        int teacherUserId,
        int courseId,
        CancellationToken cancellationToken = default)
    {
        var courses = await GetTeacherAuthorizedCoursesAsync(teacherUserId, cancellationToken);
        return courses.Any(c => c.Id == courseId);
    }

    public async Task<bool> IsTeacherAuthorizedForBatchAsync(
        int teacherUserId,
        int batchId,
        CancellationToken cancellationToken = default)
    {
        var batches = await GetTeacherAuthorizedBatchesAsync(teacherUserId, cancellationToken);
        return batches.Any(b => b.Id == batchId);
    }

    public async Task<IReadOnlyList<int>> GetCourseParticipantUserIdsAsync(
        int courseId,
        int teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var studentUserIds = await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => e.CourseId == courseId && e.Student != null)
            .Select(e => e.Student!.UserId)
            .ToListAsync(cancellationToken);

        return studentUserIds.Append(teacherUserId).Distinct().ToList();
    }

    public async Task<IReadOnlyList<int>> GetBatchParticipantUserIdsAsync(
        int batchId,
        int teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var studentUserIds = await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => e.CourseBatchId == batchId && e.Student != null)
            .Select(e => e.Student!.UserId)
            .ToListAsync(cancellationToken);

        return studentUserIds.Append(teacherUserId).Distinct().ToList();
    }

    public async Task<IReadOnlyList<int>> GetAdminUserIdsAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Admin && u.Status == UserStatus.Active)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<MessageConversation?> GetDirectConversationAsync(
        int userId1,
        int userId2,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MessageConversations
            .Include(c => c.Participants)
            .Include(c => c.Messages.OrderByDescending(m => m.SentAtUtc).Take(1))
            .Where(c => c.ConversationType == ConversationType.Direct && c.IsActive)
            .Where(c => c.Participants.Any(p => p.UserId == userId1 && p.IsActive)
                        && c.Participants.Any(p => p.UserId == userId2 && p.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<MessageConversation?> GetCourseConversationAsync(
        int courseId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MessageConversations
            .Include(c => c.Course)
            .Include(c => c.Participants)
            .Include(c => c.Messages.OrderByDescending(m => m.SentAtUtc).Take(1))
            .Where(c => c.ConversationType == ConversationType.Course && c.CourseId == courseId && c.IsActive)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<MessageConversation?> GetBatchConversationAsync(
        int batchId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MessageConversations
            .Include(c => c.Batch)
            .ThenInclude(b => b!.Course)
            .Include(c => c.Participants)
            .Include(c => c.Messages.OrderByDescending(m => m.SentAtUtc).Take(1))
            .Where(c => c.ConversationType == ConversationType.Batch && c.BatchId == batchId && c.IsActive)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<MessageConversation?> GetSupportConversationByUserAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MessageConversations
            .Include(c => c.Participants)
            .Include(c => c.SupportDetail)
            .Include(c => c.Messages.OrderByDescending(m => m.SentAtUtc).Take(1))
            .Where(c => c.ConversationType == ConversationType.Support
                        && c.CreatedByUserId == userId
                        && c.IsActive)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<MessageConversation?> GetConversationWithDetailsAsync(
        int conversationId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MessageConversations
            .Include(c => c.Course)
            .Include(c => c.Batch)
            .Include(c => c.Participants)
            .Include(c => c.SupportDetail)
            .SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
    }

    public async Task<IReadOnlyList<MessageConversation>> GetUserConversationsAsync(
        int userId,
        bool includeAllSupportForAdmin,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.MessageConversations
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Course)
            .Include(c => c.Batch)
            .Include(c => c.SupportDetail)
            .Include(c => c.Participants)
            .Include(c => c.Messages.Where(m => !m.IsDeleted))
            .ThenInclude(m => m.ReadReceipts)
            .Where(c => c.IsActive && (
                c.Participants.Any(p => p.UserId == userId && p.IsActive) ||
                (includeAllSupportForAdmin && c.ConversationType == ConversationType.Support)))
            .OrderByDescending(c => c.UpdatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MessageConversation>> GetAllSupportConversationsAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.MessageConversations
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.SupportDetail)
            .Include(c => c.Participants)
            .Include(c => c.Messages.Where(m => !m.IsDeleted))
            .ThenInclude(m => m.ReadReceipts)
            .Where(c => c.ConversationType == ConversationType.Support && c.IsActive)
            .OrderByDescending(c => c.UpdatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Message>> GetMessagesAsync(
        int conversationId,
        int? beforeMessageId,
        int take,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Messages
            .AsNoTracking()
            .Include(m => m.Attachments)
            .Include(m => m.ReadReceipts)
            .Where(m => m.ConversationId == conversationId && !m.IsDeleted);

        if (beforeMessageId.HasValue)
        {
            query = query.Where(m => m.Id < beforeMessageId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(m => m.MessageText.ToLower().Contains(term));
        }

        var items = await query
            .OrderByDescending(m => m.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        items.Reverse();
        return items;
    }

    public Task<bool> HasOlderMessagesAsync(
        int conversationId,
        int oldestMessageId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Messages
            .AsNoTracking()
            .AnyAsync(m => m.ConversationId == conversationId && !m.IsDeleted && m.Id < oldestMessageId, cancellationToken);
    }

    public async Task<IReadOnlyList<MessageAttachment>> GetConversationAttachmentsAsync(
        int conversationId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.MessageAttachments
            .AsNoTracking()
            .Where(a => a.Message != null && a.Message.ConversationId == conversationId && !a.Message.IsDeleted)
            .OrderByDescending(a => a.UploadedAtUtc)
            .Take(30)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<string> Courses, IReadOnlyList<string> Batches)> GetUserAcademicContextAsync(
        int userId,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        if (role == UserRole.Student)
        {
            var student = await dbContext.Students.AsNoTracking()
                .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
            if (student is null) return ([], []);

            var enrollments = await dbContext.CourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == student.Id)
                .Select(e => new
                {
                    Course = e.Course != null
                        ? (string.IsNullOrWhiteSpace(e.Course.CourseCode) ? e.Course.Title : $"{e.Course.CourseCode}: {e.Course.Title}")
                        : null,
                    Batch = e.Batch != null ? e.Batch.BatchName : null
                })
                .ToListAsync(cancellationToken);

            var courses = enrollments.Where(x => x.Course != null).Select(x => x.Course!).Distinct().ToList();
            var batches = enrollments.Where(x => x.Batch != null).Select(x => x.Batch!).Distinct().ToList();
            if (!string.IsNullOrWhiteSpace(student.Batch))
            {
                batches.Insert(0, $"Batch {student.Batch} {student.Section}".Trim());
            }

            return (courses, batches.Distinct().ToList());
        }

        if (role == UserRole.Teacher)
        {
            var courses = (await GetTeacherAuthorizedCoursesAsync(userId, cancellationToken))
                .Select(c => $"{c.Secondary}: {c.Label}").ToList();
            var batches = (await GetTeacherAuthorizedBatchesAsync(userId, cancellationToken))
                .Select(b => b.Label).ToList();
            return (courses, batches);
        }

        return ([], []);
    }

    public async Task AddConversationAsync(MessageConversation conversation, CancellationToken cancellationToken = default)
    {
        await dbContext.MessageConversations.AddAsync(conversation, cancellationToken);
    }

    public async Task AddMessageAsync(Message message, CancellationToken cancellationToken = default)
    {
        await dbContext.Messages.AddAsync(message, cancellationToken);
    }

    public async Task<IReadOnlyList<int>> GetUnreadMessageIdsAsync(
        int conversationId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId
                        && !m.IsDeleted
                        && m.SenderId != userId
                        && !m.ReadReceipts.Any(r => r.UserId == userId))
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> MarkUnreadMessagesAsReadAsync(
        int conversationId,
        int userId,
        DateTime readAtUtc,
        CancellationToken cancellationToken = default)
    {
        var unreadIds = await GetUnreadMessageIdsAsync(conversationId, userId, cancellationToken);
        if (unreadIds.Count == 0) return 0;

        foreach (var msgId in unreadIds)
        {
            dbContext.MessageReadReceipts.Add(new MessageReadReceipt
            {
                MessageId = msgId,
                UserId = userId,
                ReadAtUtc = readAtUtc
            });
        }

        var participant = await dbContext.MessageConversationParticipants
            .SingleOrDefaultAsync(p => p.ConversationId == conversationId && p.UserId == userId, cancellationToken);
        if (participant is not null)
        {
            participant.LastReadAtUtc = readAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return unreadIds.Count;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
