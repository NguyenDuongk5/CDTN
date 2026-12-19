using System.Text;

namespace CDTN.BLL.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "CDTN.API";
    public string Audience { get; set; } = "CDTN.FE";

    /// <summary>Khóa ký HS256. Chỉ cấu hình qua user-secrets/biến môi trường, tối thiểu 32 byte.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;

    public const int MinSigningKeyBytes = 32;

    public bool HasValidSigningKey => Encoding.UTF8.GetByteCount(SigningKey) >= MinSigningKeyBytes;
}

public sealed class SeedOptions
{
    public const string Section = "Seed";

    public string? AdminUsername { get; set; }
    public string? AdminPassword { get; set; }
    public string AdminFullName { get; set; } = "Quản trị hệ thống";
    public bool AllowAdminCreation { get; set; }
}
