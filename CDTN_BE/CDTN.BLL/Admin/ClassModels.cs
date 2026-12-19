using System.ComponentModel.DataAnnotations;
using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.Admin;

public sealed class ClassListQuery : PageQuery
{
    public ClassStatus? Status { get; set; }
}

public sealed class ClassStudentListQuery : PageQuery;

public sealed record ClassDto(
    int Id, string Code, string Name, string Semester, string AcademicYear, string? Description,
    int? FacultyId, string? FacultyCode, string? FacultyName,
    ClassStatus Status, int? MainLecturerId, string? MainLecturerName,
    DateTime? RegistrationStart, DateTime? RegistrationEnd,
    int? ReservationDurationHours,
    int MinGroupSize, int MaxGroupSize, bool AllowProposal, ApprovalPolicy ApprovalPolicy,
    int StudentCount, DateTime? ClosedAt, DateTime CreatedAt);

//public sealed record ClassStudentDto(
//    int StudentId, string Username, string FullName, string StudentCode,
//    string? AdministrativeClass, string? Major, string? Cohort,
//    bool IsActive, DateTime AddedAt, bool InGroup);
public sealed record ClassStudentDto(
    int StudentId,
    string Username,
    string FullName,
    string StudentCode,
    string? AdministrativeClass,
    string? Major,
    string? Cohort,
    bool IsActive,
    DateTime AddedAt,
    bool InGroup,
    int? GroupId,
    string? GroupName,
    StudentGroupStatus? GroupStatus,
    int? LeaderStudentId,
    string? LeaderName,
    bool IsLeader);

public sealed record AddStudentsResult(int Added, int Restored, int AlreadyInClass);

public sealed record CloseClassResult(ClassDto Class, int CancelledRequests, int CancelledInvitations);
public sealed record ChangeClassStatusResult(ClassDto Class, bool Changed);

public class UpdateClassRequest : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập mã lớp.")]
    [MaxLength(30, ErrorMessage = "Mã lớp tối đa 30 ký tự.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên lớp.")]
    [MaxLength(200, ErrorMessage = "Tên lớp tối đa 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập học kỳ.")]
    [MaxLength(20, ErrorMessage = "Học kỳ tối đa 20 ký tự.")]
    public string Semester { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập năm học.")]
    [MaxLength(20, ErrorMessage = "Năm học tối đa 20 ký tự.")]
    public string AcademicYear { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Mô tả tối đa 2000 ký tự.")]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn khoa.")]
    public int? FacultyId { get; set; }

    public DateTime? RegistrationStart { get; set; }
    public DateTime? RegistrationEnd { get; set; }

    [Range(1, 2160, ErrorMessage = "Thời lượng giữ chỗ phải từ 1 đến 2160 giờ.")]
    public int? ReservationDurationHours { get; set; }

    // Giá trị mặc định là giả định, chờ xác nhận quy định của khoa.
    [Range(1, 20, ErrorMessage = "Số thành viên tối thiểu từ 1 đến 20. Giá trị 1 nghĩa là cho phép làm cá nhân.")]
    public int MinGroupSize { get; set; } = 1;

    [Range(1, 20, ErrorMessage = "Số thành viên tối đa từ 1 đến 20.")]
    public int MaxGroupSize { get; set; } = 3;

    public bool AllowProposal { get; set; } = true;
    public ApprovalPolicy ApprovalPolicy { get; set; } = ApprovalPolicy.GroupLeader;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (MaxGroupSize < MinGroupSize)
            yield return new ValidationResult("Số thành viên tối đa phải lớn hơn hoặc bằng số tối thiểu.", [nameof(MaxGroupSize)]);
        if (RegistrationStart is { } s && RegistrationEnd is { } e && e <= s)
            yield return new ValidationResult("Hạn đăng ký phải sau thời điểm bắt đầu.", [nameof(RegistrationEnd)]);
    }
}

public sealed class CreateClassRequest : UpdateClassRequest
{
    /// <summary>Có thể phân công sau khi tạo; bắt buộc phải có trước khi mở lớp.</summary>
    public int? MainLecturerId { get; set; }
}

public sealed class SetMainLecturerRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn giảng viên.")]
    public int LecturerId { get; set; }
}

public sealed class AddClassStudentsRequest
{
    [Required(ErrorMessage = "Vui lòng chọn sinh viên.")]
    [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất một sinh viên.")]
    [MaxLength(500, ErrorMessage = "Mỗi lần thêm tối đa 500 sinh viên.")]
    public List<int> StudentIds { get; set; } = [];
}
