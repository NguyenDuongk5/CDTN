using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CDTN.DAL;

/// <summary>
/// Chỉ dùng cho "dotnet ef migrations add/script". Không cần kết nối DB, không chứa thông tin kết nối.
/// Áp migration vào DB thật: dùng "dotnet ef database update --connection ..." hoặc chạy script SQL đã xuất.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        DbSetup.Configure(options, connectionString: null);
        return new AppDbContext(options.Options);
    }
}

public static class DbSetup
{
    // Khớp với MySQL server thực tế (8.0.41). Khai báo cố định để không phải kết nối DB khi khởi động/migration.
    public static readonly ServerVersion ServerVersion = new MySqlServerVersion(new Version(8, 0, 41));

    public static void Configure(DbContextOptionsBuilder options, string? connectionString)
    {
        if (connectionString is null)
            options.UseMySql(ServerVersion, Mysql);
        else
            options.UseMySql(connectionString, ServerVersion, Mysql);

        options.UseSnakeCaseNamingConvention();
    }

    private static void Mysql(Microsoft.EntityFrameworkCore.Infrastructure.MySqlDbContextOptionsBuilder b) =>
        b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)
         .SchemaBehavior(Pomelo.EntityFrameworkCore.MySql.Infrastructure.MySqlSchemaBehavior.Ignore);
}
