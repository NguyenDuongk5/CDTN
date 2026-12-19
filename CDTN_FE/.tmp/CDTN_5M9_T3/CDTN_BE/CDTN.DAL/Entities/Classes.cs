using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

/// <summary>Cấp 1: Lớp chuyên đề do Admin tạo.</summary>
public class TopicClass : ITimestamped
{
    public int Id { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Semester { get; set; } = null!;
    public string AcademicYear { get; set; } = null!;
    public string? Description { get; set; }
    public int? FacultyId { get; set; }
    public int? MainLecturerId { get; set; }
    public ClassStatus Status { get; set; } = ClassStatus.Draft;
    public DateTime? RegistrationStart { get; set; }
    public DateTime? RegistrationEnd { get; set; }
    public int? ReservationDurationHours { get; set; }

    // Cấu hình theo từng lớp (giá trị mặc định là giả định, chờ xác nhận).
    public int MinGroupSize { get; set; } = 1;
    public int MaxGroupSize { get; set; } = 3;
    public bool AllowProposal { get; set; } = true;
    public ApprovalPolicy ApprovalPolicy { get; set; } = ApprovalPolicy.GroupLeader;

    public DateTime? ClosedAt { get; set; }
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Lecturer? MainLecturer { get; set; }
    public Faculty? Faculty { get; set; }
    public ICollection<ClassStudent> Students { get; set; } = new List<ClassStudent>();
    public ICollection<LecturerGroup> LecturerGroups { get; set; } = new List<LecturerGroup>();
}

/// <summary>Sinh viên được phép tham gia lớp. Gỡ mềm bằng RemovedAt để giữ lịch sử.</summary>
public class ClassStudent
{
    public int ClassId { get; set; }
    public int StudentId { get; set; }
    public int AddedById { get; set; }
    public DateTime AddedAt { get; set; }
    public DateTime? RemovedAt { get; set; }
    public int? RemovedById { get; set; }

    public TopicClass Class { get; set; } = null!;
    public Student Student { get; set; } = null!;
}
