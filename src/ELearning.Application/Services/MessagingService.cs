using ELearning.Application.Common;
using ELearning.Application.DTOs.Messaging;
using ELearning.Application.Interfaces.Repositories;
using ELearning.Application.Interfaces.Services;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;

namespace ELearning.Application.Services;

public sealed class MessagingService(
    IMessagingRepository messagingRepository,
    INotificationRepository notificationRepository,
    IUserPresenceService presenceService,
    IRealtimeNotifier realtimeNotifier) : IMessagingService
{
    public async Task<ServiceResult<ContactsOverviewDto>> GetAuthorizedContactsAsync(
        int currentUserId,
        UserRole currentRole,
        CancellationToken cancellationToken = default)
    {
        if (currentRole == UserRole.Student)
        {
            var teachers = await messagingRepository.GetStudentAuthorizedTeachersAsync(currentUserId, cancellationToken);
            foreach (var t in teachers) t.IsOnline = presenceService.IsOnline(t.UserId);
            return ServiceResult<ContactsOverviewDto>.Ok(new ContactsOverviewDto
            {
                Contacts = teachers,
                Teachers = teachers
            });
        }

        if (currentRole == UserRole.Teacher)
        {
            var students = await messagingRepository.GetTeacherAuthorizedStudentsAsync(currentUserId, cancellationToken);
            foreach (var s in students) s.IsOnline = presenceService.IsOnline(s.UserId);
            var courses = await messagingRepository.GetTeacherAuthorizedCoursesAsync(currentUserId, cancellationToken);
            var batches = await messagingRepository.GetTeacherAuthorizedBatchesAsync(currentUserId, cancellationToken);
            return ServiceResult<ContactsOverviewDto>.Ok(new ContactsOverviewDto
            {
                Contacts = students,
                Courses = courses,
                Batches = batches
            });
        }

        var allStudents = await notificationRepository.GetAllActiveUsersByRoleAsync(UserRole.Student, cancellationToken);
        var allTeachers = await notificationRepository.GetAllActiveUsersByRoleAsync(UserRole.Teacher, cancellationToken);
        foreach (var u in allStudents) u.IsOnline = presenceService.IsOnline(u.UserId);
        foreach (var u in allTeachers) u.IsOnline = presenceService.IsOnline(u.UserId);

        return ServiceResult<ContactsOverviewDto>.Ok(new ContactsOverviewDto
        {
            Contacts = allStudents.Concat(allTeachers).ToList(),
            Teachers = allTeachers,
            Courses = await notificationRepository.GetAllCoursesAsync(cancellationToken),
            Batches = await notificationRepository.GetAllBatchesAsync(cancellationToken)
        });
    }

    public async Task<ServiceResult<IReadOnlyList<ConversationSummaryDto>>> GetConversationsAsync(
        int currentUserId,
        UserRole currentRole,
        CancellationToken cancellationToken = default)
    {
        var conversations = await messagingRepository.GetUserConversationsAsync(
            currentUserId,
            includeAllSupportForAdmin: currentRole == UserRole.Admin,
            cancellationToken);

        var userIds = conversations
            .SelectMany(c => c.Participants.Select(p => p.UserId))
            .Concat(conversations.Select(c => c.CreatedByUserId))
            .Distinct()
            .ToList();

        var userMap = await messagingRepository.GetUserInfoMapAsync(userIds, cancellationToken);
        var result = conversations
            .Select(c => MapConversationSummary(c, currentUserId, currentRole, userMap))
            .ToList();

        return ServiceResult<IReadOnlyList<ConversationSummaryDto>>.Ok(result);
    }

    public async Task<ServiceResult<ConversationSummaryDto>> StartOrGetDirectConversationAsync(
        int currentUserId,
        UserRole currentRole,
        int targetUserId,
        CancellationToken cancellationToken = default)
    {
        if (targetUserId <= 0 || targetUserId == currentUserId)
        {
            return ServiceResult<ConversationSummaryDto>.Fail("Invalid recipient user.", 400);
        }

        var targetUser = await messagingRepository.GetUserSummaryAsync(targetUserId, cancellationToken);
        if (targetUser is null || targetUser.Status != UserStatus.Active)
        {
            return ServiceResult<ConversationSummaryDto>.Fail("Recipient user not found.", 404);
        }

        if (currentRole == UserRole.Student)
        {
            var authorizedTeachers = await messagingRepository.GetStudentAuthorizedTeachersAsync(currentUserId, cancellationToken);
            if (!authorizedTeachers.Any(t => t.UserId == targetUserId))
            {
                return ServiceResult<ConversationSummaryDto>.Fail("You can only message your assigned teachers.", 403);
            }
        }
        else if (currentRole == UserRole.Teacher)
        {
            var isAuthorized = await messagingRepository.IsTeacherAuthorizedForStudentAsync(currentUserId, targetUserId, cancellationToken);
            if (!isAuthorized)
            {
                return ServiceResult<ConversationSummaryDto>.Fail("You can only message students enrolled in your courses or batches.", 403);
            }
        }

        var existing = await messagingRepository.GetDirectConversationAsync(currentUserId, targetUserId, cancellationToken);
        if (existing is not null)
        {
            var map = await messagingRepository.GetUserInfoMapAsync([currentUserId, targetUserId], cancellationToken);
            return ServiceResult<ConversationSummaryDto>.Ok(MapConversationSummary(existing, currentUserId, currentRole, map));
        }

        var now = DateTime.UtcNow;
        var conversation = new MessageConversation
        {
            ConversationType = ConversationType.Direct,
            CreatedByUserId = currentUserId,
            AllowReplies = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            IsActive = true,
            Participants =
            [
                new MessageConversationParticipant { UserId = currentUserId, JoinedAtUtc = now, LastReadAtUtc = now, IsActive = true },
                new MessageConversationParticipant { UserId = targetUserId, JoinedAtUtc = now, IsActive = true }
            ]
        };

        await messagingRepository.AddConversationAsync(conversation, cancellationToken);
        await messagingRepository.SaveChangesAsync(cancellationToken);

        var userMap = await messagingRepository.GetUserInfoMapAsync([currentUserId, targetUserId], cancellationToken);
        return ServiceResult<ConversationSummaryDto>.Ok(MapConversationSummary(conversation, currentUserId, currentRole, userMap), 201);
    }

    public async Task<ServiceResult<ConversationSummaryDto>> StartOrGetCourseConversationAsync(
        int currentUserId,
        UserRole currentRole,
        StartCourseConversationDto dto,
        CancellationToken cancellationToken = default)
    {
        if (currentRole != UserRole.Teacher && currentRole != UserRole.Admin)
        {
            return ServiceResult<ConversationSummaryDto>.Fail("Only teachers or admins can initiate course conversations.", 403);
        }

        if (currentRole == UserRole.Teacher &&
            !await messagingRepository.IsTeacherAuthorizedForCourseAsync(currentUserId, dto.CourseId, cancellationToken))
        {
            return ServiceResult<ConversationSummaryDto>.Fail("You are not authorized for this course.", 403);
        }

        var participantIds = await messagingRepository.GetCourseParticipantUserIdsAsync(dto.CourseId, currentUserId, cancellationToken);
        var existing = await messagingRepository.GetCourseConversationAsync(dto.CourseId, cancellationToken);
        var now = DateTime.UtcNow;

        if (existing is not null)
        {
            var existingIds = existing.Participants.Select(p => p.UserId).ToHashSet();
            foreach (var uid in participantIds.Where(id => !existingIds.Contains(id)))
            {
                existing.Participants.Add(new MessageConversationParticipant { UserId = uid, JoinedAtUtc = now, IsActive = true });
            }
            existing.AllowReplies = dto.AllowReplies;
            await messagingRepository.SaveChangesAsync(cancellationToken);

            var map = await messagingRepository.GetUserInfoMapAsync(existing.Participants.Select(p => p.UserId), cancellationToken);
            return ServiceResult<ConversationSummaryDto>.Ok(MapConversationSummary(existing, currentUserId, currentRole, map));
        }

        var courses = currentRole == UserRole.Teacher
            ? await messagingRepository.GetTeacherAuthorizedCoursesAsync(currentUserId, cancellationToken)
            : await notificationRepository.GetAllCoursesAsync(cancellationToken);
        var courseTitle = courses.FirstOrDefault(c => c.Id == dto.CourseId)?.Label ?? $"Course #{dto.CourseId}";

        var conversation = new MessageConversation
        {
            ConversationType = ConversationType.Course,
            Title = string.IsNullOrWhiteSpace(dto.Title) ? $"{courseTitle} Group" : dto.Title.Trim(),
            CourseId = dto.CourseId,
            CreatedByUserId = currentUserId,
            AllowReplies = dto.AllowReplies,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            IsActive = true,
            Participants = participantIds.Select(uid => new MessageConversationParticipant
            {
                UserId = uid,
                JoinedAtUtc = now,
                LastReadAtUtc = uid == currentUserId ? now : null,
                IsActive = true
            }).ToList()
        };

        await messagingRepository.AddConversationAsync(conversation, cancellationToken);
        await messagingRepository.SaveChangesAsync(cancellationToken);

        var loaded = await messagingRepository.GetConversationWithDetailsAsync(conversation.Id, cancellationToken) ?? conversation;
        var userMap = await messagingRepository.GetUserInfoMapAsync(participantIds, cancellationToken);
        return ServiceResult<ConversationSummaryDto>.Ok(MapConversationSummary(loaded, currentUserId, currentRole, userMap), 201);
    }

    public async Task<ServiceResult<ConversationSummaryDto>> StartOrGetBatchConversationAsync(
        int currentUserId,
        UserRole currentRole,
        StartBatchConversationDto dto,
        CancellationToken cancellationToken = default)
    {
        if (currentRole != UserRole.Teacher && currentRole != UserRole.Admin)
        {
            return ServiceResult<ConversationSummaryDto>.Fail("Only teachers or admins can initiate batch conversations.", 403);
        }

        if (currentRole == UserRole.Teacher &&
            !await messagingRepository.IsTeacherAuthorizedForBatchAsync(currentUserId, dto.BatchId, cancellationToken))
        {
            return ServiceResult<ConversationSummaryDto>.Fail("You are not authorized for this batch.", 403);
        }

        var participantIds = await messagingRepository.GetBatchParticipantUserIdsAsync(dto.BatchId, currentUserId, cancellationToken);
        var existing = await messagingRepository.GetBatchConversationAsync(dto.BatchId, cancellationToken);
        var now = DateTime.UtcNow;

        if (existing is not null)
        {
            var existingIds = existing.Participants.Select(p => p.UserId).ToHashSet();
            foreach (var uid in participantIds.Where(id => !existingIds.Contains(id)))
            {
                existing.Participants.Add(new MessageConversationParticipant { UserId = uid, JoinedAtUtc = now, IsActive = true });
            }
            existing.AllowReplies = dto.AllowReplies;
            await messagingRepository.SaveChangesAsync(cancellationToken);

            var map = await messagingRepository.GetUserInfoMapAsync(existing.Participants.Select(p => p.UserId), cancellationToken);
            return ServiceResult<ConversationSummaryDto>.Ok(MapConversationSummary(existing, currentUserId, currentRole, map));
        }

        var batches = currentRole == UserRole.Teacher
            ? await messagingRepository.GetTeacherAuthorizedBatchesAsync(currentUserId, cancellationToken)
            : await notificationRepository.GetAllBatchesAsync(cancellationToken);
        var batchName = batches.FirstOrDefault(b => b.Id == dto.BatchId)?.Label ?? $"Batch #{dto.BatchId}";

        var conversation = new MessageConversation
        {
            ConversationType = ConversationType.Batch,
            Title = string.IsNullOrWhiteSpace(dto.Title) ? $"{batchName} Discussion" : dto.Title.Trim(),
            BatchId = dto.BatchId,
            CreatedByUserId = currentUserId,
            AllowReplies = dto.AllowReplies,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            IsActive = true,
            Participants = participantIds.Select(uid => new MessageConversationParticipant
            {
                UserId = uid,
                JoinedAtUtc = now,
                LastReadAtUtc = uid == currentUserId ? now : null,
                IsActive = true
            }).ToList()
        };

        await messagingRepository.AddConversationAsync(conversation, cancellationToken);
        await messagingRepository.SaveChangesAsync(cancellationToken);

        var loaded = await messagingRepository.GetConversationWithDetailsAsync(conversation.Id, cancellationToken) ?? conversation;
        var userMap = await messagingRepository.GetUserInfoMapAsync(participantIds, cancellationToken);
        return ServiceResult<ConversationSummaryDto>.Ok(MapConversationSummary(loaded, currentUserId, currentRole, userMap), 201);
    }

    public async Task<ServiceResult<ConversationSummaryDto>> StartOrGetSupportConversationAsync(
        int currentUserId,
        UserRole currentRole,
        StartSupportConversationDto? dto,
        CancellationToken cancellationToken = default)
    {
        if (currentRole == UserRole.Admin)
        {
            return ServiceResult<ConversationSummaryDto>.Fail("Admins manage support conversations from the Support Inbox.", 400);
        }

        var existing = await messagingRepository.GetSupportConversationByUserAsync(currentUserId, cancellationToken);
        var now = DateTime.UtcNow;

        if (existing is null)
        {
            var adminIds = await messagingRepository.GetAdminUserIdsAsync(cancellationToken);
            var participantIds = adminIds.Append(currentUserId).Distinct().ToList();

            existing = new MessageConversation
            {
                ConversationType = ConversationType.Support,
                Title = "Platform Support",
                CreatedByUserId = currentUserId,
                AllowReplies = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
                IsActive = true,
                Participants = participantIds.Select(uid => new MessageConversationParticipant
                {
                    UserId = uid,
                    JoinedAtUtc = now,
                    LastReadAtUtc = uid == currentUserId ? now : null,
                    IsActive = true
                }).ToList(),
                SupportDetail = new SupportConversationDetail
                {
                    Status = SupportStatus.Open,
                    CreatedAtUtc = now
                }
            };

            await messagingRepository.AddConversationAsync(existing, cancellationToken);
            await messagingRepository.SaveChangesAsync(cancellationToken);
        }
        else if (existing.SupportDetail is not null && existing.SupportDetail.Status == SupportStatus.Resolved)
        {
            existing.SupportDetail.Status = SupportStatus.Open;
            existing.SupportDetail.ResolvedAtUtc = null;
            await messagingRepository.SaveChangesAsync(cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(dto?.InitialMessage))
        {
            await SendMessageAsync(currentUserId, currentRole, existing.Id, new SendMessageRequestDto
            {
                MessageText = dto.InitialMessage.Trim()
            }, cancellationToken);
        }

        var map = await messagingRepository.GetUserInfoMapAsync(existing.Participants.Select(p => p.UserId), cancellationToken);
        return ServiceResult<ConversationSummaryDto>.Ok(MapConversationSummary(existing, currentUserId, currentRole, map));
    }

    public async Task<ServiceResult<ConversationDetailDto>> GetConversationMessagesAsync(
        int currentUserId,
        UserRole currentRole,
        int conversationId,
        int? beforeMessageId,
        int take,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var conversation = await messagingRepository.GetConversationWithDetailsAsync(conversationId, cancellationToken);
        if (conversation is null || !conversation.IsActive)
        {
            return ServiceResult<ConversationDetailDto>.Fail("Conversation not found.", 404);
        }

        if (!HasAccess(conversation, currentUserId, currentRole))
        {
            return ServiceResult<ConversationDetailDto>.Fail("You do not have access to this conversation.", 403);
        }

        var safeTake = Math.Clamp(take, 10, 100);
        var messages = await messagingRepository.GetMessagesAsync(conversationId, beforeMessageId, safeTake, search, cancellationToken);
        var hasMore = messages.Count > 0 && await messagingRepository.HasOlderMessagesAsync(conversationId, messages[0].Id, cancellationToken);

        var userIds = conversation.Participants.Select(p => p.UserId)
            .Concat(messages.Select(m => m.SenderId))
            .Append(conversation.CreatedByUserId)
            .Distinct()
            .ToList();
        var userMap = await messagingRepository.GetUserInfoMapAsync(userIds, cancellationToken);

        var summary = MapConversationSummary(conversation, currentUserId, currentRole, userMap);
        var messageDtos = messages.Select(m => MapMessageDto(m, conversation, currentUserId, currentRole, userMap)).ToList();
        var attachments = await messagingRepository.GetConversationAttachmentsAsync(conversationId, cancellationToken);

        var contextCourses = new List<string>();
        var contextBatches = new List<string>();
        if (conversation.ConversationType == ConversationType.Direct && summary.OtherUserId.HasValue &&
            userMap.TryGetValue(summary.OtherUserId.Value, out var otherInfo))
        {
            var ctx = await messagingRepository.GetUserAcademicContextAsync(summary.OtherUserId.Value, otherInfo.Role, cancellationToken);
            contextCourses.AddRange(ctx.Courses);
            contextBatches.AddRange(ctx.Batches);
        }
        else if (conversation.ConversationType == ConversationType.Support && currentRole == UserRole.Admin)
        {
            if (userMap.TryGetValue(conversation.CreatedByUserId, out var ownerInfo))
            {
                var ctx = await messagingRepository.GetUserAcademicContextAsync(conversation.CreatedByUserId, ownerInfo.Role, cancellationToken);
                contextCourses.AddRange(ctx.Courses);
                contextBatches.AddRange(ctx.Batches);
            }
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(summary.CourseTitle)) contextCourses.Add(summary.CourseTitle);
            if (!string.IsNullOrWhiteSpace(summary.BatchName)) contextBatches.Add(summary.BatchName);
        }

        return ServiceResult<ConversationDetailDto>.Ok(new ConversationDetailDto
        {
            Conversation = summary,
            Messages = messageDtos,
            SharedAttachments = attachments.Select(a => new MessageAttachmentDto
            {
                Id = a.Id,
                FileName = a.FileName,
                FilePath = a.FilePath,
                FileType = a.FileType,
                FileSize = a.FileSize
            }).ToList(),
            ContextCourses = contextCourses,
            ContextBatches = contextBatches,
            HasMoreMessages = hasMore
        });
    }

    public async Task<ServiceResult<MessageDto>> SendMessageAsync(
        int currentUserId,
        UserRole currentRole,
        int conversationId,
        SendMessageRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        var conversation = await messagingRepository.GetConversationWithDetailsAsync(conversationId, cancellationToken);
        if (conversation is null || !conversation.IsActive)
        {
            return ServiceResult<MessageDto>.Fail("Conversation not found.", 404);
        }

        if (!HasAccess(conversation, currentUserId, currentRole))
        {
            return ServiceResult<MessageDto>.Fail("You do not have access to this conversation.", 403);
        }

        if (!conversation.AllowReplies && currentRole == UserRole.Student)
        {
            return ServiceResult<MessageDto>.Fail("Replies are disabled for this announcement.", 403);
        }

        var text = (dto.MessageText ?? string.Empty).Trim();
        var attachments = dto.Attachments ?? [];
        if (string.IsNullOrEmpty(text) && attachments.Count == 0)
        {
            return ServiceResult<MessageDto>.Fail("Message text or attachment is required.", 400);
        }

        var messageType = MessageType.Text;
        if (attachments.Count > 0)
        {
            var firstType = attachments[0].FileType ?? string.Empty;
            messageType = firstType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                ? MessageType.Image
                : MessageType.File;
            if (string.IsNullOrEmpty(text))
            {
                text = attachments[0].FileName;
            }
        }

        var now = DateTime.UtcNow;
        var message = new Message
        {
            ConversationId = conversationId,
            SenderId = currentUserId,
            MessageText = text,
            MessageType = messageType,
            ReplyToMessageId = dto.ReplyToMessageId,
            SentAtUtc = now,
            Attachments = attachments.Select(a => new MessageAttachment
            {
                FileName = a.FileName,
                FilePath = a.FilePath,
                FileType = a.FileType,
                FileSize = a.FileSize,
                UploadedAtUtc = now
            }).ToList()
        };

        conversation.UpdatedAtUtc = now;

        if (conversation.ConversationType == ConversationType.Support && conversation.SupportDetail is not null)
        {
            if (currentRole == UserRole.Admin)
            {
                conversation.SupportDetail.AssignedAdminId ??= currentUserId;
                if (conversation.SupportDetail.Status == SupportStatus.Open)
                {
                    conversation.SupportDetail.Status = SupportStatus.InProgress;
                }
            }
            else if (conversation.SupportDetail.Status == SupportStatus.Resolved)
            {
                conversation.SupportDetail.Status = SupportStatus.Open;
                conversation.SupportDetail.ResolvedAtUtc = null;
            }
        }

        if (currentRole == UserRole.Admin && conversation.ConversationType == ConversationType.Support
            && !conversation.Participants.Any(p => p.UserId == currentUserId))
        {
            conversation.Participants.Add(new MessageConversationParticipant
            {
                UserId = currentUserId,
                JoinedAtUtc = now,
                LastReadAtUtc = now,
                IsActive = true
            });
        }

        await messagingRepository.AddMessageAsync(message, cancellationToken);
        await messagingRepository.SaveChangesAsync(cancellationToken);

        var participantIds = conversation.Participants.Where(p => p.IsActive).Select(p => p.UserId).Distinct().ToList();
        if (conversation.ConversationType == ConversationType.Support)
        {
            var adminIds = await messagingRepository.GetAdminUserIdsAsync(cancellationToken);
            participantIds = participantIds.Concat(adminIds).Distinct().ToList();
        }

        var userMap = await messagingRepository.GetUserInfoMapAsync(participantIds.Append(currentUserId), cancellationToken);
        var messageDto = MapMessageDto(message, conversation, currentUserId, currentRole, userMap);

        var recipientIds = participantIds.Where(id => id != currentUserId).Distinct().ToList();
        await realtimeNotifier.BroadcastMessageAsync(conversationId, participantIds, messageDto, cancellationToken);

        if (recipientIds.Count > 0)
        {
            var isSupportReply = conversation.ConversationType == ConversationType.Support && currentRole == UserRole.Admin;
            var senderDisplayName = isSupportReply ? "Platform Support" : messageDto.SenderName;
            var notif = new Notification
            {
                SenderId = currentUserId,
                NotificationTitle = isSupportReply ? "New Support Reply" : $"New message from {senderDisplayName}",
                NotificationMessage = text.Length > 140 ? text[..140] + "..." : text,
                NotificationType = isSupportReply ? NotificationType.SupportReply : NotificationType.Message,
                TargetType = NotificationTargetType.User,
                TargetId = conversationId,
                LinkUrl = $"/Messages?conversationId={conversationId}",
                CreatedAtUtc = now,
                UserNotifications = recipientIds.Select(uid => new UserNotification
                {
                    UserId = uid,
                    IsRead = false
                }).ToList()
            };

            await notificationRepository.AddNotificationAsync(notif, cancellationToken);
            await notificationRepository.SaveChangesAsync(cancellationToken);

            foreach (var un in notif.UserNotifications)
            {
                await realtimeNotifier.BroadcastNotificationAsync([un.UserId], new NotificationDto
                {
                    Id = un.Id,
                    NotificationId = notif.Id,
                    Title = notif.NotificationTitle,
                    Message = notif.NotificationMessage,
                    NotificationType = notif.NotificationType.ToString(),
                    TargetType = notif.TargetType.ToString(),
                    LinkUrl = notif.LinkUrl,
                    IsRead = false,
                    CreatedAtUtc = now,
                    SenderName = senderDisplayName
                }, cancellationToken);
            }
        }

        return ServiceResult<MessageDto>.Ok(messageDto, 201);
    }

    public async Task<ServiceResult<object>> MarkConversationReadAsync(
        int currentUserId,
        UserRole currentRole,
        int conversationId,
        CancellationToken cancellationToken = default)
    {
        var conversation = await messagingRepository.GetConversationWithDetailsAsync(conversationId, cancellationToken);
        if (conversation is null)
        {
            return ServiceResult<object>.Fail("Conversation not found.", 404);
        }

        if (!HasAccess(conversation, currentUserId, currentRole))
        {
            return ServiceResult<object>.Fail("Access denied.", 403);
        }

        var unreadIds = await messagingRepository.GetUnreadMessageIdsAsync(conversationId, currentUserId, cancellationToken);
        var count = await messagingRepository.MarkUnreadMessagesAsReadAsync(conversationId, currentUserId, DateTime.UtcNow, cancellationToken);

        if (count > 0)
        {
            var participantIds = conversation.Participants.Select(p => p.UserId).Distinct().ToList();
            await realtimeNotifier.BroadcastMessagesReadAsync(conversationId, currentUserId, unreadIds, participantIds, cancellationToken);
        }

        return ServiceResult<object>.Ok(new { markedCount = count });
    }

    public async Task<ServiceResult<SupportDashboardDto>> GetSupportInboxAsync(
        int adminUserId,
        string? roleFilter,
        string? statusFilter,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var conversations = await messagingRepository.GetAllSupportConversationsAsync(cancellationToken);
        var ownerIds = conversations.Select(c => c.CreatedByUserId).Distinct().ToList();
        var userMap = await messagingRepository.GetUserInfoMapAsync(ownerIds, cancellationToken);

        var items = conversations.Select(c =>
        {
            userMap.TryGetValue(c.CreatedByUserId, out var owner);
            var lastMsg = c.Messages.OrderByDescending(m => m.SentAtUtc).FirstOrDefault();
            var unread = c.Messages.Count(m => m.SenderId != adminUserId && !m.ReadReceipts.Any(r => r.UserId == adminUserId));
            var status = c.SupportDetail?.Status.ToString() ?? nameof(SupportStatus.Open);

            return new SupportInboxItemDto
            {
                ConversationId = c.Id,
                UserId = c.CreatedByUserId,
                UserName = owner.FullName ?? $"User #{c.CreatedByUserId}",
                UserEmail = owner.Email ?? string.Empty,
                UserRole = owner.Role.ToString(),
                UserImagePath = owner.ImagePath,
                IsOnline = presenceService.IsOnline(c.CreatedByUserId),
                Status = status,
                LastMessageText = lastMsg?.MessageText,
                LastMessageAtUtc = lastMsg?.SentAtUtc ?? c.UpdatedAtUtc,
                UnreadCount = unread,
                CreatedAtUtc = c.CreatedAtUtc,
                ResolvedAtUtc = c.SupportDetail?.ResolvedAtUtc
            };
        }).ToList();

        var total = items.Count;
        var openCount = items.Count(i => i.Status != nameof(SupportStatus.Resolved));
        var resolvedCount = items.Count(i => i.Status == nameof(SupportStatus.Resolved));
        var unreadTotal = items.Sum(i => i.UnreadCount);

        IEnumerable<SupportInboxItemDto> filtered = items;
        if (!string.IsNullOrWhiteSpace(roleFilter) && !string.Equals(roleFilter, "all", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(i => string.Equals(i.UserRole, roleFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(statusFilter) && !string.Equals(statusFilter, "all", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(statusFilter, "unread", StringComparison.OrdinalIgnoreCase))
                filtered = filtered.Where(i => i.UnreadCount > 0);
            else if (string.Equals(statusFilter, "read", StringComparison.OrdinalIgnoreCase))
                filtered = filtered.Where(i => i.UnreadCount == 0);
            else
                filtered = filtered.Where(i => string.Equals(i.Status, statusFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(i =>
                i.UserName.ToLowerInvariant().Contains(term) ||
                i.UserEmail.ToLowerInvariant().Contains(term) ||
                (i.LastMessageText ?? string.Empty).ToLowerInvariant().Contains(term));
        }

        return ServiceResult<SupportDashboardDto>.Ok(new SupportDashboardDto
        {
            TotalConversations = total,
            OpenConversations = openCount,
            UnreadMessages = unreadTotal,
            ResolvedConversations = resolvedCount,
            Conversations = filtered.ToList()
        });
    }

    public async Task<ServiceResult<object>> UpdateSupportStatusAsync(
        int adminUserId,
        int conversationId,
        SupportStatus status,
        CancellationToken cancellationToken = default)
    {
        var conversation = await messagingRepository.GetConversationWithDetailsAsync(conversationId, cancellationToken);
        if (conversation is null || conversation.ConversationType != ConversationType.Support || conversation.SupportDetail is null)
        {
            return ServiceResult<object>.Fail("Support conversation not found.", 404);
        }

        conversation.SupportDetail.Status = status;
        conversation.SupportDetail.AssignedAdminId = adminUserId;
        conversation.SupportDetail.ResolvedAtUtc = status == SupportStatus.Resolved ? DateTime.UtcNow : null;
        conversation.UpdatedAtUtc = DateTime.UtcNow;

        await messagingRepository.SaveChangesAsync(cancellationToken);

        var participantIds = conversation.Participants.Select(p => p.UserId).Distinct().ToList();
        await realtimeNotifier.BroadcastSupportStatusChangedAsync(conversationId, status.ToString(), participantIds, cancellationToken);

        return ServiceResult<object>.Ok(new { conversationId, status = status.ToString() });
    }

    public async Task<bool> CanUserAccessConversationAsync(
        int userId,
        UserRole role,
        int conversationId,
        CancellationToken cancellationToken = default)
    {
        var conversation = await messagingRepository.GetConversationWithDetailsAsync(conversationId, cancellationToken);
        return conversation is not null && conversation.IsActive && HasAccess(conversation, userId, role);
    }

    private static bool HasAccess(MessageConversation conversation, int userId, UserRole role)
    {
        if (conversation.ConversationType == ConversationType.Support)
        {
            return role == UserRole.Admin || conversation.CreatedByUserId == userId;
        }

        return conversation.Participants.Any(p => p.UserId == userId && p.IsActive);
    }

    private ConversationSummaryDto MapConversationSummary(
        MessageConversation c,
        int currentUserId,
        UserRole currentRole,
        Dictionary<int, (string FullName, string Email, UserRole Role, string? Designation, string? ImagePath)> userMap)
    {
        var lastMsg = c.Messages.OrderByDescending(m => m.SentAtUtc).FirstOrDefault();
        var unreadCount = c.Messages.Count(m => !m.IsDeleted && m.SenderId != currentUserId && !m.ReadReceipts.Any(r => r.UserId == currentUserId));

        var dto = new ConversationSummaryDto
        {
            Id = c.Id,
            ConversationType = c.ConversationType.ToString(),
            CourseId = c.CourseId,
            BatchId = c.BatchId,
            CourseTitle = c.Course?.Title,
            BatchName = c.Batch?.BatchName,
            AllowReplies = c.AllowReplies,
            LastMessageText = lastMsg?.MessageText,
            LastMessageAtUtc = lastMsg?.SentAtUtc ?? c.UpdatedAtUtc,
            UnreadCount = unreadCount,
            SupportStatus = c.SupportDetail?.Status.ToString(),
            ParticipantCount = c.Participants.Count(p => p.IsActive)
        };

        if (c.ConversationType == ConversationType.Direct)
        {
            var other = c.Participants.FirstOrDefault(p => p.UserId != currentUserId);
            if (other is not null && userMap.TryGetValue(other.UserId, out var info))
            {
                dto.OtherUserId = other.UserId;
                dto.OtherUserName = info.FullName;
                dto.OtherUserRole = info.Role.ToString();
                dto.OtherUserDesignation = info.Designation;
                dto.OtherUserImagePath = info.ImagePath;
                dto.Title = info.FullName;
                dto.IsOnline = presenceService.IsOnline(other.UserId);
            }
        }
        else if (c.ConversationType == ConversationType.Support)
        {
            if (currentRole == UserRole.Admin)
            {
                if (userMap.TryGetValue(c.CreatedByUserId, out var owner))
                {
                    dto.OtherUserId = c.CreatedByUserId;
                    dto.OtherUserName = owner.FullName;
                    dto.OtherUserRole = owner.Role.ToString();
                    dto.OtherUserDesignation = owner.Designation;
                    dto.OtherUserImagePath = owner.ImagePath;
                    dto.Title = $"{owner.FullName} (Support)";
                    dto.IsOnline = presenceService.IsOnline(c.CreatedByUserId);
                }
                else
                {
                    dto.Title = "Support Ticket";
                }
            }
            else
            {
                dto.Title = "Platform Support";
                dto.OtherUserName = "Platform Support";
                dto.OtherUserRole = "Support";
                dto.OtherUserDesignation = "Official Help Desk";
                dto.IsOnline = true;
            }
        }
        else
        {
            dto.Title = string.IsNullOrWhiteSpace(c.Title)
                ? (c.Course?.Title ?? c.Batch?.BatchName ?? "Group Conversation")
                : c.Title;
        }

        return dto;
    }

    private static MessageDto MapMessageDto(
        Message m,
        MessageConversation conversation,
        int currentUserId,
        UserRole currentRole,
        Dictionary<int, (string FullName, string Email, UserRole Role, string? Designation, string? ImagePath)> userMap)
    {
        userMap.TryGetValue(m.SenderId, out var senderInfo);
        var hideAdminIdentity = conversation.ConversationType == ConversationType.Support
                                && currentRole != UserRole.Admin
                                && senderInfo.Role == UserRole.Admin;

        return new MessageDto
        {
            Id = m.Id,
            ConversationId = m.ConversationId,
            SenderId = hideAdminIdentity ? 0 : m.SenderId,
            SenderName = hideAdminIdentity ? "Platform Support" : (senderInfo.FullName ?? "User"),
            SenderRole = hideAdminIdentity ? "Support" : senderInfo.Role.ToString(),
            SenderImagePath = hideAdminIdentity ? null : senderInfo.ImagePath,
            MessageText = m.MessageText,
            MessageType = m.MessageType.ToString(),
            ReplyToMessageId = m.ReplyToMessageId,
            SentAtUtc = m.SentAtUtc,
            IsReadByOthers = m.ReadReceipts.Any(r => r.UserId != m.SenderId),
            Attachments = m.Attachments.Select(a => new MessageAttachmentDto
            {
                Id = a.Id,
                FileName = a.FileName,
                FilePath = a.FilePath,
                FileType = a.FileType,
                FileSize = a.FileSize
            }).ToList()
        };
    }
}
