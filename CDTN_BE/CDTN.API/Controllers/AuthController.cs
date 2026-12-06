using CDTN.API.Infrastructure;
using CDTN.BLL.Auth;
using CDTN.BLL.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace CDTN.API.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(
    IAuthService auth,
    ICurrentUser currentUser,
    IOptions<AuthCookieOptions> cookieOptions) : ControllerBase
{
    private AuthCookieOptions Cookie => cookieOptions.Value;
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Đăng nhập. Trả access token + thông tin người dùng; refresh token đặt trong cookie HttpOnly.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [AllowWhenPasswordChangeRequired]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(LoginRequest request, CancellationToken ct)
    {
        var session = await auth.LoginAsync(request, ClientIp, ct);
        RefreshTokenCookie.Write(Response, Cookie, session.RefreshToken, session.RefreshTokenExpiresAt);
        return ApiResponse<AuthResponse>.Ok(session.ToResponse());
    }

    /// <summary>Cấp access token mới từ refresh token trong cookie (xoay vòng refresh token).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [AllowWhenPasswordChangeRequired]
    [RequireCsrfHeader]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh(CancellationToken ct)
    {
        var raw = RefreshTokenCookie.Read(Request, Cookie);
        if (raw is null)
            throw AppException.Unauthorized(ErrorCodes.InvalidRefreshToken, "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");

        try
        {
            var session = await auth.RefreshAsync(raw, ClientIp, ct);
            RefreshTokenCookie.Write(Response, Cookie, session.RefreshToken, session.RefreshTokenExpiresAt);
            return ApiResponse<AuthResponse>.Ok(session.ToResponse());
        }
        catch (AppException)
        {
            RefreshTokenCookie.Clear(Response, Cookie);
            throw;
        }
    }

    /// <summary>Đăng xuất: thu hồi refresh token hiện tại và xóa cookie. Không cần access token còn hạn.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [AllowWhenPasswordChangeRequired]
    [RequireCsrfHeader]
    public async Task<ActionResult<ApiResponse>> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(RefreshTokenCookie.Read(Request, Cookie), ct);
        RefreshTokenCookie.Clear(Response, Cookie);
        return ApiResponse.Ok("Đã đăng xuất.");
    }

    [HttpGet("me")]
    [AllowWhenPasswordChangeRequired]
    public async Task<ActionResult<ApiResponse<UserInfoDto>>> Me(CancellationToken ct) =>
        ApiResponse<UserInfoDto>.Ok(await auth.GetCurrentUserAsync(currentUser.UserId, ct));

    [HttpPut("me")]
    public async Task<ActionResult<ApiResponse<UserInfoDto>>> UpdateMe(UpdateProfileRequest request, CancellationToken ct) =>
        ApiResponse<UserInfoDto>.Ok(await auth.UpdateProfileAsync(currentUser.UserId, request, ct), "Cập nhật hồ sơ thành công.");

    /// <summary>Đổi mật khẩu. Thu hồi mọi phiên khác và cấp phiên mới cho thiết bị hiện tại.</summary>
    [HttpPut("change-password")]
    [AllowWhenPasswordChangeRequired]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var session = await auth.ChangePasswordAsync(currentUser.UserId, request, ClientIp, ct);
        RefreshTokenCookie.Write(Response, Cookie, session.RefreshToken, session.RefreshTokenExpiresAt);
        return ApiResponse<AuthResponse>.Ok(session.ToResponse(), "Đổi mật khẩu thành công.");
    }
}
