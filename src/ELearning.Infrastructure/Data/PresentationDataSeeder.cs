using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ELearning.Domain.Entities;
using ELearning.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Infrastructure.Data;

public static class PresentationDataSeeder
{
    public static async Task SeedAsync(
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        if (await dbContext.AttendanceSessions.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var adminUser = await dbContext.Users.FirstAsync(u => u.Role == UserRole.Admin, cancellationToken);
        var teachers = await dbContext.Teachers.OrderBy(t => t.Id).ToListAsync(cancellationToken);
        var students = await dbContext.Students.OrderBy(s => s.Id).ToListAsync(cancellationToken);
        var courses = await dbContext.Courses
            .Include(c => c.Lessons)
            .Include(c => c.Batches)
            .Include(c => c.Weeks)
                .ThenInclude(w => w.Activities)
                    .ThenInclude(a => a.Questions)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        // 1. LessonProgresses (spread across 60 students)
        var lessonProgresses = new List<LessonProgress>();
        foreach (var course in courses)
        {
            var lessonList = course.Lessons.OrderBy(l => l.Order).ToList();
            for (var si = 0; si < Math.Min(60, students.Count); si++)
            {
                var student = students[si];
                var completedCount = (si % lessonList.Count) + 1;
                for (var li = 0; li < completedCount; li++)
                {
                    lessonProgresses.Add(new LessonProgress
                    {
                        StudentId = student.Id,
                        LessonId = lessonList[li].Id,
                        CompletedAtUtc = now.AddDays(-20 + li * 3)
                    });
                }
            }
        }
        await dbContext.LessonProgresses.AddRangeAsync(lessonProgresses, cancellationToken);

        // 2. ActivitySubmissions & ForumPosts (distributed across many students)
        var submissions = new List<ActivitySubmission>();
        var forumPosts = new List<ForumPost>();
        var allActivities = courses.SelectMany(c => c.Weeks).SelectMany(w => w.Activities).ToList();

        foreach (var activity in allActivities)
        {
            var teacher = teachers.FirstOrDefault(t => t.Id == activity.TeacherId) ?? teachers[0];

            if (activity.Type == ActivityType.Forum)
            {
                var rootPost = new ForumPost
                {
                    WeekActivityId = activity.Id,
                    UserId = teacher.UserId,
                    AuthorName = teacher.FullName,
                    AuthorRole = "Teacher",
                    Content = $"Welcome to {activity.Title}! Please share your thoughts, questions, or practical examples below.",
                    CreatedAtUtc = now.AddDays(-12)
                };
                await dbContext.ForumPosts.AddAsync(rootPost, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);

                var offset = (activity.Id * 7) % 70;
                for (var i = 0; i < 6; i++)
                {
                    var st = students[(offset + i) % students.Count];
                    var stPost = new ForumPost
                    {
                        WeekActivityId = activity.Id,
                        UserId = st.UserId,
                        AuthorName = st.FullName,
                        AuthorRole = "Student",
                        ParentPostId = rootPost.Id,
                        Content = $"Great topic! Studying {activity.Title} helped me connect theory with practical implementation.",
                        CreatedAtUtc = now.AddDays(-10 + i)
                    };
                    await dbContext.ForumPosts.AddAsync(stPost, cancellationToken);
                    await dbContext.SaveChangesAsync(cancellationToken);

                    if (i < 2)
                    {
                        var peer = students[(offset + i + 10) % students.Count];
                        forumPosts.Add(new ForumPost
                        {
                            WeekActivityId = activity.Id,
                            UserId = peer.UserId,
                            AuthorName = peer.FullName,
                            AuthorRole = "Student",
                            ParentPostId = stPost.Id,
                            Content = $"I agree with {st.FullName}! The examples from the lecture slides made it much clearer.",
                            CreatedAtUtc = now.AddDays(-9 + i)
                        });
                    }
                }
                continue;
            }

            // Submissions for Week 3 and Week 6 activities (25 distinct students per activity)
            var weekNum = courses.SelectMany(c => c.Weeks).First(w => w.Id == activity.CourseWeekId).WeekNumber;
            if (weekNum <= 6)
            {
                var startIdx = (activity.Id * 11) % 75;
                for (var i = 0; i < 25; i++)
                {
                    var st = students[(startIdx + i) % students.Count];
                    var scoreRatio = 0.65m + ((i % 7) * 0.05m);
                    var marks = Math.Round(activity.MaxMarks * Math.Min(scoreRatio, 0.98m), 1);

                    string? answersJson = null;
                    if (activity.Questions.Count > 0)
                    {
                        var dict = activity.Questions.ToDictionary(
                            q => q.Id.ToString(),
                            q => q.Type == QuestionType.ShortAnswer
                                ? "Applied modular design principles and verified edge cases."
                                : (i % 5 == 0 && q.Order == 2 ? "B" : "A"));
                        answersJson = JsonSerializer.Serialize(dict);
                    }

                    submissions.Add(new ActivitySubmission
                    {
                        WeekActivityId = activity.Id,
                        StudentId = st.Id,
                        SubmissionText = activity.Type is ActivityType.Assignment or ActivityType.LabReport
                            ? $"Submitted solution by {st.FullName} ({st.StudentId}) for {activity.Title}."
                            : null,
                        AttachmentPath = activity.Type is ActivityType.Assignment or ActivityType.LabReport
                            ? "/uploads/materials/581b57e029a24caf94aa7bf05f77aa9f.pdf"
                            : null,
                        AnswersJson = answersJson,
                        ObtainedMarks = marks,
                        Feedback = marks >= activity.MaxMarks * 0.8m
                            ? "Excellent work and clear explanation."
                            : "Good attempt. Review the core steps for full credit.",
                        IsAutoEvaluated = activity.Type == ActivityType.Quiz,
                        IsEvaluated = true,
                        IsPublished = true,
                        StartedAtUtc = now.AddDays(-5).AddMinutes(-25),
                        SubmittedAtUtc = now.AddDays(-5),
                        EvaluatedAtUtc = now.AddDays(-4)
                    });
                }
            }
        }
        await dbContext.ForumPosts.AddRangeAsync(forumPosts, cancellationToken);
        await dbContext.ActivitySubmissions.AddRangeAsync(submissions, cancellationToken);

        // 3. AttendanceSessions & AttendanceRecords
        var sections = new[] { "A", "B", "C", "D" };
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var course in courses)
        {
            var teacherId = course.TeacherId ?? teachers[0].Id;
            for (var sIdx = 0; sIdx < sections.Length; sIdx++)
            {
                var sec = sections[sIdx];
                var secStudents = students.Where(s => s.Section == sec).ToList();

                for (var d = 0; d < 2; d++)
                {
                    var session = new AttendanceSession
                    {
                        CourseId = course.Id,
                        TeacherId = teacherId,
                        SessionDate = today.AddDays(-(sIdx + d * 4 + 1)),
                        Batch = "70",
                        Section = sec,
                        Topic = $"{course.CourseCode} Lecture Session {d + 1} (Section {sec})",
                        CreatedAtUtc = now.AddDays(-(sIdx + d * 4 + 1))
                    };

                    for (var i = 0; i < secStudents.Count; i++)
                    {
                        var status = (i + d) % 10 == 0
                            ? AttendanceStatus.Absent
                            : ((i + d) % 7 == 0 ? AttendanceStatus.Late : AttendanceStatus.Present);

                        session.Records.Add(new AttendanceRecord
                        {
                            StudentId = secStudents[i].Id,
                            Status = status,
                            Remarks = status == AttendanceStatus.Late ? "Arrived 5 mins late" : null,
                            MarkedAtUtc = session.CreatedAtUtc
                        });
                    }

                    await dbContext.AttendanceSessions.AddAsync(session, cancellationToken);
                }
            }
        }

        // 4. ClassSchedules & ClassScheduleStudents
        var scheduleDays = new[]
        {
            DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday
        };

        for (var ci = 0; ci < courses.Count; ci++)
        {
            var course = courses[ci];
            var batchId = course.Batches.First().Id;
            for (var sIdx = 0; sIdx < sections.Length; sIdx++)
            {
                var sec = sections[sIdx];
                var secStudents = students.Where(s => s.Section == sec).ToList();
                var startHour = 9 + ((ci + sIdx) % 5);

                var schedule = new ClassSchedule
                {
                    CourseId = course.Id,
                    CourseBatchId = batchId,
                    TeacherId = course.TeacherId,
                    DayOfWeek = scheduleDays[(ci + sIdx) % scheduleDays.Length],
                    StartTime = new TimeSpan(startHour, 0, 0),
                    EndTime = new TimeSpan(startHour + 1, 30, 0),
                    Section = sec,
                    Room = $"Room {301 + ci * 10 + sIdx}",
                    Notes = $"{course.Title} regular class for Batch 70 Section {sec}",
                    IsActive = true,
                    CreatedByUserId = adminUser.Id,
                    CreatedAtUtc = now.AddDays(-30),
                    UpdatedAtUtc = now.AddDays(-30)
                };

                foreach (var st in secStudents)
                {
                    schedule.ClassStudents.Add(new ClassScheduleStudent
                    {
                        StudentId = st.Id,
                        AssignedAtUtc = now.AddDays(-30)
                    });
                }

                await dbContext.ClassSchedules.AddAsync(schedule, cancellationToken);
            }
        }

        // 5. Messaging: Conversations, Participants, Messages, Attachments, ReadReceipts, SupportDetails
        foreach (var course in courses)
        {
            var teacher = teachers.FirstOrDefault(t => t.Id == course.TeacherId) ?? teachers[0];
            var conv = new MessageConversation
            {
                ConversationType = ConversationType.Course,
                Title = $"{course.CourseCode}: {course.Title} - Group Chat",
                CourseId = course.Id,
                BatchId = course.Batches.First().Id,
                CreatedByUserId = teacher.UserId,
                AllowReplies = true,
                CreatedAtUtc = now.AddDays(-20),
                UpdatedAtUtc = now.AddHours(-2),
                IsActive = true
            };

            conv.Participants.Add(new MessageConversationParticipant
            {
                UserId = teacher.UserId,
                JoinedAtUtc = now.AddDays(-20),
                LastReadAtUtc = now.AddHours(-1)
            });

            foreach (var st in students.Take(25))
            {
                conv.Participants.Add(new MessageConversationParticipant
                {
                    UserId = st.UserId,
                    JoinedAtUtc = now.AddDays(-20),
                    LastReadAtUtc = now.AddHours(-3)
                });
            }

            await dbContext.MessageConversations.AddAsync(conv, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            var msg1 = new Message
            {
                ConversationId = conv.Id,
                SenderId = teacher.UserId,
                MessageText = $"Welcome to {course.Title}! Week 3 and Week 6 materials and quizzes are now live.",
                MessageType = MessageType.Text,
                SentAtUtc = now.AddDays(-5)
            };
            await dbContext.Messages.AddAsync(msg1, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            var stSender = students[course.Id % students.Count];
            var msg2 = new Message
            {
                ConversationId = conv.Id,
                SenderId = stSender.UserId,
                MessageText = "Thank you! Could you confirm the syllabus coverage for the Week 6 Midterm Examination?",
                MessageType = MessageType.Text,
                ReplyToMessageId = msg1.Id,
                SentAtUtc = now.AddDays(-4)
            };
            await dbContext.Messages.AddAsync(msg2, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            var msg3 = new Message
            {
                ConversationId = conv.Id,
                SenderId = teacher.UserId,
                MessageText = "Weeks 1 through 6 are covered. I have attached the overview diagram here.",
                MessageType = MessageType.Image,
                ReplyToMessageId = msg2.Id,
                SentAtUtc = now.AddDays(-3)
            };
            msg3.Attachments.Add(new MessageAttachment
            {
                FileName = "course-overview.png",
                FilePath = "/uploads/messages/2098cdfea9b346478bb1411aff03f456.png",
                FileType = "image/png",
                FileSize = 48210,
                UploadedAtUtc = now.AddDays(-3)
            });
            await dbContext.Messages.AddAsync(msg3, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            await dbContext.MessageReadReceipts.AddRangeAsync(
                new MessageReadReceipt { MessageId = msg1.Id, UserId = stSender.UserId, ReadAtUtc = now.AddDays(-4) },
                new MessageReadReceipt { MessageId = msg2.Id, UserId = teacher.UserId, ReadAtUtc = now.AddDays(-3) },
                new MessageReadReceipt { MessageId = msg3.Id, UserId = stSender.UserId, ReadAtUtc = now.AddDays(-2) }
            );
        }

        // Support conversations
        for (var i = 0; i < 2; i++)
        {
            var st = students[i * 5];
            var supportConv = new MessageConversation
            {
                ConversationType = ConversationType.Support,
                Title = i == 0 ? "Quiz Timer Clarification" : "Profile Update Request",
                CreatedByUserId = st.UserId,
                AllowReplies = true,
                CreatedAtUtc = now.AddDays(-6 + i),
                UpdatedAtUtc = now.AddDays(-2 + i),
                IsActive = true
            };
            supportConv.Participants.Add(new MessageConversationParticipant { UserId = st.UserId, JoinedAtUtc = now.AddDays(-6 + i) });
            supportConv.Participants.Add(new MessageConversationParticipant { UserId = adminUser.Id, JoinedAtUtc = now.AddDays(-6 + i) });
            supportConv.SupportDetail = new SupportConversationDetail
            {
                Status = i == 0 ? SupportStatus.Open : SupportStatus.Resolved,
                AssignedAdminId = adminUser.Id,
                ResolvedAtUtc = i == 0 ? null : now.AddDays(-1),
                CreatedAtUtc = now.AddDays(-6 + i)
            };
            supportConv.Messages.Add(new Message
            {
                SenderId = st.UserId,
                MessageText = i == 0
                    ? "Hello Support, can I review my Week 3 quiz answers after the deadline?"
                    : "Hello Admin, my student profile address has been updated successfully. Thank you!",
                MessageType = MessageType.Text,
                SentAtUtc = now.AddDays(-6 + i)
            });
            await dbContext.MessageConversations.AddAsync(supportConv, cancellationToken);
        }

        // 6. Notifications & UserNotifications
        var notif1 = new Notification
        {
            SenderId = adminUser.Id,
            NotificationTitle = "Week 6 Midterm Examination Schedule Published",
            NotificationMessage = "Midterm examinations for all 5 courses (Digital Logic Design, DLD Lab, DISCRETE MATH, Web Technologies and programming, and Lab) are open in Week 6.",
            NotificationType = NotificationType.Announcement,
            TargetType = NotificationTargetType.AllStudents,
            LinkUrl = "/Courses",
            CreatedAtUtc = now.AddDays(-3)
        };
        var notif2 = new Notification
        {
            SenderId = teachers[0].UserId,
            NotificationTitle = "Web Technologies Course Materials Uploaded",
            NotificationMessage = "All lecture slides, PDFs, and assessment strategy guides for Web Technologies and programming are now available in the course workspace.",
            NotificationType = NotificationType.Activity,
            TargetType = NotificationTargetType.Course,
            TargetId = courses.First(c => c.CourseCode == "CSE-3201").Id,
            LinkUrl = "/Courses",
            CreatedAtUtc = now.AddDays(-2)
        };
        var notif3 = new Notification
        {
            SenderId = adminUser.Id,
            NotificationTitle = "Faculty Grading Reminder",
            NotificationMessage = "Please review Week 3 and Week 6 assignment submissions and publish marks for Batch 70.",
            NotificationType = NotificationType.General,
            TargetType = NotificationTargetType.AllTeachers,
            LinkUrl = "/Teacher",
            CreatedAtUtc = now.AddDays(-1)
        };

        await dbContext.Notifications.AddRangeAsync(notif1, notif2, notif3);
        await dbContext.SaveChangesAsync(cancellationToken);

        var userNotifs = new List<UserNotification>();
        foreach (var st in students)
        {
            userNotifs.Add(new UserNotification
            {
                NotificationId = notif1.Id,
                UserId = st.UserId,
                IsRead = st.Id % 3 == 0,
                ReadAtUtc = st.Id % 3 == 0 ? now.AddDays(-1) : null
            });
            userNotifs.Add(new UserNotification
            {
                NotificationId = notif2.Id,
                UserId = st.UserId,
                IsRead = st.Id % 2 == 0,
                ReadAtUtc = st.Id % 2 == 0 ? now.AddHours(-12) : null
            });
        }
        foreach (var t in teachers)
        {
            userNotifs.Add(new UserNotification
            {
                NotificationId = notif3.Id,
                UserId = t.UserId,
                IsRead = false
            });
        }
        await dbContext.UserNotifications.AddRangeAsync(userNotifs, cancellationToken);

        // 7. AiChatMessages
        var aiMessages = new List<AiChatMessage>();
        for (var i = 0; i < 10; i++)
        {
            var st = students[i * 7];
            aiMessages.Add(new AiChatMessage
            {
                UserId = st.UserId,
                Role = "user",
                Content = "What are my upcoming quizzes and exams this week?",
                PredictedIntent = "course_schedule",
                CreatedAtUtc = now.AddHours(-10 + i)
            });
            aiMessages.Add(new AiChatMessage
            {
                UserId = st.UserId,
                Role = "assistant",
                Content = "You have Week 3 and Week 6 Quizzes, Forums, Assignments, and the Week 6 Midterm Examination across your 5 enrolled courses.",
                PredictedIntent = "course_schedule",
                CreatedAtUtc = now.AddHours(-10 + i).AddSeconds(2)
            });
        }
        await dbContext.AiChatMessages.AddRangeAsync(aiMessages, cancellationToken);

        // 8. RefreshTokens
        var sampleUsers = new[] { adminUser.Id, teachers[0].UserId, students[0].UserId, students[1].UserId, students[2].UserId };
        foreach (var uid in sampleUsers)
        {
            var rawToken = $"seed-token-{uid}-{Guid.NewGuid():N}";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
            await dbContext.RefreshTokens.AddAsync(new RefreshToken
            {
                UserId = uid,
                TokenHash = hash,
                ExpiresAtUtc = now.AddDays(14),
                CreatedAtUtc = now
            }, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
