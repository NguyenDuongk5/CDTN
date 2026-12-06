namespace CDTN.API.Infrastructure;

public sealed class AuthCookieOptions
{
    public const string Section = "AuthCookie";

    public string Name { get; set; } = "cdtn_rt";

    /// <summary>Chỉ gửi cookie tới các API xác thực, không gửi kèm mọi request.</summary>
    public string Path { get; set; } = "/api/auth";

    /// <summary>Bắt buộc true khi chạy HTTPS (production). Có thể tắt khi dev qua HTTP.</summary>
    public bool Secure { get; set; } = true;
}

/// <summary>
/// Refresh token nằm trong cookie HttpOnly (JavaScript không đọc được => chống đánh cắp qua XSS),
/// SameSite=Strict (trình duyệt không gửi kèm khi request xuất phát từ site khác => giảm CSRF).
/// </summary>
public static class RefreshTokenCookie
{
    public static string? Read(HttpRequest request, AuthCookieOptions opt) =>
        request.Cookies.TryGetValue(opt.Name, out var value) && !string.IsNullOrEmpty(value) ? value : null;

    public static void Write(HttpResponse response, AuthCookieOptions opt, string token, DateTime expiresAtUtc) =>
        response.Cookies.Append(opt.Name, token, Build(opt, new DateTimeOffset(expiresAtUtc, TimeSpan.Zero)));

    public static void Clear(HttpResponse response, AuthCookieOptions opt) =>
        response.Cookies.Delete(opt.Name, Build(opt, expires: null));

    private static CookieOptions Build(AuthCookieOptions opt, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = opt.Secure,
        SameSite = SameSiteMode.Strict,
        Path = opt.Path,
        Expires = expires,
        IsEssential = true
    };
}
