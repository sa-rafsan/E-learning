namespace ELearning.Domain.Entities;

public class ClassScheduleStudent
{
    public int Id { get; set; }

    public int ClassScheduleId { get; set; }

    public int StudentId { get; set; }

    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;

    public ClassSchedule? ClassSchedule { get; set; }

    public Student? Student { get; set; }
}
