using CDTN.BLL.Auth;
using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CDTN.Tests;

public class AuthServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 21, 8, 0, 0, DateTimeKind.Utc));
    private readonly TokenService _tokens = new(TestHelpers.Opt(TestHelpers.Jwt()));
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _sut = new AuthService(_db, TestHelpers.Hasher, _tokens, TestHelpers.Opt(TestHelpers.Jwt()),
            _clock, NullLogger<AuthService>.Instance);
    }

    private static LoginRequest Login(string u, string p) => new() { Username = u, Password = p };

    [Fact]
    public async Task Login_success_returns_role_and_stores_only_hashed_refresh_token()
    {
        var faculty = new Faculty { Code = "CNTT", Name = "Công nghệ thông tin" };
        _db.Faculties.Add(faculty);
        await _db.SaveChangesAsync();
        var user = TestHelpers.AddUser(_db, "gv001", "abc12345", UserRole.Lecturer, mustChange: true);
        user.FacultyId = faculty.Id;
        await _db.SaveChangesAsync();

        var session = await _sut.LoginAsync(Login(" gv001 ", "abc12345"), "127.0.0.1");

        Assert.Equal(user.Id, session.User.Id);
        Assert.Equal(UserRole.Lecturer, session.User.Role);
        Assert.True(session.User.MustChangePassword);
        Assert.Equal(faculty.Id, session.User.FacultyId);
        Assert.Equal("CNTT", session.User.FacultyCode);
        Assert.Equal("Công nghệ thông tin", session.User.FacultyName);
        Assert.Equal(_clock.UtcNow.AddDays(7), session.RefreshTokenExpiresAt);

        var stored = await _db.RefreshTokens.SingleAsync();
        Assert.NotEqual(session.RefreshToken, stored.TokenHash);
        Assert.Equal(_tokens.HashRefreshToken(session.RefreshToken), stored.TokenHash);
        Assert.Equal(_clock.UtcNow, (await _db.Users.FindAsync(user.Id))!.LastLoginAt);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_give_same_error()
    {
        TestHelpers.AddUser(_db, "sv001", "abc12345");

        var wrongPwd = await Assert.ThrowsAsync<AppException>(() => _sut.LoginAsync(Login("sv001", "sai12345"), null));
        var noUser = await Assert.ThrowsAsync<AppException>(() => _sut.LoginAsync(Login("khongco", "abc12345"), null));

        Assert.Equal(401, wrongPwd.StatusCode);
        Assert.Equal(wrongPwd.Code, noUser.Code);
        Assert.Equal(wrongPwd.Message, noUser.Message);
        Assert.Empty(_db.RefreshTokens);
    }

    [Fact]
    public async Task Locked_account_cannot_login()
    {
        TestHelpers.AddUser(_db, "sv002", "abc12345", active: false);
        var ex = await Assert.ThrowsAsync<AppException>(() => _sut.LoginAsync(Login("sv002", "abc12345"), null));
        Assert.Equal(ErrorCodes.AccountLocked, ex.Code);
        Assert.Empty(_db.RefreshTokens);
    }

    [Fact]
    public async Task Refresh_rotates_token_and_old_token_cannot_be_reused()
    {
        TestHelpers.AddUser(_db, "sv003", "abc12345");
        var first = await _sut.LoginAsync(Login("sv003", "abc12345"), null);

        var second = await _sut.RefreshAsync(first.RefreshToken, null);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);

        // Dùng lại token cũ => bị từ chối và mọi phiên của user bị thu hồi (kể cả token mới).
        await Assert.ThrowsAsync<AppException>(() => _sut.RefreshAsync(first.RefreshToken, null));
        await Assert.ThrowsAsync<AppException>(() => _sut.RefreshAsync(second.RefreshToken, null));
        Assert.All(_db.RefreshTokens, t => Assert.NotNull(t.RevokedAt));
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        TestHelpers.AddUser(_db, "sv004", "abc12345");
        var session = await _sut.LoginAsync(Login("sv004", "abc12345"), null);

        _clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));

        var ex = await Assert.ThrowsAsync<AppException>(() => _sut.RefreshAsync(session.RefreshToken, null));
        Assert.Equal(ErrorCodes.InvalidRefreshToken, ex.Code);
    }

    [Fact]
    public async Task Refresh_fails_after_account_is_locked()
    {
        var user = TestHelpers.AddUser(_db, "sv005", "abc12345");
        var session = await _sut.LoginAsync(Login("sv005", "abc12345"), null);

        user.IsActive = false;
        await _db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => _sut.RefreshAsync(session.RefreshToken, null));
        Assert.Equal(ErrorCodes.AccountLocked, ex.Code);
    }

    [Fact]
    public async Task Logout_revokes_token_and_is_idempotent()
    {
        TestHelpers.AddUser(_db, "sv006", "abc12345");
        var session = await _sut.LoginAsync(Login("sv006", "abc12345"), null);

        await _sut.LogoutAsync(session.RefreshToken);
        await _sut.LogoutAsync(session.RefreshToken);
        await _sut.LogoutAsync(null);
        await _sut.LogoutAsync("khong-ton-tai");

        await Assert.ThrowsAsync<AppException>(() => _sut.RefreshAsync(session.RefreshToken, null));
    }

    [Fact]
    public async Task Change_password_clears_flag_revokes_other_sessions_and_invalidates_old_access_tokens()
    {
        var user = TestHelpers.AddUser(_db, "sv007", "abc12345", mustChange: true);
        var deviceA = await _sut.LoginAsync(Login("sv007", "abc12345"), null);
        var oldVersion = TokenService.PasswordVersion(user.PasswordChangedAt);
        Assert.True(await _sut.IsSessionValidAsync(user.Id, oldVersion));

        _clock.Advance(TimeSpan.FromMinutes(1));
        var changed = await _sut.ChangePasswordAsync(user.Id,
            new ChangePasswordRequest { CurrentPassword = "abc12345", NewPassword = "moi98765" }, null);

        Assert.False(changed.User.MustChangePassword);
        await Assert.ThrowsAsync<AppException>(() => _sut.RefreshAsync(deviceA.RefreshToken, null));
        await _sut.RefreshAsync(changed.RefreshToken, null);
        Assert.False(await _sut.IsSessionValidAsync(user.Id, oldVersion));

        await _sut.LoginAsync(Login("sv007", "moi98765"), null);
        await Assert.ThrowsAsync<AppException>(() => _sut.LoginAsync(Login("sv007", "abc12345"), null));
    }

    [Theory]
    [InlineData("sai12345", "moi98765", ErrorCodes.InvalidCurrentPassword)]
    [InlineData("abc12345", "ngan1", ErrorCodes.WeakPassword)]
    [InlineData("abc12345", "abc12345", ErrorCodes.WeakPassword)]
    [InlineData("abc12345", "sv008", ErrorCodes.WeakPassword)]
    public async Task Change_password_validates_input(string current, string next, string expectedCode)
    {
        var user = TestHelpers.AddUser(_db, "sv008", "abc12345", mustChange: true);

        var ex = await Assert.ThrowsAsync<AppException>(() => _sut.ChangePasswordAsync(user.Id,
            new ChangePasswordRequest { CurrentPassword = current, NewPassword = next }, null));

        Assert.Equal(expectedCode, ex.Code);
        Assert.True((await _db.Users.FindAsync(user.Id))!.MustChangePassword);
    }

    [Fact]
    public async Task Session_is_invalid_for_locked_or_missing_user()
    {
        var user = TestHelpers.AddUser(_db, "sv009", "abc12345");
        var version = TokenService.PasswordVersion(user.PasswordChangedAt);

        user.IsActive = false;
        await _db.SaveChangesAsync();

        Assert.False(await _sut.IsSessionValidAsync(user.Id, version));
        Assert.False(await _sut.IsSessionValidAsync(99999, 0));
    }

    [Fact]
    public async Task Update_profile_changes_only_allowed_fields_and_returns_latest_data()
    {
        var user = TestHelpers.AddUser(_db, "sv010", "abc12345");
        user.Email = "managed@example.test";
        user.Phone = "0900000000";
        var originalRole = user.Role;
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateProfileAsync(user.Id,
            new UpdateProfileRequest { FullName = "  Nguyễn Văn Mới  ", Phone = "+84912345678" });

        Assert.Equal("Nguyễn Văn Mới", result.FullName);
        Assert.Equal("+84912345678", result.Phone);
        Assert.Equal("managed@example.test", result.Email);
        var stored = await _db.Users.FindAsync(user.Id);
        Assert.Equal(originalRole, stored!.Role);
        Assert.Equal("sv010", stored.Username);
        Assert.Equal("managed@example.test", stored.Email);
    }

    [Fact]
    public async Task Update_profile_rejects_blank_name_and_locked_account()
    {
        var active = TestHelpers.AddUser(_db, "sv011", "abc12345");
        var blank = await Assert.ThrowsAsync<AppException>(() => _sut.UpdateProfileAsync(active.Id,
            new UpdateProfileRequest { FullName = "   ", Phone = null }));
        Assert.Equal(ErrorCodes.ValidationFailed, blank.Code);

        var locked = TestHelpers.AddUser(_db, "sv012", "abc12345", active: false);
        var denied = await Assert.ThrowsAsync<AppException>(() => _sut.UpdateProfileAsync(locked.Id,
            new UpdateProfileRequest { FullName = "Không được lưu" }));
        Assert.Equal(ErrorCodes.AccountLocked, denied.Code);
    }
}
