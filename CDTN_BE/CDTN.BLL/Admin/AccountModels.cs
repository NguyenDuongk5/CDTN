using System.ComponentModel.DataAnnotations;
using CDTN.BLL.Common;

namespace CDTN.BLL.Admin;

public sealed class AccountListQuery : PageQuery
{
    public bool? IsActive { get; set; }

    /// <summary>Chỉ dành cho danh sách sinh viên: loại những sinh viên đang thuộc lớp này (để chọn thêm vào lớp).</summary>
    public int? ExcludeClassId { get; set; }
}

public sealed record LecturerDto(
    int Id, string Username, string FullName, string? Email, string? Phone,
    bool IsActive, bool MustChangePassword,
    int? FacultyId, string? FacultyCode, string? FacultyName,
    string LecturerCode, string? Department, string? AcademicTitle, DateTime CreatedAt);

public sealed record StudentDto(
    int Id, string Username, string FullName, string? Email, string? Phone,
    bool IsActive, bool MustChangePassword,
    int? FacultyId, string? FacultyCode, string? FacultyName,
    string StudentCode, string? AdministrativeClass, string? Major, string? Cohort, DateTime CreatedAt);

/// <summary>Mật khẩu tạm chỉ được trả về MỘT lần, ngay khi tạo hoặc đặt lại. Hệ thống chỉ lưu bản băm.</summary>
public sealed record CreatedAccountResult<T>(T Account, string TemporaryPassword);

public sealed record ResetPasswordResult(string TemporaryPassword);

public abstract class AccountRequestBase
{
    [Required(ErrorMessage = "Vui lòng chọn khoa.")]
    public int? FacultyId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ và tên.")]
    [MaxLength(150, ErrorMessage = "Họ và tên tối đa 150 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [MaxLength(150, ErrorMessage = "Email tối đa 150 ký tự.")]
    public string? Email { get; set; }

    [MaxLength(20, ErrorMessage = "Số điện thoại tối đa 20 ký tự.")]
    public string? Phone { get; set; }
}

public class UpdateLecturerRequest : AccountRequestBase
{
    [Required(ErrorMessage = "Vui lòng nhập mã giảng viên.")]
    [MaxLength(30, ErrorMessage = "Mã giảng viên tối đa 30 ký tự.")]
    public string LecturerCode { get; set; } = string.Empty;

    [MaxLength(150)] public string? Department { get; set; }
    [MaxLength(50)] public string? AcademicTitle { get; set; }
}

public sealed class CreateLecturerRequest : UpdateLecturerRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
    [MaxLength(50, ErrorMessage = "Tên đăng nhập tối đa 50 ký tự.")]
    public string Username { get; set; } = string.Empty;
}

public class UpdateStudentRequest : AccountRequestBase
{
    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên.")]
    [MaxLength(30, ErrorMessage = "Mã sinh viên tối đa 30 ký tự.")]
    public string StudentCode { get; set; } = string.Empty;

    [MaxLength(50)] public string? AdministrativeClass { get; set; }
    [MaxLength(150)] public string? Major { get; set; }
    [MaxLength(20)] public string? Cohort { get; set; }
}

public sealed class CreateStudentRequest : UpdateStudentRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
    [MaxLength(50, ErrorMessage = "Tên đăng nhập tối đa 50 ký tự.")]
    public string Username { get; set; } = string.Empty;
}

public sealed class SetActiveRequest
{
    public bool IsActive { get; set; }
}
