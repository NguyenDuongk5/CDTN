using System.Security.Cryptography;

namespace CDTN.BLL.Auth;

/// <summary>
/// Sinh mật khẩu tạm ngẫu nhiên bằng bộ sinh số ngẫu nhiên mật mã.
/// Bỏ các ký tự dễ nhầm (0/O/o, 1/l/I) để người dùng nhập lại dễ dàng.
/// </summary>
public static class PasswordGenerator
{
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lower = "abcdefghijkmnpqrstuvwxyz";
    private const string Digits = "23456789";
    private const string All = Upper + Lower + Digits;

    public const int DefaultLength = 12;

    public static string Generate(int length = DefaultLength)
    {
        if (length < PasswordPolicy.MinLength)
            throw new ArgumentOutOfRangeException(nameof(length));

        var chars = new char[length];
        // Bảo đảm có đủ chữ hoa, chữ thường và số.
        chars[0] = Pick(Upper);
        chars[1] = Pick(Lower);
        chars[2] = Pick(Digits);
        for (var i = 3; i < length; i++) chars[i] = Pick(All);

        // Xáo trộn Fisher–Yates để vị trí các ký tự bắt buộc không cố định.
        for (var i = length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new string(chars);
    }

    private static char Pick(string source) => source[RandomNumberGenerator.GetInt32(source.Length)];
}
