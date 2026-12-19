using CDTN.BLL.Auth;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CDTN.Tests;

/// <summary>Đồng hồ giả để điều khiển thời gian trong test (hết hạn token...).</summary>
public sealed class FakeClock(DateTime startUtc) : TimeProvider
{
    public DateTime UtcNow { get; set; } = startUtc;
    public override DateTimeOffset GetUtcNow() => new(UtcNow, TimeSpan.Zero);
    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
}

public static class TestHelpers
{
    // Khóa chỉ dùng trong test, không phải secret thật.
    public static JwtOptions Jwt() => new()
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        SigningKey = "unit-test-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz",
        AccessTokenMinutes = 15,
        RefreshTokenDays = 7
    };

    /// <summary>
    /// DB in-memory riêng cho mỗi test. Lưu ý: không kiểm tra unique/FK/generated column như MySQL,
    /// nên chỉ dùng để test logic BLL; ràng buộc DB được kiểm chứng trên MySQL thật.
    /// </summary>
    public static AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            // In-memory không hỗ trợ transaction; bỏ qua cảnh báo để test được luồng có BeginTransaction.
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);

    // Work factor thấp để test chạy nhanh; production dùng 12.
    public static readonly IPasswordHasher Hasher = new BCryptPasswordHasher(workFactor: 4);

    public static User AddUser(AppDbContext db, string username, string password,
        UserRole role = UserRole.Student, bool active = true, bool mustChange = false)
    {
        var user = new User
        {
            Username = username,
            PasswordHash = Hasher.Hash(password),
            FullName = "Người dùng " + username,
            Role = role,
            IsActive = active,
            MustChangePassword = mustChange
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    public static IOptions<T> Opt<T>(T value) where T : class => Options.Create(value);
}
