using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Transforms.Text;

namespace ELearning.Api.Services;

public sealed class AiIntentMlService
{
    private readonly MLContext _mlContext;
    private readonly ITransformer _model;
    private readonly object _predictLock = new();
    private readonly PredictionEngine<ChatIntentInput, ChatIntentPrediction> _engine;
    private readonly string[] _labelNames;

    public AiIntentMlService()
    {
        _mlContext = new MLContext(seed: 42);
        var samples = GetTrainingSamples().ToList();
        var trainingData = _mlContext.Data.LoadFromEnumerable(samples);

        var textOptions = new TextFeaturizingEstimator.Options
        {
            CaseMode = TextNormalizingEstimator.CaseMode.Lower,
            KeepDiacritics = false,
            KeepPunctuations = false,
            KeepNumbers = true,
            WordFeatureExtractor = new WordBagEstimator.Options
            {
                NgramLength = 2,
                UseAllLengths = true,
                Weighting = NgramExtractingEstimator.WeightingCriteria.TfIdf
            },
            CharFeatureExtractor = new WordBagEstimator.Options
            {
                NgramLength = 3,
                UseAllLengths = false,
                Weighting = NgramExtractingEstimator.WeightingCriteria.Tf
            }
        };

        var pipeline = _mlContext.Transforms.Conversion
            .MapValueToKey(outputColumnName: "Label", inputColumnName: nameof(ChatIntentInput.Intent))
            .Append(_mlContext.Transforms.Text.FeaturizeText(
                outputColumnName: "Features",
                options: textOptions,
                inputColumnNames: nameof(ChatIntentInput.Text)))
            .Append(_mlContext.MulticlassClassification.Trainers.SdcaMaximumEntropy(
                labelColumnName: "Label",
                featureColumnName: "Features",
                maximumNumberOfIterations: 200))
            .Append(_mlContext.Transforms.Conversion.MapKeyToValue(
                outputColumnName: nameof(ChatIntentPrediction.PredictedIntent),
                inputColumnName: "PredictedLabel"));

        _model = pipeline.Fit(trainingData);
        _engine = _mlContext.Model.CreatePredictionEngine<ChatIntentInput, ChatIntentPrediction>(_model);

        VBuffer<ReadOnlyMemory<char>> keyValues = default;
        _engine.OutputSchema["Label"].GetKeyValues(ref keyValues);
        _labelNames = keyValues.DenseValues().Select(v => v.ToString()).ToArray();
    }

    public (string Intent, float Confidence, string? SecondIntent, float SecondConfidence) PredictIntent(string userMessage)
    {
        if (string.IsNullOrWhiteSpace(userMessage))
        {
            return ("platform_help", 0f, null, 0f);
        }

        lock (_predictLock)
        {
            var prediction = _engine.Predict(new ChatIntentInput { Text = userMessage.Trim() });
            var scores = prediction.Scores ?? [];
            var ranked = scores
                .Select((score, idx) => (Intent: idx < _labelNames.Length ? _labelNames[idx] : "platform_help", Score: score))
                .OrderByDescending(x => x.Score)
                .ToList();

            var top = ranked.Count > 0 ? ranked[0] : (Intent: prediction.PredictedIntent ?? "platform_help", Score: 0f);
            var second = ranked.Count > 1 ? ranked[1] : (Intent: (string?)null, Score: 0f);

            var topIntent = string.IsNullOrWhiteSpace(top.Intent) ? "platform_help" : top.Intent;
            return (topIntent, top.Score, second.Intent, second.Score);
        }
    }

    private static IEnumerable<ChatIntentInput> GetTrainingSamples() =>
    [
        // greeting
        new("hi", "greeting"),
        new("hello", "greeting"),
        new("hey", "greeting"),
        new("hey there", "greeting"),
        new("good morning", "greeting"),
        new("good afternoon", "greeting"),
        new("good evening", "greeting"),
        new("assalamu alaikum", "greeting"),
        new("who are you", "greeting"),
        new("how are you", "greeting"),
        new("kemon achen", "greeting"),
        new("hello ai", "greeting"),

        // platform_stats (counts, totals, overview of students/teachers/courses/batches)
        new("how many students currently in this platform", "platform_stats"),
        new("how many students are enrolled on the platform", "platform_stats"),
        new("total student", "platform_stats"),
        new("total students", "platform_stats"),
        new("total teachers", "platform_stats"),
        new("how many teachers do we have", "platform_stats"),
        new("how many courses are there", "platform_stats"),
        new("total courses and batches", "platform_stats"),
        new("how many batches and sections exist", "platform_stats"),
        new("show platform statistics", "platform_stats"),
        new("admin dashboard overview", "platform_stats"),
        new("koto jon student ache", "platform_stats"),
        new("koto jon teacher ache", "platform_stats"),
        new("total user count", "platform_stats"),
        new("active students and inactive students", "platform_stats"),
        new("list all batches", "platform_stats"),
        new("how many students in batch 70 section b", "platform_stats"),
        new("how many student in batch 70", "platform_stats"),
        new("count students in section a", "platform_stats"),
        new("students in batch 70 section b", "platform_stats"),

        // my_courses
        new("show my courses", "my_courses"),
        new("what courses am i enrolled in", "my_courses"),
        new("which subjects do i have", "my_courses"),
        new("list my assigned courses", "my_courses"),
        new("where can i see my course weeks and topics", "my_courses"),
        new("open course workspace", "my_courses"),
        new("amar course gula ki ki", "my_courses"),
        new("kon kon course ache", "my_courses"),
        new("tell me about course materials and syllabus", "my_courses"),
        new("my enrolled courses", "my_courses"),
        new("which courses do i teach", "my_courses"),

        // class_schedule
        new("what is my class schedule", "class_schedule"),
        new("when is my next class", "class_schedule"),
        new("show today routine", "class_schedule"),
        new("do i have any class today", "class_schedule"),
        new("weekly timetable by batch and section", "class_schedule"),
        new("what time does class start and which room", "class_schedule"),
        new("ajke ki ki class ache", "class_schedule"),
        new("amar routine dakhao", "class_schedule"),
        new("tomorrow class schedule", "class_schedule"),
        new("class routine for today", "class_schedule"),
        new("when is my lecture", "class_schedule"),

        // attendance
        new("what is my attendance percentage", "attendance"),
        new("how many classes have i attended", "attendance"),
        new("how many times was i absent or late", "attendance"),
        new("am i eligible for the exam", "attendance"),
        new("what is the 70 percent attendance rule", "attendance"),
        new("check my attendance record", "attendance"),
        new("amar attendance koto percent", "attendance"),
        new("how do teachers mark attendance", "attendance"),
        new("my present absent count", "attendance"),
        new("attendance summary", "attendance"),

        // assignments_quizzes
        new("do i have any pending assignments", "assignments_quizzes"),
        new("upcoming quiz and exam deadlines", "assignments_quizzes"),
        new("show my quiz marks and grades", "assignments_quizzes"),
        new("how do i submit my assignment", "assignments_quizzes"),
        new("are there any active quizzes or exams this week", "assignments_quizzes"),
        new("check homework and forum tasks", "assignments_quizzes"),
        new("kon kon quiz ba assignment baki ache", "assignments_quizzes"),
        new("submission deadline kobe", "assignments_quizzes"),
        new("my exam results and scores", "assignments_quizzes"),

        // notifications
        new("do i have any unread notifications", "notifications"),
        new("show my recent alerts and announcements", "notifications"),
        new("check class reminders", "notifications"),
        new("notun kono notification asche ki", "notifications"),
        new("where can i see all notifications", "notifications"),
        new("unread alerts count", "notifications"),

        // messages_support
        new("how can i message my teacher", "messages_support"),
        new("i want to chat with a classmate", "messages_support"),
        new("how do i contact platform support", "messages_support"),
        new("open my inbox messages", "messages_support"),
        new("teacher ke message korbo kivabe", "messages_support"),
        new("send a message to admin", "messages_support"),

        // profile_password
        new("how do i change my password", "profile_password"),
        new("update my profile photo and phone number", "profile_password"),
        new("edit account settings", "profile_password"),
        new("password change korbo kivabe", "profile_password"),
        new("reset my password", "profile_password"),

        // admin_how_to
        new("how do i create a new batch or section", "admin_how_to"),
        new("how to add a class schedule for a batch", "admin_how_to"),
        new("how to enroll students into a course", "admin_how_to"),
        new("how to add a new teacher or student", "admin_how_to"),
        new("how to create a course", "admin_how_to"),
        new("kivabe batch ba routine add korbo", "admin_how_to"),

        // search_lookup
        new("who teaches", "search_lookup"),
        new("find course details", "search_lookup"),
        new("search for student", "search_lookup"),
        new("find teacher by name", "search_lookup"),
        new("tell me about batch", "search_lookup"),
        new("details of course", "search_lookup"),
        new("what is the email of", "search_lookup"),
        new("give me student id of", "search_lookup"),
        new("find email for student", "search_lookup"),
        new("what is student id", "search_lookup"),
        new("show student email and id", "search_lookup"),
        new("teacher email address", "search_lookup"),

        // my_profile (own email, student id, batch, section)
        new("what is my email", "my_profile"),
        new("what is my student id", "my_profile"),
        new("show my student id and batch", "my_profile"),
        new("amar email ki", "my_profile"),
        new("amar student id koto", "my_profile"),
        new("who am i logged in as", "my_profile"),

        // platform_help
        new("what can you do", "platform_help"),
        new("help me navigate the e-learning portal", "platform_help"),
        new("how does this platform work", "platform_help"),
        new("explain available features", "platform_help"),
        new("what questions can i ask you", "platform_help"),

        // thanks_bye
        new("thank you", "thanks_bye"),
        new("thanks a lot", "thanks_bye"),
        new("bye", "thanks_bye"),
        new("goodbye", "thanks_bye"),
        new("dhonnobad", "thanks_bye")
    ];

    public sealed class ChatIntentInput
    {
        public ChatIntentInput() { }

        public ChatIntentInput(string text, string intent)
        {
            Text = text;
            Intent = intent;
        }

        public string Text { get; set; } = string.Empty;
        public string Intent { get; set; } = string.Empty;
    }

    public sealed class ChatIntentPrediction
    {
        public string PredictedIntent { get; set; } = string.Empty;

        [ColumnName("Score")]
        public float[] Scores { get; set; } = [];
    }
}
