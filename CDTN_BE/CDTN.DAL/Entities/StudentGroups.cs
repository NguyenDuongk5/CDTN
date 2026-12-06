using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

/// <summary>Cấp 4: Nhóm sinh viên thực hiện chủ đề (KHÔNG phải nhóm giảng viên).</summary>
public class StudentGroup : ITimestamped
{
    public int Id { get; set; }
    public int ClassId { get; set; }
    public string Name { get; set; } = null!;
    public int LeaderStudentId { get; set; }
    public StudentGroupStatus Status { get; set; } = StudentGroupStatus.Active;
    public DateTime? DisbandedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public TopicClass Class { get; set; } = null!;
    public Student Leader { get; set; } = null!;
    public ICollection<StudentGroupMember> Members { get; set; } = new List<StudentGroupMember>();
    public ICollection<TopicRequest> Requests { get; set; } = new List<TopicRequest>();
    public ICollection<TopicAssignment> Assignments { get; set; } = new List<TopicAssignment>();
}

/// <summary>Thành viên nhóm SV. Rời nhóm chỉ ghi LeftAt, không xóa dòng, để giữ lịch sử.</summary>
public class StudentGroupMember
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public int ClassId { get; set; }
    public int StudentId { get; set; }
    public DateTime JoinedAt { get; set; }
    public DateTime? LeftAt { get; set; }
    public MemberLeaveReason? LeaveReason { get; set; }

    /// <summary>Generated column: = StudentId khi LeftAt IS NULL. UNIQUE(class_id, key) => 1 SV chỉ ở 1 nhóm/lớp.</summary>
    public int? ActiveStudentKey { get; private set; }

    public StudentGroup Group { get; set; } = null!;
    public ClassStudent ClassStudent { get; set; } = null!;
}

public class StudentGroupInvitation : ITimestamped
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public int ClassId { get; set; }
    public int InvitedStudentId { get; set; }
    public int InvitedById { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public DateTime? RespondedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Generated column: = InvitedStudentId khi PENDING. UNIQUE(group_id, key) => không mời trùng.</summary>
    public int? PendingKey { get; private set; }

    public StudentGroup Group { get; set; } = null!;
    public ClassStudent InvitedClassStudent { get; set; } = null!;
    public Student InvitedBy { get; set; } = null!;
}
