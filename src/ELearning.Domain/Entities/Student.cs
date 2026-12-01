namespace ELearning.Domain.Entities;

public class Student
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public string StudentId { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string? Batch { get; set; }

    public int? MasterBatchId { get; set; }
    public MasterBatch? MasterBatch { get; set; }

    public string? Section { get; set; }

    public int? MasterSectionId { get; set; }
    public MasterSection? MasterSection { get; set; }

    public string? Department { get; set; }

    public int? DepartmentId { get; set; }
    public Department? DepartmentEntity { get; set; }

    public string? ImagePath { get; set; }

    public string? Address { get; set; }

    public string? Nationality { get; set; }

    public string? Country { get; set; }

    public int? CountryId { get; set; }
    public Country? CountryEntity { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string? Gender { get; set; }

    public string? EducationalBackground { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    public ICollection<CourseEnrollment> Enrollments { get; set; } = new List<CourseEnrollment>();
}

