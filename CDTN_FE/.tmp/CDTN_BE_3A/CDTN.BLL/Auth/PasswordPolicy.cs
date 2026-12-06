using System.Text;

namespace CDTN.BLL.Auth;

/// <summary>
/// Quy tắc mật khẩu: tối thiểu 8 ký tự, có chữ và số, không trùng tên đăng nhập.
/// Tối đa 72 byte vì BCrypt bỏ qua phần vượt quá 72 byte.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxBytes = 72;

    public static IReadOnlyList<string> Validate(string? password, string? username = null)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password))
        {
            errors.Add("Mật khẩu không được để trống.");
            return errors;
        }

        if (password.Length < MinLength)
            errors.Add($"Mật khẩu phải có ít nhất {MinLength} ký tự.");
        if (Encoding.UTF8.GetByteCount(password) > MaxBytes)
            errors.Add($"Mật khẩu quá dài (tối đa {MaxBytes} byte).");
        if (!password.Any(char.IsLetter))
            errors.Add("Mật khẩu phải có ít nhất một chữ cái.");
        if (!password.Any(char.IsDigit))
            errors.Add("Mật khẩu phải có ít nhất một chữ số.");
        if (password.Any(char.IsWhiteSpace))
            errors.Add("Mật khẩu không được chứa khoảng trắng.");
        if (!string.IsNullOrWhiteSpace(username)
            && string.Equals(password, username, StringComparison.OrdinalIgnoreCase))
            errors.Add("Mật khẩu không được trùng tên đăng nhập.");

        return errors;
    }
}
