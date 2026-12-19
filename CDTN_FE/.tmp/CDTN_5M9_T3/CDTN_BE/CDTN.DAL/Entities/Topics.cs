using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

/// <summary>Cấp 3: Chủ đề chính thức, thuộc một nhóm giảng viên phụ trách.</summary>
public class Topic : ITimestamped
{
    public int Id { get; set; }
    public int ClassId { get; set; }
    public int LecturerGroupId { get; set; }
    /// <summary>Nullable trong giai đoạn chuyển tiếp; chủ đề mới phải có mã duy nhất toàn hệ thống.</summary>
    public string? Code { get; set; }
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;
    public string? Objective { get; set; }
    public string? Requirements { get; set; }
    public string? ExpectedOutput { get; set; }
    public string? Technologies { get; set; }
    public string? Field { get; set; }
    public TopicDifficulty Difficulty { get; set; } = TopicDifficulty.Medium;
    public TopicSource Source { get; set; } = TopicSource.Lecturer;
    public TopicStatus Status { get; set; } = TopicStatus.Draft;
    public int? SupervisorLecturerId { get; set; }
    public int? MaxMember { get; set; }
    public DateTime? RegistrationStart { get; set; }
    public DateTime? RegistrationEnd { get; set; }
    public TopicRegistrationStatus? RegistrationStatus { get; set; }
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public LecturerGroup LecturerGroup { get; set; } = null!;
    public Lecturer? SupervisorLecturer { get; set; }
    public ICollection<TopicAssignment> Assignments { get; set; } = new List<TopicAssignment>();
}
