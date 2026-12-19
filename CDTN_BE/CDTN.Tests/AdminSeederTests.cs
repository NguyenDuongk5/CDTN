using CDTN.BLL.Auth;
using CDTN.BLL.Seed;
using CDTN.DAL;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CDTN.Tests;

public class AdminSeederTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 21, 8, 0, 0, DateTimeKind.Utc));

    private AdminSeeder Seeder(string? username, string? password) =>
        new(_db, TestHelpers.Hasher,
            TestHelpers.Opt(new SeedOptions { AdminUsername = username, AdminPassword = password, AllowAdminCreation = true }),
            _clock, NullLogger<AdminSeeder>.Instance);

    [Fact]
    public async Task Does_not_create_admin_when_creation_is_not_explicitly_enabled()
    {
        var seeder = new AdminSeeder(_db, TestHelpers.Hasher,
            TestHelpers.Opt(new SeedOptions { AdminUsername = "admin", AdminPassword = "Admin2026x" }),
            _clock, NullLogger<AdminSeeder>.Instance);

        Assert.Equal(AdminSeedResult.NotConfigured, await seeder.SeedAsync());
        Assert.Empty(_db.Users);
    }

    [Fact]
    public async Task Creates_admin_once_and_is_safe_to_run_again()
    {
        Assert.Equal(AdminSeedResult.Created, await Seeder("admin", "Admin2026x").SeedAsync());
        Assert.Equal(AdminSeedResult.AlreadyExists, await Seeder("admin", "Admin2026x").SeedAsync());
        Assert.Equal(AdminSeedResult.AlreadyExists, await Seeder("admin2", "Khac2026x").SeedAsync());

        var admin = await _db.Users.SingleAsync();
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.True(admin.MustChangePassword);
        Assert.True(admin.IsActive);
        Assert.True(TestHelpers.Hasher.Verify("Admin2026x", admin.PasswordHash));
    }

    [Fact]
    public async Task Does_not_overwrite_existing_admin_password()
    {
        TestHelpers.AddUser(_db, "admin", "MatKhauCu1", UserRole.Admin);

        Assert.Equal(AdminSeedResult.AlreadyExists, await Seeder("admin", "MatKhauMoi2").SeedAsync());

        var admin = await _db.Users.SingleAsync();
        Assert.True(TestHelpers.Hasher.Verify("MatKhauCu1", admin.PasswordHash));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "Admin2026x")]
    [InlineData("   ", "Admin2026x")]
    public async Task Skips_when_not_configured(string? username, string? password)
    {
        Assert.Equal(AdminSeedResult.NotConfigured, await Seeder(username, password).SeedAsync());
        Assert.Empty(_db.Users);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ngan1")]
    [InlineData("khongcoso")]
    public async Task Rejects_weak_password(string password)
    {
        Assert.Equal(AdminSeedResult.InvalidPassword, await Seeder("admin", password).SeedAsync());
        Assert.Empty(_db.Users);
    }

    [Fact]
    public async Task Does_not_take_over_username_used_by_another_role()
    {
        TestHelpers.AddUser(_db, "admin", "abc12345", UserRole.Student);

        Assert.Equal(AdminSeedResult.UsernameTaken, await Seeder("admin", "Admin2026x").SeedAsync());
        Assert.Equal(UserRole.Student, (await _db.Users.SingleAsync()).Role);
    }
}
