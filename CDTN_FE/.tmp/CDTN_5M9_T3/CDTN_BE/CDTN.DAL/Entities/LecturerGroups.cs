using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

/// <summary>Cấp 2: Nhóm giảng viên phụ trách (KHÔNG phải nhóm sinh viên).</summary>
public class LecturerGroup : ITimestamped
{
    public int Id { get; set; }
    public int ClassId { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public TopicClass Class { get; set; } = null!;
    public ICollection<LecturerGroupMember> Members { get; set; } = new List<LecturerGroupMember>();
    public ICollection<Topic> Topics { get; set; } = new List<Topic>();
}

public class LecturerGroupMember
{
    public int GroupId { get; set; }
    public int LecturerId { get; set; }
    public LecturerGroupRole Role { get; set; } = LecturerGroupRole.Support;
    public int AssignedById { get; set; }
    public DateTime AssignedAt { get; set; }

    /// <summary>Generated column: = GroupId khi Role = LEADER, ngược lại NULL. UNIQUE => tối đa 1 trưởng nhóm.</summary>
    public int? LeaderKey { get; private set; }

    public LecturerGroup Group { get; set; } = null!;
    public Lecturer Lecturer { get; set; } = null!;
}
