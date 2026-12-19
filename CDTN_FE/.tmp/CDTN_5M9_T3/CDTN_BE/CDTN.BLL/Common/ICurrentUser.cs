using CDTN.DAL.Enums;

namespace CDTN.BLL.Common;

/// <summary>Người dùng của request hiện tại. Lớp API cài đặt dựa trên JWT đã xác thực.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Id người dùng; ném 401 nếu chưa đăng nhập.</summary>
    int UserId { get; }

    UserRole Role { get; }
}

public static class AppClaims
{
    public const string Role = "role";
    public const string MustChangePassword = "mcp";
    public const string PasswordVersion = "pwv";
}
