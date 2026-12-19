using CDTN.BLL.Auth;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CDTN.BLL.Seed;

public enum AdminSeedResult { NotConfigured, AlreadyExists, UsernameTaken, InvalidPassword, Created }

/// <summary>
/// Tạo tài khoản Admin đầu tiên từ cấu hình bảo mật (user-secrets / biến môi trường).
/// An toàn khi chạy nhiều lần: nếu đã có bất kỳ Admin nào thì bỏ qua, không ghi đè mật khẩu.
/// </summary>
public sealed class AdminSeeder(
    AppDbContext db,
    IPasswordHasher hasher,
    IOptions<SeedOptions> options,
    TimeProvider clock,
    ILogger<AdminSeeder> logger)
{
    public async Task<AdminSeedResult> SeedAsync(CancellationToken ct = default)
    {
        var opt = options.Value;
        var username = opt.AdminUsername?.Trim();

        if (!opt.AllowAdminCreation)
        {
            logger.LogInformation("Admin seeder is disabled because Seed:AllowAdminCreation is not enabled.");
            return AdminSeedResult.NotConfigured;
        }

        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin, ct))
        {
            logger.LogInformation("Đã có tài khoản Admin, bỏ qua bước tạo Admin đầu tiên");
            return AdminSeedResult.AlreadyExists;
        }

        if (string.IsNullOrEmpty(username))
        {
            logger.LogWarning("Chưa có tài khoản Admin và chưa cấu hình Seed:AdminUsername / Seed:AdminPassword");
            return AdminSeedResult.NotConfigured;
        }

        if (await db.Users.AnyAsync(u => u.Username == username, ct))
        {
            logger.LogError("Không thể tạo Admin: username '{Username}' đã được dùng cho tài khoản khác", username);
            return AdminSeedResult.UsernameTaken;
        }

        var errors = PasswordPolicy.Validate(opt.AdminPassword, username);
        if (errors.Count > 0)
        {
            logger.LogError("Không thể tạo Admin: Seed:AdminPassword chưa đạt yêu cầu ({Errors})", string.Join(" ", errors));
            return AdminSeedResult.InvalidPassword;
        }

        db.Users.Add(new User
        {
            Username = username,
            PasswordHash = hasher.Hash(opt.AdminPassword!),
            FullName = opt.AdminFullName,
            Role = UserRole.Admin,
            IsActive = true,
            MustChangePassword = true,
            PasswordChangedAt = clock.GetUtcNow().UtcDateTime
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Hai tiến trình khởi động cùng lúc: unique(username) chặn bản ghi thứ hai.
            logger.LogWarning("Tài khoản Admin vừa được tạo bởi tiến trình khác");
            return AdminSeedResult.AlreadyExists;
        }

        logger.LogInformation("Đã tạo tài khoản Admin đầu tiên '{Username}'. Hãy đăng nhập và đổi mật khẩu", username);
        return AdminSeedResult.Created;
    }
}
