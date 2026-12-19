using CDTN.BLL.Common;
using CDTN.DAL.Enums;
using System.ComponentModel.DataAnnotations;

namespace CDTN.BLL.Students;

public sealed class StudentClassListQuery : PageQuery
{
    public ClassStatus? Status { get; set; }
}

public sealed record StudentClassDto(
    int Id, string Code, string Name, string Semester, string AcademicYear, string? Description,
    int? FacultyId, string? FacultyCode, string? FacultyName,
    ClassStatus Status, int? MainLecturerId, string? MainLecturerName,
    DateTime? RegistrationStart, DateTime? RegistrationEnd,
    int? ReservationDurationHours,
    int MinGroupSize, int MaxGroupSize, bool AllowProposal, ApprovalPolicy ApprovalPolicy,
    DateTime AddedAt);

public sealed class StudentLecturerGroupListQuery : PageQuery;

public sealed record StudentLecturerGroupMemberDto(
    int LecturerId, string FullName, LecturerGroupRole Role);

public sealed record StudentLecturerGroupDto(
    int Id, int ClassId, string Name, string? Description, int PublishedTopicCount)
{
    public IReadOnlyList<StudentLecturerGroupMemberDto> Lecturers { get; init; } = [];
}

public sealed class StudentTopicListQuery : PageQuery
{
    public TopicDifficulty? Difficulty { get; set; }
}

/// <summary>Danh mục chủ đề sinh viên được xem; không biểu diễn quyền/khả năng đăng ký.</summary>
public sealed record StudentTopicAssignmentMemberDto(
    int StudentId, string FullName, string StudentCode, bool IsLeader);

public sealed record StudentTopicAssignmentDto(
    int AssignmentId, int StudentGroupId, string StudentGroupName,
    int LeaderStudentId, string LeaderName, string LeaderStudentCode,
    ProgressStatus ProgressStatus, DateTime AssignedAt,
    IReadOnlyList<StudentTopicAssignmentMemberDto> Members);

public sealed record StudentTopicDto(
    int Id, int ClassId, int LecturerGroupId, string LecturerGroupName,
    string? Code, string Title, string Description, string? Objective,
    string? Requirements, string? ExpectedOutput, string? Technologies, string? Field,
    TopicDifficulty Difficulty, TopicSource Source, TopicStatus Status,
    int? SupervisorLecturerId, string? SupervisorLecturerName, int? MaxMember,
    DateTime? RegistrationStart, DateTime? RegistrationEnd, TopicRegistrationStatus? RegistrationStatus,
    bool RequiresCompletion,
    StudentTopicAssignmentDto? CurrentAssignment);

public sealed record StudentCurrentGroupMemberDto(
    int StudentId, string StudentCode, string FullName, bool IsLeader, DateTime JoinedAt);

public sealed record StudentCurrentGroupDto(
    int Id, int ClassId, string Name, StudentGroupStatus Status,
    int LeaderStudentId, string LeaderStudentCode, string LeaderName,
    bool IsLeader, DateTime CreatedAt,
    IReadOnlyList<StudentCurrentGroupMemberDto> Members,
    int? AssignmentId, int? TopicId, string? TopicCode, string? TopicTitle,
    ProgressStatus? ProgressStatus, int ActiveMemberCount, int MinGroupSize,
    int? EffectiveMaxMember, bool IsAwaitingMembers,
    DateTime? ReservationExpiresAt, bool IsReservationExpired, bool CanStart, bool CanInvite,
    bool CanLeave, bool CanTransferLeader);

public sealed record LeaveStudentGroupResult(
    int GroupId, int StudentId, DateTime LeftAt,
    int ActiveMemberCount, bool IsAwaitingMembers, bool CanStart);

public sealed class TransferStudentGroupLeaderRequest
{
    [Range(1, int.MaxValue)] public int NewLeaderStudentId { get; set; }
}

public sealed record TransferStudentGroupLeaderResult(
    int GroupId, int PreviousLeaderStudentId, int LeaderStudentId,
    bool Changed, DateTime? ChangedAt);

public sealed record StartAssignmentResult(
    int GroupId, int AssignmentId, ProgressStatus ProgressStatus,
    DateTime StartedAt, int StartedById, int ActiveMemberCount, bool IsAwaitingMembers);

public sealed class StudentProgressListQuery : PageQuery;
public sealed record StudentProgressUpdateDto(
    int Id, ProgressStatus Status, string Content, string CreatedByName, DateTime CreatedAt);

public sealed class SubmitTopicRegistrationRequest
{
    [MaxLength(1000)] public string? StudentNote { get; set; }
}

public sealed class SubmitTopicProposalRequest
{
    [Required, MaxLength(300)] public string Title { get; set; } = string.Empty;
    [Required, MaxLength(8000)] public string Description { get; set; } = string.Empty;
    [Required, MaxLength(8000)] public string Objective { get; set; } = string.Empty;
    [MaxLength(500)] public string? Technologies { get; set; }
    [MaxLength(150)] public string? Field { get; set; }
    public TopicDifficulty? Difficulty { get; set; }
    [MaxLength(1000)] public string? StudentNote { get; set; }
}

public sealed record StudentTopicRequestDto(
    int Id, int ClassId, int LecturerGroupId, RequestType Type, RequestStatus Status,
    int? TopicId, int? StudentGroupId, int SubmittedById,
    string? ProposedTitle, string? ProposedDescription, string? ProposedObjective,
    DateTime CreatedAt);

public sealed class StudentRequestListQuery : PageQuery;

/// <summary>Lịch sử yêu cầu của chính sinh viên đang đăng nhập; trạng thái xét duyệt và tiến độ thực hiện là hai chiều độc lập.</summary>
public sealed record StudentRequestTrackingDto(
    int Id, int ClassId, int LecturerGroupId, string LecturerGroupName,
    RequestType Type, RequestStatus Status, DateTime CreatedAt, DateTime? ClosedAt,
    RequestClosedReason? ClosedReason, string? ReviewNote, string? StudentNote,
    int? TopicId, string? TopicCode, string? TopicTitle,
    string? ProposedTitle, string? ProposedDescription, string? ProposedObjective,
    string? ProposedTechnologies, string? ProposedField, TopicDifficulty? ProposedDifficulty,
    int? StudentGroupId, string? StudentGroupName, int? ActiveMemberCount,
    int? AssignmentId, ProgressStatus? ProgressStatus, DateTime? AssignedAt,
    bool IsAssignmentActive, bool IsAwaitingMembers,
    DateTime? AssignmentReleasedAt, string? AssignmentReleaseReason,
    DateTime? ReservationExpiresAt, bool IsReservationExpired, string? AssignmentReleaseType);
