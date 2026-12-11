namespace AdaptiveDashboard.Backend.Entities;

public class AcademicClass
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ClassCode { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public int CohortYear { get; set; } = 2024;
    public Guid? AdvisorUserId { get; set; }

    public ApplicationUser? AdvisorUser { get; set; }
    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<TeachingSchedule> Schedules { get; set; } = new List<TeachingSchedule>();
}

public class Student
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentCode { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public Guid AcademicClassId { get; set; }
    public string Major { get; set; } = string.Empty;
    public string DateOfBirth { get; set; } = string.Empty;
    public string Gender { get; set; } = "Nam";
    public double CurrentGpa { get; set; }
    public int TotalCredits { get; set; }
    public string AcademicStatus { get; set; } = Models.AcademicStatuses.Normal;

    public ApplicationUser User { get; set; } = null!;
    public AcademicClass AcademicClass { get; set; } = null!;
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
}

public class Course
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public int Credits { get; set; } = 3;
    public string Semester { get; set; } = "2024-2";
    public Guid LecturerUserId { get; set; }
    public string ScheduleInfo { get; set; } = string.Empty;

    public ApplicationUser LecturerUser { get; set; } = null!;
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
    public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    public ICollection<TeachingSchedule> Schedules { get; set; } = new List<TeachingSchedule>();
}

public class Enrollment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid CourseId { get; set; }
    public double AttendanceRate { get; set; } = 100.0;
    public double? MidtermScore { get; set; }
    public double? FinalScore { get; set; }
    public double? TotalScore { get; set; }
    public string? LetterGrade { get; set; }
    public bool? IsPassed { get; set; }

    public Student Student { get; set; } = null!;
    public Course Course { get; set; } = null!;
    public ICollection<Grade> Grades { get; set; } = new List<Grade>();
}

public class Assignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTimeOffset DueDate { get; set; }
    public double MaxScore { get; set; } = 10.0;
    public double WeightPercent { get; set; } = 20.0;

    public Course Course { get; set; } = null!;
    public ICollection<Grade> Grades { get; set; } = new List<Grade>();
}

/// <summary>
/// Enforces via Composite Foreign Keys (EnrollmentId, CourseId) and (AssignmentId, CourseId)
/// that an Assignment MUST belong to the exact same Course as the Enrollment.
/// </summary>
public class Grade
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EnrollmentId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid CourseId { get; set; }
    public double? Score { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? GradedAt { get; set; }
    public string Status { get; set; } = Models.GradeSubmissionStatuses.Pending;

    public Enrollment Enrollment { get; set; } = null!;
    public Assignment Assignment { get; set; } = null!;
}

public class TeachingSchedule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public Guid AcademicClassId { get; set; }
    public Guid LecturerUserId { get; set; }
    public string DayOfWeekCode { get; set; } = "T2"; // T2, T3, T4, T5, T6, T7, CN
    public int DayOrder { get; set; } = 2; // 2=Monday .. 8=Sunday
    public string SessionPeriod { get; set; } = "Sáng"; // Sáng, Chiều, Tối
    public string SessionTitle { get; set; } = string.Empty;
    public string StartTime { get; set; } = "07:30";
    public string EndTime { get; set; } = "11:00";
    public string Room { get; set; } = string.Empty;
    public string Semester { get; set; } = "2024-2";

    public Course Course { get; set; } = null!;
    public AcademicClass AcademicClass { get; set; } = null!;
    public ApplicationUser LecturerUser { get; set; } = null!;
}

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Category { get; set; } = "ACADEMIC"; // ACADEMIC, SCHEDULE, ASSIGNMENT, WARNING
    public string TargetRole { get; set; } = "ALL"; // ALL, LEADERSHIP, LECTURER, STUDENT
    public string? TargetClassCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
