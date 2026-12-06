using System.ComponentModel.DataAnnotations;
using CDTN.DAL.Enums;

namespace CDTN.BLL.Auth;

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
    [MaxLength(50, ErrorMessage = "Tên đăng nhập tối đa 50 ký tự.")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [MaxLength(128, ErrorMessage = "Mật khẩu quá dài.")]
    public string Password { get; set; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    [MaxLength(128)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [MaxLength(128)]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed record UserInfoDto(
    int Id,
    string Username,
    string FullName,
    string? Email,
    UserRole Role,
    bool MustChangePassword,
    int? FacultyId,
    string? FacultyCode,
    string? FacultyName);

/// <summary>Phản hồi gửi về frontend. Refresh token KHÔNG nằm ở đây mà nằm trong cookie HttpOnly.</summary>
public sealed record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAt, UserInfoDto User);

/// <summary>Kết quả nội bộ giữa BLL và API, gồm cả refresh token gốc để API đặt cookie.</summary>
public sealed record AuthSession(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserInfoDto User)
{
    public AuthResponse ToResponse() => new(AccessToken, AccessTokenExpiresAt, User);
}
