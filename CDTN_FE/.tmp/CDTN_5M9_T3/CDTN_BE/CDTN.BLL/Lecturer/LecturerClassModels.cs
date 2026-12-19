using System.ComponentModel.DataAnnotations;
using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.Teaching;

public sealed class LecturerClassListQuery : PageQuery
{
    public ClassStatus? Status { get; set; }
}

public sealed record MyGroupDto(int GroupId, string Name, LecturerGroupRole Role);

public sealed record LecturerClassDto(
    int Id, string Code, string Name, string Semester, string AcademicYear, string? Description,
    int? FacultyId, string? FacultyCode, string? FacultyName,
    ClassStatus Status, string? MainLecturerName, bool IsMainLecturer, bool CanManageGroups,
    DateTime? RegistrationStart, DateTime? RegistrationEnd,
    int? ReservationDurationHours,
    int MinGroupSize, int MaxGroupSize, bool AllowProposal, ApprovalPolicy ApprovalPolicy,
    int StudentCount, int GroupCount, int TopicCount, IReadOnlyList<MyGroupDto> MyGroups);

public sealed record GroupMemberDto(int LecturerId, string FullName, string LecturerCode, string? Department, LecturerGroupRole Role);

public sealed record LecturerGroupDto(
    int Id, int ClassId, string Name, string? Description, bool IsActive, int TopicCount,
    IReadOnlyList<GroupMemberDto> Members)
{
    /// <summary>Vai trò của giảng viên đang đăng nhập trong nhóm này (null nếu không phải thành viên).</summary>
    public LecturerGroupRole? MyRole { get; init; }

    /// <summary>Quyền tạo/sửa chủ đề trong chính nhóm này, lấy từ cùng ClassAccess với service mutation.</summary>
    public bool CanEditTopics { get; init; }
}

public sealed record LecturerLookupDto(int Id, string FullName, string LecturerCode, string? Department);

public class LecturerGroupRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên nhóm.")]
    [MaxLength(150, ErrorMessage = "Tên nhóm tối đa 150 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Mô tả tối đa 2000 ký tự.")]
    public string? Description { get; set; }

}

public sealed class CreateLecturerGroupRequest : LecturerGroupRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn trưởng nhóm giảng viên.")]
    public int LeaderLecturerId { get; set; }
}

public sealed class SetGroupActiveRequest
{
    public bool IsActive { get; set; }
}

public sealed class AddGroupMemberRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn giảng viên.")]
    public int LecturerId { get; set; }

    public LecturerGroupRole Role { get; set; } = LecturerGroupRole.Support;
}

public sealed class SetMemberRoleRequest
{
    public LecturerGroupRole Role { get; set; }
}
