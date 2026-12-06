using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

/// <summary>Cấp 3: Chủ đề chính thức, thuộc một nhóm giảng viên phụ trách.</summary>
public class Topic : ITimestamped
{
    public int Id { get; set; }
    public int ClassId { get; set; }
    public int LecturerGroupId { get; set; }
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;
    public string? Requirements { get; set; }
    public string? ExpectedOutput { get; set; }
    public string? Technologies { get; set; }
    public string? Field { get; set; }
    public TopicDifficulty Difficulty { get; set; } = TopicDifficulty.Medium;
    public TopicSource Source { get; set; } = TopicSource.Lecturer;
    public TopicStatus Status { get; set; } = TopicStatus.Draft;
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public LecturerGroup LecturerGroup { get; set; } = null!;
    public ICollection<TopicAssignment> Assignments { get; set; } = new List<TopicAssignment>();
}
