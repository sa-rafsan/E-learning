namespace ELearning.Domain.Entities;

public class ClassSchedule
{
    public int Id { get; set; }

    public int CourseId { get; set; }

    public int? CourseBatchId { get; set; }

    public int? TeacherId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public TimeSpan StartTime { get; set; }

    public TimeSpan EndTime { get; set; }

    public string? Section { get; set; }

    public string? Room { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public int CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Course? Course { get; set; }

    public CourseBatch? Batch { get; set; }

    public Teacher? Teacher { get; set; }

    public ICollection<ClassScheduleStudent> ClassStudents { get; set; } = new List<ClassScheduleStudent>();
}
