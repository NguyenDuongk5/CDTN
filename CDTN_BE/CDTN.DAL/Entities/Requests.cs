using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

/// <summary>
/// Yêu cầu của nhóm SV: đăng ký chủ đề có sẵn (REGISTER) hoặc đề xuất chủ đề mới (PROPOSAL).
/// Đề xuất KHÔNG phải chủ đề chính thức; chỉ khi được duyệt mới tạo bản ghi Topic và gán vào TopicId.
/// </summary>
public class TopicRequest : ITimestamped
{
    public int Id { get; set; }
    public int ClassId { get; set; }
    public int? StudentGroupId { get; set; }
    public int LecturerGroupId { get; set; }
    public RequestType Type { get; set; }
    public int? TopicId { get; set; }

    // Nội dung đề xuất gốc của SV (giữ nguyên kể cả khi GV chỉnh sửa lúc duyệt).
    public string? ProposedTitle { get; set; }
    public string? ProposedDescription { get; set; }
    public string? ProposedObjective { get; set; }
    public string? ProposedTechnologies { get; set; }
    public string? ProposedField { get; set; }
    public TopicDifficulty? ProposedDifficulty { get; set; }

    public string? StudentNote { get; set; }
    public int SubmittedById { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public RequestClosedReason? ClosedReason { get; set; }
    public int? ReviewedById { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime? ClosedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Generated column: = StudentGroupId khi PENDING. UNIQUE => mỗi nhóm SV chỉ 1 yêu cầu chờ.</summary>
    public int? PendingKey { get; private set; }

    public StudentGroup? StudentGroup { get; set; }
    public LecturerGroup LecturerGroup { get; set; } = null!;
    public Topic? Topic { get; set; }
}

/// <summary>
/// Lịch sử phân công chủ đề cho nhóm SV. Gỡ chủ đề chỉ ghi UnassignedAt + lý do, không xóa dòng.
/// Phân công "đang hiệu lực" là dòng có UnassignedAt IS NULL.
/// </summary>
public class TopicAssignment : ITimestamped
{
    public int Id { get; set; }
    public int ClassId { get; set; }
    public int TopicId { get; set; }
    public int StudentGroupId { get; set; }
    public int RequestId { get; set; }
    public int AssignedById { get; set; }
    public DateTime AssignedAt { get; set; }
    public DateTime? ReservationExpiresAt { get; set; }
    /// <summary>Deadline cá»¥ thá»ƒ Ä‘Ă£ Ä‘Æ°á»£c gá»­i nháº¯c. KhĂ¡c deadline hiá»‡n táº¡i => Ä‘Æ°á»£c nháº¯c láº¡i sau gia háº¡n.</summary>
    public DateTime? ReservationRemindedForExpiresAt { get; set; }
    public ProgressStatus ProgressStatus { get; set; } = ProgressStatus.NotStarted;
    public DateTime? UnassignedAt { get; set; }
    public int? UnassignedById { get; set; }
    public string? UnassignReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Generated: = TopicId khi còn hiệu lực. UNIQUE => mỗi chủ đề chỉ 1 nhóm đang thực hiện.</summary>
    public int? ActiveTopicKey { get; private set; }

    /// <summary>Generated: = StudentGroupId khi còn hiệu lực. UNIQUE => mỗi nhóm chỉ 1 chủ đề đang thực hiện.</summary>
    public int? ActiveGroupKey { get; private set; }

    public Topic Topic { get; set; } = null!;
    public StudentGroup StudentGroup { get; set; } = null!;
    public TopicRequest Request { get; set; } = null!;
    public ICollection<ProgressUpdate> ProgressUpdates { get; set; } = new List<ProgressUpdate>();
}

public class ProgressUpdate
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public ProgressStatus Status { get; set; }
    public string Content { get; set; } = null!;
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }

    public TopicAssignment Assignment { get; set; } = null!;
}
