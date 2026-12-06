using System.ComponentModel.DataAnnotations;
using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.Teaching;

public sealed class RequestListQuery : PageQuery
{
    public int? GroupId { get; set; }
    public RequestType? Type { get; set; }
    public RequestStatus? Status { get; set; }
}

public sealed record StudentMemberDto(int StudentId, string FullName, string StudentCode, bool IsLeader);

public sealed record RequestDto(
    int Id, int ClassId, RequestType Type, RequestStatus Status, RequestClosedReason? ClosedReason,
    int? StudentGroupId, string? StudentGroupName,
    int LecturerGroupId, string LecturerGroupName,
    int? TopicId, string? TopicTitle,
    string? ProposedTitle, string? ProposedDescription, string? ProposedObjective, string? ProposedTechnologies, string? ProposedField,
    TopicDifficulty? ProposedDifficulty,
    string? StudentNote, int SubmittedById, string SubmittedByName, string? ReviewedByName, string? ReviewNote,
    DateTime CreatedAt, DateTime? ClosedAt)
{
    /// <summary>Thành viên hiện tại của nhóm sinh viên (nhóm sinh viên thực hiện chủ đề, KHÁC nhóm giảng viên).</summary>
    public IReadOnlyList<StudentMemberDto> Members { get; init; } = [];

    /// <summary>Người gọi có được duyệt/từ chối yêu cầu này không (theo approval_policy, trạng thái yêu cầu và lớp).</summary>
    public bool CanReview { get; init; }
    public bool CanApprove { get; init; }
    public bool CanReject { get; init; }
}

public sealed class ApproveRequestBody
{
    [MaxLength(1000, ErrorMessage = "Ghi chú tối đa 1000 ký tự.")]
    public string? ReviewNote { get; set; }

    /// <summary>
    /// Chỉ dùng cho ĐỀ XUẤT: giảng viên có thể chỉnh nội dung trước khi tạo chủ đề chính thức.
    /// Bỏ trống thì dùng nguyên nội dung sinh viên đề xuất.
    /// </summary>
    public TopicUpsertRequest? Topic { get; set; }
}

public sealed class RejectRequestBody
{
    [Required(ErrorMessage = "Vui lòng nhập lý do từ chối.")]
    [MaxLength(1000, ErrorMessage = "Lý do tối đa 1000 ký tự.")]
    public string ReviewNote { get; set; } = string.Empty;
}

public sealed record ApproveResult(RequestDto Request, int TopicId, int AutoRejectedRequests);

// ---------- Nhóm sinh viên (cấp 4) và tiến độ ----------
public sealed class StudentGroupListQuery : PageQuery
{
    public bool? HasTopic { get; set; }
    public ProgressStatus? Progress { get; set; }
}

public sealed record CurrentTopicDto(
    int AssignmentId, int TopicId, string TopicTitle, int LecturerGroupId, string LecturerGroupName,
    ProgressStatus ProgressStatus, DateTime AssignedAt, DateTime? ReservationExpiresAt, bool IsReservationExpired);

public sealed record StudentGroupDto(
    int Id, int ClassId, string Name, StudentGroupStatus Status, int PendingRequestCount, DateTime CreatedAt)
{
    public IReadOnlyList<StudentMemberDto> Members { get; init; } = [];
    public CurrentTopicDto? Topic { get; init; }

    /// <summary>Cập nhật tiến độ: nhóm giảng viên của chủ đề (kể cả khi lớp đã đóng).</summary>
    public bool CanUpdateProgress { get; init; }
    public bool CanAddProgressUpdate { get; init; }
    public IReadOnlyList<ProgressStatus> AllowedProgressTransitions { get; init; } = [];

    /// <summary>Gỡ chủ đề khỏi nhóm: người có quyền duyệt và lớp chưa đóng.</summary>
    public bool CanUnassign { get; init; }
}

public sealed record AssignmentHistoryDto(
    int AssignmentId, int TopicId, string TopicTitle, ProgressStatus ProgressStatus, DateTime AssignedAt,
    DateTime? ReservationExpiresAt, bool IsReservationExpired,
    DateTime? UnassignedAt, string? UnassignedByName, string? UnassignReason, string? ReleaseType);

public sealed record ProgressUpdateDto(int Id, ProgressStatus Status, string Content, string CreatedByName, DateTime CreatedAt);

public sealed record StudentGroupDetailDto(
    StudentGroupDto Group, IReadOnlyList<AssignmentHistoryDto> History, IReadOnlyList<ProgressUpdateDto> Progress);

public sealed class AddProgressRequest
{
    /// <summary>Trường cũ, giữ để caller hiện tại vẫn gửi được ghi chú cùng trạng thái.</summary>
    public ProgressStatus? Status { get; set; }
    public ProgressStatus? NewStatus { get; set; }
    public ProgressStatus? ExpectedCurrentStatus { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập nội dung cập nhật.")]
    [MaxLength(4000, ErrorMessage = "Nội dung tối đa 4000 ký tự.")]
    public string Content { get; set; } = string.Empty;
}

public sealed class UnassignTopicRequest
{
    [Required(ErrorMessage = "Vui lòng nhập lý do gỡ chủ đề.")]
    [MaxLength(1000, ErrorMessage = "Lý do tối đa 1000 ký tự.")]
    public string Reason { get; set; } = string.Empty;
}

public sealed class ExtendReservationRequest
{
    [Required(ErrorMessage = "Vui lòng nhập hạn giữ chỗ mới.")]
    public string NewExpiresAt { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lý do gia hạn.")]
    [MaxLength(1000, ErrorMessage = "Lý do tối đa 1000 ký tự.")]
    public string Reason { get; set; } = string.Empty;
}

public sealed record ExtendReservationResult(
    int AssignmentId, DateTime PreviousExpiresAt, DateTime ReservationExpiresAt, string Reason);
