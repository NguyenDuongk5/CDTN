using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

public interface ITimestamped
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
}

public class User : ITimestamped
{
    public int Id { get; set; }
    public string Username { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    /// <summary>
    /// Nullable trong giai đoạn chuyển tiếp để bảo toàn các tài khoản cũ chưa được gán khoa.
    /// Tài khoản Lecturer/Student tạo hoặc cập nhật qua API Admin phải có khoa hợp lệ.
    /// </summary>
    public int? FacultyId { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }
    public DateTime? PasswordChangedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Lecturer? Lecturer { get; set; }
    public Student? Student { get; set; }
    public Faculty? Faculty { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}

public class Lecturer
{
    public int UserId { get; set; }
    public string LecturerCode { get; set; } = null!;
    public string? Department { get; set; }
    public string? AcademicTitle { get; set; }

    public User User { get; set; } = null!;
}

public class Student
{
    public int UserId { get; set; }
    public string StudentCode { get; set; } = null!;
    public string? AdministrativeClass { get; set; }
    public string? Major { get; set; }
    public string? Cohort { get; set; }

    public User User { get; set; } = null!;
}

/// <summary>Chỉ lưu SHA-256 của refresh token, không lưu token gốc.</summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string TokenHash { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }

    public User User { get; set; } = null!;
}
