using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CDTN.BLL.Auth;

public interface IAuthService
{
    Task<AuthSession> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default);
    Task<AuthSession> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct = default);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken ct = default);
    Task<AuthSession> ChangePasswordAsync(int userId, ChangePasswordRequest request, string? ipAddress, CancellationToken ct = default);
    Task<UserInfoDto> GetCurrentUserAsync(int userId, CancellationToken ct = default);
    Task<UserInfoDto> UpdateProfileAsync(int userId, UpdateProfileRequest request, CancellationToken ct = default);

    /// <summary>Gọi mỗi khi xác thực access token: tài khoản còn hoạt động và mật khẩu chưa bị đổi.</summary>
    Task<bool> IsSessionValidAsync(int userId, long passwordVersion, CancellationToken ct = default);
}

public sealed class AuthService(
    AppDbContext db,
    IPasswordHasher hasher,
    ITokenService tokens,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidCredentialsMessage = "Tên đăng nhập hoặc mật khẩu không đúng.";
    private const string LockedMessage = "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.";
    private const string InvalidRefreshMessage = "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.";

    // Hash giả để thời gian phản hồi như nhau dù username có tồn tại hay không (chống dò tài khoản).
    private static readonly Lazy<string> DummyHash =
        new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), BCryptPasswordHasher.DefaultWorkFactor));

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<AuthSession> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default)
    {
        var username = request.Username.Trim();
        var user = await db.Users.Include(u => u.Faculty).SingleOrDefaultAsync(u => u.Username == username, ct);

        if (user is null)
        {
            hasher.Verify(request.Password, DummyHash.Value);
            throw AppException.Unauthorized(ErrorCodes.InvalidCredentials, InvalidCredentialsMessage);
        }

        if (!hasher.Verify(request.Password, user.PasswordHash))
        {
            logger.LogInformation("Đăng nhập thất bại cho user {UserId}", user.Id);
            throw AppException.Unauthorized(ErrorCodes.InvalidCredentials, InvalidCredentialsMessage);
        }

        // Chỉ báo "bị khóa" khi mật khẩu đúng, tránh lộ trạng thái tài khoản cho người đoán mật khẩu.
        if (!user.IsActive)
            throw AppException.Forbidden(ErrorCodes.AccountLocked, LockedMessage);

        if (hasher.NeedsRehash(user.PasswordHash))
            user.PasswordHash = hasher.Hash(request.Password);

        var now = Now;
        user.LastLoginAt = now;
        await RemoveExpiredTokensAsync(user.Id, now, ct);
        var session = IssueSession(user, now, ipAddress, out _);
        await db.SaveChangesAsync(ct);
        return session;
    }

    public async Task<AuthSession> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct = default)
    {
        var hash = tokens.HashRefreshToken(rawRefreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).ThenInclude(u => u.Faculty)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        var now = Now;

        if (stored is null)
            throw AppException.Unauthorized(ErrorCodes.InvalidRefreshToken, InvalidRefreshMessage);

        if (stored.RevokedAt is not null)
        {
            // Token đã được xoay vòng mà vẫn bị dùng lại => có thể đã bị đánh cắp: thu hồi mọi phiên.
            if (stored.ReplacedByTokenHash is not null)
            {
                logger.LogWarning("Phát hiện dùng lại refresh token của user {UserId}; thu hồi toàn bộ phiên", stored.UserId);
                await RevokeAllAsync(stored.UserId, now, ct);
                await db.SaveChangesAsync(ct);
            }
            throw AppException.Unauthorized(ErrorCodes.InvalidRefreshToken, InvalidRefreshMessage);
        }

        if (stored.ExpiresAt <= now)
            throw AppException.Unauthorized(ErrorCodes.InvalidRefreshToken, InvalidRefreshMessage);

        if (!stored.User.IsActive)
        {
            stored.RevokedAt = now;
            await db.SaveChangesAsync(ct);
            throw AppException.Forbidden(ErrorCodes.AccountLocked, LockedMessage);
        }

        var session = IssueSession(stored.User, now, ipAddress, out var newHash);
        stored.RevokedAt = now;
        stored.ReplacedByTokenHash = newHash;
        await db.SaveChangesAsync(ct);
        return session;
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(rawRefreshToken)) return;

        var hash = tokens.HashRefreshToken(rawRefreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || stored.RevokedAt is not null) return;

        stored.RevokedAt = Now;
        await db.SaveChangesAsync(ct);
    }

    public async Task<AuthSession> ChangePasswordAsync(int userId, ChangePasswordRequest request, string? ipAddress,
        CancellationToken ct = default)
    {
        var user = await db.Users.Include(u => u.Faculty).SingleOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập lại.");

        if (!user.IsActive)
            throw AppException.Forbidden(ErrorCodes.AccountLocked, LockedMessage);

        if (!hasher.Verify(request.CurrentPassword, user.PasswordHash))
            throw AppException.BadRequest(ErrorCodes.InvalidCurrentPassword, "Mật khẩu hiện tại không đúng.");

        var errors = PasswordPolicy.Validate(request.NewPassword, user.Username).ToList();
        if (request.NewPassword == request.CurrentPassword)
            errors.Add("Mật khẩu mới phải khác mật khẩu hiện tại.");
        if (errors.Count > 0)
            throw AppException.BadRequest(ErrorCodes.WeakPassword, "Mật khẩu mới chưa đạt yêu cầu.",
                new Dictionary<string, string[]> { ["newPassword"] = errors.ToArray() });

        var now = Now;
        user.PasswordHash = hasher.Hash(request.NewPassword);
        user.PasswordChangedAt = now;
        user.MustChangePassword = false;

        // Đăng xuất mọi thiết bị khác, cấp phiên mới cho thiết bị hiện tại.
        await RevokeAllAsync(user.Id, now, ct);
        var session = IssueSession(user, now, ipAddress, out _);
        await db.SaveChangesAsync(ct);
        return session;
    }

    public async Task<UserInfoDto> GetCurrentUserAsync(int userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Faculty).SingleOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập lại.");
        return ToDto(user);
    }

    public async Task<UserInfoDto> UpdateProfileAsync(int userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await db.Users.Include(u => u.Faculty).SingleOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập lại.");

        if (!user.IsActive)
            throw AppException.Forbidden(ErrorCodes.AccountLocked, LockedMessage);

        var fullName = request.FullName.Trim();
        if (fullName.Length == 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]> { ["fullName"] = ["Vui lòng nhập họ và tên."] });

        user.FullName = fullName;
        user.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        await db.SaveChangesAsync(ct);
        return ToDto(user);
    }

    public async Task<bool> IsSessionValidAsync(int userId, long passwordVersion, CancellationToken ct = default)
    {
        var state = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.IsActive, u.PasswordChangedAt })
            .SingleOrDefaultAsync(ct);

        return state is not null
               && state.IsActive
               && TokenService.PasswordVersion(state.PasswordChangedAt) == passwordVersion;
    }

    private AuthSession IssueSession(User user, DateTime now, string? ipAddress, out string refreshHash)
    {
        var (accessToken, accessExpires) = tokens.CreateAccessToken(user, now);
        var rawRefresh = tokens.GenerateRefreshToken();
        refreshHash = tokens.HashRefreshToken(rawRefresh);
        var refreshExpires = now.AddDays(jwtOptions.Value.RefreshTokenDays);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAt = refreshExpires,
            CreatedAt = now,
            CreatedByIp = ipAddress
        });

        return new AuthSession(accessToken, accessExpires, rawRefresh, refreshExpires, ToDto(user));
    }

    private async Task RevokeAllAsync(int userId, DateTime now, CancellationToken ct)
    {
        var active = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in active) t.RevokedAt = now;
    }

    /// <summary>Dọn token đã hết hạn của user để bảng không phình to. Refresh token không phải dữ liệu nghiệp vụ.</summary>
    private async Task RemoveExpiredTokensAsync(int userId, DateTime now, CancellationToken ct)
    {
        var expired = await db.RefreshTokens.Where(t => t.UserId == userId && t.ExpiresAt < now).ToListAsync(ct);
        db.RefreshTokens.RemoveRange(expired);
    }

    private static UserInfoDto ToDto(User u) =>
        new(u.Id, u.Username, u.FullName, u.Email, u.Phone, u.Role, u.MustChangePassword,
            u.FacultyId, u.Faculty?.Code, u.Faculty?.Name);
}
