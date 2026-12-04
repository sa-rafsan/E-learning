using ELearning.Domain.Entities;
using ELearning.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Infrastructure.Data;

public static class CourseDataSeeder
{
    private record CourseSeedSpec(
        string Title,
        string CourseCode,
        string Description,
        string Category,
        int DurationHours,
        string TeacherName,
        string CoTeacherName,
        string ImagePath,
        string Schedule,
        string[] WeekTitles,
        (string Title, string Summary, int Minutes)[] Lessons);

    private static readonly (int WeekNumber, string Title, string FileName)[] WebTechMaterials =
    [
        (1, "CSE 06132228 Web Technologies and Programming Syllabus", "CSE 06132228 Web Technologies and programming.pdf"),
        (1, "Assessment Strategy of WUB", "Assessment Strategy of WUB.pdf"),
        (1, "Lecture 1: Introduction to Web Technologies", "Lecture_1.pptx (2).pdf"),
        (2, "Lecture 2: Overview of Computer Networks", "Lecture_2_overview of computer network.pptx (1).pdf"),
        (2, "Web Technologies Lecture 02 (PDF)", "Web Technologies and programming Lecture 02.pptx.pdf"),
        (2, "Web Technologies Lecture 02 (PPTX)", "Web Technologies and programming Lecture 02.pptx"),
        (3, "Web Technologies Lecture 03", "Web Technologies and programming Lecture 03.pdf"),
        (4, "Web Technologies Lecture 04", "Web Technologies and programming Lecture 04.pptx.pdf"),
        (5, "Web Technologies Lecture 05", "Web Technologies and Programming Lecture 05.pdf"),
        (6, "Client-Side JavaScript", "Client-Side JavaScript.pdf"),
        (7, "Lecture 07: Web Hosting & Deployment", "Web Hosting_Lcture 07.pptx.pdf"),
        (8, "Lecture 08: Server-Side Programming", "Web Technologies and programming L8 .pptx.pdf"),
        (9, "Lecture 09: Full-Stack Web Integration", "Web Technologies and programming L9.pptx"),
        (10, "Python Basics for Web Backends", "Pythoon Basic .pptx.pdf")
    ];

    public static async Task SeedAsync(
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        if (await dbContext.Courses.AnyAsync(cancellationToken))
        {
            return;
        }

        var teachers = await dbContext.Teachers
            .ToDictionaryAsync(t => t.FullName, t => t, cancellationToken);

        var students = await dbContext.Students
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);

        var specs = new[]
        {
            new CourseSeedSpec(
                Title: "Digital Logic Design",
                CourseCode: "CSE-2101",
                Description: "Number systems, Boolean algebra, logic gates, combinational and sequential circuit design, Karnaugh maps, flip-flops, counters, and registers.",
                Category: "Core Systems",
                DurationHours: 36,
                TeacherName: "Tanvir Ahmed",
                CoTeacherName: "Farhana Islam",
                ImagePath: "/uploads/courses/02dcfd4094134f6f90a1147f84c8fa48.jpg",
                Schedule: "Sun & Tue 09:00 AM - 10:30 AM",
                WeekTitles:
                [
                    "Number Systems & Binary Codes", "Boolean Algebra & Logic Gates", "Minimization with Karnaugh Maps",
                    "Combinational Logic Circuits", "Adders, Subtractors & Comparators", "Multiplexers, Decoders & Midterm Review",
                    "Latches & Flip-Flops", "Sequential Circuit Analysis", "Registers & Shift Registers",
                    "Synchronous & Asynchronous Counters", "Memory & Programmable Logic", "System Design & Final Review"
                ],
                Lessons:
                [
                    ("Binary, Octal & Hexadecimal Systems", "Convert between number bases and represent signed integers.", 25),
                    ("Boolean Theorems & De Morgan's Laws", "Simplify algebraic expressions using fundamental logic identities.", 30),
                    ("Karnaugh Map Simplification", "Minimize 3-variable and 4-variable SOP/POS functions.", 35),
                    ("Combinational Building Blocks", "Design multiplexers, demultiplexers, encoders, and decoders.", 32),
                    ("Flip-Flops & State Machines", "Analyze SR, JK, D, and T flip-flops in sequential circuits.", 40)
                ]),
            new CourseSeedSpec(
                Title: "Digital Logic Design Lab",
                CourseCode: "CSE-2102",
                Description: "Hands-on laboratory implementation of logic gates, combinational circuits, flip-flops, counters, and FPGA/Logisim simulation.",
                Category: "Hardware Lab",
                DurationHours: 24,
                TeacherName: "Farhana Islam",
                CoTeacherName: "Tanvir Ahmed",
                ImagePath: "/uploads/courses/0946eb7bd8484a23b6e2768ddfff0522.jpg",
                Schedule: "Mon 02:00 PM - 04:30 PM",
                WeekTitles:
                [
                    "Lab Safety & Basic Gate ICs", "Universal Gates (NAND/NOR) Lab", "Half & Full Adder Breadboard Lab",
                    "Code Converters & Comparator Lab", "Multiplexer & Decoder Implementation", "7-Segment Display & Midterm Practical",
                    "SR & D Flip-Flop Verification", "JK Flip-Flop & Toggling Lab", "4-Bit Shift Register Lab",
                    "Ripple & Synchronous Counter Lab", "Traffic Light FSM Simulation", "Final Hardware Project Demo"
                ],
                Lessons:
                [
                    ("IC Pinouts & Truth Table Verification", "Verify 74xx series logic gate ICs on breadboards.", 45),
                    ("Adder & Subtractor Circuit Assembly", "Build and test a 4-bit ripple-carry adder.", 50),
                    ("Seven-Segment Decoder Wiring", "Drive a 7-segment LED display using 7447 BCD decoder.", 45),
                    ("Sequential Counter & Clocking", "Construct a mod-10 synchronous counter with 555 timer.", 55)
                ]),
            new CourseSeedSpec(
                Title: "DISCRETE MATH",
                CourseCode: "CSE-1201",
                Description: "Propositional and predicate logic, proof techniques, sets, functions, relations, combinatorics, recurrence relations, and graph theory.",
                Category: "Mathematics",
                DurationHours: 36,
                TeacherName: "Nadia Williams",
                CoTeacherName: "Ayesha Rahman",
                ImagePath: "/uploads/courses/1d49df15aba7473fb16f44885b3c1cef.png",
                Schedule: "Sun & Wed 11:00 AM - 12:30 PM",
                WeekTitles:
                [
                    "Propositional Logic & Truth Tables", "Predicates & Quantifiers", "Rules of Inference & Proof Methods",
                    "Set Theory & Set Operations", "Functions, Sequences & Summations", "Relations, Equivalence & Midterm Review",
                    "Mathematical Induction & Recursion", "Counting Principles & Pigeonhole", "Permutations & Combinations",
                    "Discrete Probability Basics", "Graph Theory & Connectivity", "Trees, Shortest Paths & Review"
                ],
                Lessons:
                [
                    ("Propositional Equivalences", "Master tautologies, contradictions, and logical equivalences.", 28),
                    ("Direct, Contradiction & Induction Proofs", "Write rigorous mathematical proofs for computer science.", 35),
                    ("Sets, Functions & Cardinality", "Explore bijections, countable sets, and power sets.", 30),
                    ("Combinatorics & Pigeonhole Principle", "Solve counting problems using permutations and combinations.", 32),
                    ("Graphs & Spanning Trees", "Analyze Euler/Hamilton paths and minimum spanning trees.", 38)
                ]),
            new CourseSeedSpec(
                Title: "Web Technologies and programming",
                CourseCode: "CSE-3201",
                Description: "Comprehensive web engineering covering HTTP, computer networks, HTML5, CSS3, client-side JavaScript, web hosting, Python backends, and full-stack integration.",
                Category: "Web Engineering",
                DurationHours: 42,
                TeacherName: "Ayesha Rahman",
                CoTeacherName: "Marcus Chen",
                ImagePath: "/uploads/courses/444c8c6039cc40d38ce8e280d180a306.png",
                Schedule: "Tue & Thu 10:30 AM - 12:00 PM",
                WeekTitles:
                [
                    "Course Overview & Web Fundamentals", "Computer Networks & HTTP Protocol", "HTML5 Semantic Structure & Forms",
                    "CSS3 Layout, Flexbox & Grid", "Responsive Design & UI Frameworks", "Client-Side JavaScript & Midterm Exam",
                    "Web Hosting, DNS & Deployment", "Server-Side Programming Architecture", "Full-Stack API Integration",
                    "Python Basics for Web Services", "Authentication, Security & Sessions", "Final Project & Course Wrap-Up"
                ],
                Lessons:
                [
                    ("Web Architecture & Computer Networks", "Understand DNS, TCP/IP, HTTP request/response, and browsers.", 26),
                    ("Semantic HTML5 & Accessible Forms", "Structure modern web documents with semantic elements.", 30),
                    ("Modern CSS3 & Responsive Layouts", "Build responsive grids with Flexbox and CSS Grid.", 34),
                    ("Client-Side JavaScript & DOM", "Manipulate the DOM and handle asynchronous fetch calls.", 40),
                    ("Web Hosting & Backend Basics", "Deploy web apps and build APIs with Python/server stacks.", 36)
                ]),
            new CourseSeedSpec(
                Title: "Web Technologies and programming lab",
                CourseCode: "CSE-3202",
                Description: "Practical lab course implementing responsive web pages, interactive JavaScript apps, REST APIs, and live web hosting deployments.",
                Category: "Web Lab",
                DurationHours: 24,
                TeacherName: "Marcus Chen",
                CoTeacherName: "Ayesha Rahman",
                ImagePath: "/uploads/courses/7e84dcab11b64335b220b3add4e45eb4.jpg",
                Schedule: "Thu 02:00 PM - 04:30 PM",
                WeekTitles:
                [
                    "Dev Environment & Git Setup", "HTML5 Portfolio Page Lab", "CSS3 Flexbox & Grid Lab",
                    "Bootstrap / Tailwind UI Lab", "JavaScript DOM & Events Lab", "Form Validation & Midterm Lab Exam",
                    "Deploying Static Sites & Hosting", "Fetch API & JSON Integration Lab", "Backend Routing & CRUD Lab",
                    "Python Web Script Lab", "Authentication & Session Lab", "Capstone Web App Demo"
                ],
                Lessons:
                [
                    ("Building a Responsive Landing Page", "Code a multi-section responsive page with CSS Grid.", 45),
                    ("Interactive DOM & Fetch Lab", "Create a live search and filter UI using JavaScript.", 50),
                    ("REST API & Form Handling Lab", "Connect frontend forms to backend endpoints with validation.", 50),
                    ("Full-Stack Deployment Lab", "Package and host a complete web application.", 45)
                ])
        };

        var semesterStart = new DateOnly(2026, 10, 1);
        var now = DateTime.UtcNow;

        foreach (var spec in specs)
        {
            teachers.TryGetValue(spec.TeacherName, out var primaryTeacher);
            teachers.TryGetValue(spec.CoTeacherName, out var coTeacher);
            var teacherId = primaryTeacher?.Id ?? teachers.Values.First().Id;

            var course = new Course
            {
                Title = spec.Title,
                CourseCode = spec.CourseCode,
                Description = spec.Description,
                Instructor = primaryTeacher?.FullName ?? spec.TeacherName,
                TeacherId = teacherId,
                Category = spec.Category,
                DurationHours = spec.DurationHours,
                DurationWeeks = 12,
                Status = CourseStatus.Active,
                IsPublished = true,
                ImagePath = spec.ImagePath,
                CreatedAtUtc = now.AddDays(-45)
            };

            for (var li = 0; li < spec.Lessons.Length; li++)
            {
                var lesson = spec.Lessons[li];
                course.Lessons.Add(new Lesson
                {
                    Title = lesson.Title,
                    Summary = lesson.Summary,
                    DurationMinutes = lesson.Minutes,
                    Order = li + 1
                });
            }

            await dbContext.Courses.AddAsync(course, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            var batch = new CourseBatch
            {
                CourseId = course.Id,
                MasterBatchId = 1,
                BatchName = "Batch 70",
                BatchCode = $"{spec.CourseCode}-B70",
                StartDate = semesterStart,
                EndDate = semesterStart.AddDays(84),
                Schedule = spec.Schedule,
                Status = BatchStatus.Active,
                CreatedAtUtc = now.AddDays(-44)
            };

            await dbContext.CourseBatches.AddAsync(batch, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            for (var secId = 1; secId <= 4; secId++)
            {
                await dbContext.CourseBatchSections.AddAsync(new CourseBatchSection
                {
                    CourseBatchId = batch.Id,
                    MasterSectionId = secId
                }, cancellationToken);
            }

            await dbContext.BatchTeachers.AddAsync(new BatchTeacher
            {
                CourseBatchId = batch.Id,
                TeacherId = teacherId,
                AssignedAtUtc = now.AddDays(-44)
            }, cancellationToken);

            if (coTeacher is not null && coTeacher.Id != teacherId)
            {
                await dbContext.BatchTeachers.AddAsync(new BatchTeacher
                {
                    CourseBatchId = batch.Id,
                    TeacherId = coTeacher.Id,
                    AssignedAtUtc = now.AddDays(-44)
                }, cancellationToken);
            }

            foreach (var student in students)
            {
                await dbContext.CourseEnrollments.AddAsync(new CourseEnrollment
                {
                    CourseId = course.Id,
                    CourseBatchId = batch.Id,
                    StudentId = student.Id,
                    EnrolledAtUtc = now.AddDays(-42)
                }, cancellationToken);
            }

            var isWebTech = spec.CourseCode is "CSE-3201" or "CSE-3202";
            var isLab = spec.CourseCode is "CSE-2102" or "CSE-3202";

            for (var weekNum = 1; weekNum <= 12; weekNum++)
            {
                var weekStart = semesterStart.AddDays((weekNum - 1) * 7);
                var weekEnd = weekStart.AddDays(6);
                var weekTitle = spec.WeekTitles[weekNum - 1];

                var week = new CourseWeek
                {
                    CourseId = course.Id,
                    WeekNumber = weekNum,
                    Title = $"Week {weekNum}: {weekTitle}",
                    Description = $"Structured lectures, readings, and practical exercises covering {weekTitle} in {spec.Title}.",
                    LearningObjectives = $"Understand and apply core concepts of {weekTitle}.",
                    AssignedTeacherId = teacherId,
                    StartDate = weekStart,
                    EndDate = weekEnd
                };

                week.Topics.Add(new WeekTopic
                {
                    Title = $"{weekTitle} - Core Concepts",
                    Description = $"Foundational theory and walkthrough for {weekTitle}.",
                    Order = 1
                });
                week.Topics.Add(new WeekTopic
                {
                    Title = $"{weekTitle} - Practice & Examples",
                    Description = $"Worked examples and problem-solving session for {weekTitle}.",
                    Order = 2
                });

                if (isWebTech)
                {
                    var matched = WebTechMaterials.Where(m => m.WeekNumber == weekNum).ToList();
                    foreach (var mat in matched)
                    {
                        var ext = Path.GetExtension(mat.FileName).ToLowerInvariant();
                        week.Materials.Add(new WeekMaterial
                        {
                            Title = mat.Title,
                            MaterialType = ext == ".pdf" ? "PDF" : "Slides",
                            FilePath = $"/uploads/materials/webtech/{Uri.EscapeDataString(mat.FileName)}",
                            UploadedAtUtc = now.AddDays(-40 + weekNum * 2)
                        });
                    }

                    if (matched.Count == 0)
                    {
                        week.Materials.Add(new WeekMaterial
                        {
                            Title = $"Week {weekNum} Lab & Reference Guide ({weekTitle})",
                            MaterialType = "PDF",
                            FilePath = "/uploads/materials/webtech/" + Uri.EscapeDataString("CSE 06132228 Web Technologies and programming.pdf"),
                            UploadedAtUtc = now.AddDays(-40 + weekNum * 2)
                        });
                    }
                }
                else
                {
                    var samplePdfs = new[]
                    {
                        "/uploads/materials/581b57e029a24caf94aa7bf05f77aa9f.pdf",
                        "/uploads/materials/8cecbfb26cdb47b987fbadb20994e854.pdf",
                        "/uploads/materials/bd49111db7dd4d53a78dbae4f1ab2fca.pdf"
                    };
                    week.Materials.Add(new WeekMaterial
                    {
                        Title = $"{spec.CourseCode} Week {weekNum} Lecture Notes - {weekTitle}",
                        MaterialType = "PDF",
                        FilePath = samplePdfs[(weekNum - 1) % samplePdfs.Length],
                        UploadedAtUtc = now.AddDays(-40 + weekNum * 2)
                    });
                }

                // Every 3 weeks: Quiz, Forum, Assignment (+ LabReport for lab courses)
                if (weekNum % 3 == 0)
                {
                    var activityStart = now.AddDays(-35 + weekNum * 3);
                    var activityEnd = now.AddDays(14);

                    var quiz = new WeekActivity
                    {
                        CourseWeekId = week.Id,
                        CourseBatchId = batch.Id,
                        TeacherId = teacherId,
                        Type = ActivityType.Quiz,
                        Title = $"{spec.CourseCode} Week {weekNum} Quiz: {weekTitle}",
                        Instructions = $"Answer all 5 questions covering Weeks {weekNum - 2} to {weekNum}. Time limit: 20 minutes.",
                        MaxMarks = 20,
                        PassingMarks = 10,
                        StartAtUtc = activityStart,
                        EndAtUtc = activityEnd,
                        SubmissionDeadlineUtc = activityEnd,
                        TimeLimitMinutes = 20,
                        AllowLateSubmission = false,
                        Status = ActivityStatus.Published,
                        CreatedAtUtc = activityStart
                    };

                    for (var q = 1; q <= 5; q++)
                    {
                        quiz.Questions.Add(new ActivityQuestion
                        {
                            QuestionText = $"[{spec.CourseCode} W{weekNum} Q{q}] Which statement accurately describes {weekTitle} concept #{q}?",
                            Type = q == 5 ? QuestionType.TrueFalse : QuestionType.Mcq,
                            OptionA = q == 5 ? "True" : $"Primary principle of {weekTitle} ({q})",
                            OptionB = q == 5 ? "False" : "Unrelated legacy convention",
                            OptionC = q == 5 ? null : "Deprecated hardware-only rule",
                            OptionD = q == 5 ? null : "None of the above",
                            CorrectOption = "A",
                            Marks = 4,
                            Order = q
                        });
                    }
                    week.Activities.Add(quiz);

                    week.Activities.Add(new WeekActivity
                    {
                        CourseWeekId = week.Id,
                        CourseBatchId = batch.Id,
                        TeacherId = teacherId,
                        Type = ActivityType.Forum,
                        Title = $"Week {weekNum} Discussion Forum: {weekTitle}",
                        Instructions = $"Share your key takeaways, real-world use cases, or questions about {weekTitle}. Reply to at least one classmate.",
                        MaxMarks = 10,
                        PassingMarks = 5,
                        StartAtUtc = activityStart,
                        EndAtUtc = activityEnd,
                        SubmissionDeadlineUtc = activityEnd,
                        AllowLateSubmission = true,
                        Status = ActivityStatus.Published,
                        CreatedAtUtc = activityStart
                    });

                    week.Activities.Add(new WeekActivity
                    {
                        CourseWeekId = week.Id,
                        CourseBatchId = batch.Id,
                        TeacherId = teacherId,
                        Type = ActivityType.Assignment,
                        Title = $"Week {weekNum} Assignment: {weekTitle}",
                        Instructions = $"Complete the structured problem set for {weekTitle} and submit your PDF or written solution before the deadline.",
                        RequiredTasks = $"1. Solve all exercises for {weekTitle}.\n2. Document your approach clearly.\n3. Submit your final response.",
                        MaxMarks = 30,
                        PassingMarks = 15,
                        StartAtUtc = activityStart,
                        EndAtUtc = activityEnd,
                        SubmissionDeadlineUtc = activityEnd,
                        AllowLateSubmission = true,
                        Status = ActivityStatus.Published,
                        CreatedAtUtc = activityStart
                    });

                    if (isLab)
                    {
                        week.Activities.Add(new WeekActivity
                        {
                            CourseWeekId = week.Id,
                            CourseBatchId = batch.Id,
                            TeacherId = teacherId,
                            Type = ActivityType.LabReport,
                            Title = $"Week {weekNum} Lab Report: {weekTitle}",
                            Instructions = $"Submit your lab circuit/code implementation screenshots, test cases, and observations for {weekTitle}.",
                            MaxMarks = 25,
                            PassingMarks = 12,
                            StartAtUtc = activityStart,
                            EndAtUtc = activityEnd,
                            SubmissionDeadlineUtc = activityEnd,
                            AllowLateSubmission = true,
                            Status = ActivityStatus.Published,
                            CreatedAtUtc = activityStart
                        });
                    }
                }

                // Week 6 Examination (Midterm Exam)
                if (weekNum == 6)
                {
                    var examStart = now.AddDays(-7);
                    var examEnd = now.AddDays(10);

                    var exam = new WeekActivity
                    {
                        CourseWeekId = week.Id,
                        CourseBatchId = batch.Id,
                        TeacherId = teacherId,
                        Type = ActivityType.Examination,
                        Title = $"{spec.CourseCode} Week 6 Midterm Examination",
                        Instructions = $"Comprehensive Midterm Examination for {spec.Title} covering Weeks 1–6. Duration: 60 minutes.",
                        MaxMarks = 50,
                        PassingMarks = 25,
                        StartAtUtc = examStart,
                        EndAtUtc = examEnd,
                        SubmissionDeadlineUtc = examEnd,
                        TimeLimitMinutes = 60,
                        AllowLateSubmission = false,
                        Status = ActivityStatus.Published,
                        CreatedAtUtc = examStart
                    };

                    for (var q = 1; q <= 5; q++)
                    {
                        exam.Questions.Add(new ActivityQuestion
                        {
                            QuestionText = $"[Midterm Q{q}] Evaluate the core concept from {spec.Title} Week {q}: {spec.WeekTitles[q - 1]}.",
                            Type = q == 4 ? QuestionType.TrueFalse : QuestionType.Mcq,
                            OptionA = q == 4 ? "True" : $"Correct analytical solution for Week {q}",
                            OptionB = q == 4 ? "False" : "Incorrect approximation",
                            OptionC = q == 4 ? null : "Incomplete transformation",
                            OptionD = q == 4 ? null : "Not applicable",
                            CorrectOption = "A",
                            Marks = 8,
                            Order = q
                        });
                    }

                    exam.Questions.Add(new ActivityQuestion
                    {
                        QuestionText = $"[Midterm Q6 - Short Answer] Explain a practical engineering application of {spec.WeekTitles[5]} in {spec.Title}.",
                        Type = QuestionType.ShortAnswer,
                        Marks = 10,
                        Order = 6
                    });

                    week.Activities.Add(exam);
                }

                course.Weeks.Add(week);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
