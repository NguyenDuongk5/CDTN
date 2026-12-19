using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using System.Xml.Linq;

namespace CDTN.DAL;

/// <summary>
/// Chỉ dùng cho "dotnet ef migrations add/script". Cấu hình được đọc từ project API,
/// nơi khai báo appsettings và UserSecretsId; không chứa thông tin kết nối trong source.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var apiProjectDirectory = FindApiProjectDirectory();
        var configuration = BuildConfiguration(apiProjectDirectory);
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Không tìm thấy ConnectionStrings:Default trong appsettings, User Secrets của CDTN.API " +
                $"hoặc Environment Variables. API project: '{apiProjectDirectory}'.");

        var options = new DbContextOptionsBuilder<AppDbContext>();
        DbSetup.Configure(options, connectionString);
        return new AppDbContext(options.Options);
    }

    private static IConfigurationRoot BuildConfiguration(string apiProjectDirectory)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? "Development";
        var builder = new ConfigurationBuilder()
            .SetBasePath(apiProjectDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: false);

        var userSecretsId = ReadUserSecretsId(apiProjectDirectory);
        if (!string.IsNullOrWhiteSpace(userSecretsId))
            builder.AddUserSecrets(userSecretsId, true);

        return builder.AddEnvironmentVariables().Build();
    }

    private static string FindApiProjectDirectory()
    {
        var startingDirectories = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
        foreach (var startingDirectory in startingDirectories)
        {
            var directory = new DirectoryInfo(startingDirectory);
            while (directory is not null)
            {
                var apiDirectory = Path.Combine(directory.FullName, "CDTN.API");
                if (File.Exists(Path.Combine(apiDirectory, "CDTN.API.csproj"))) return apiDirectory;
                directory = directory.Parent;
            }
        }

        throw new InvalidOperationException(
            "Không tìm thấy CDTN.API/CDTN.API.csproj để nạp appsettings và User Secrets cho design-time DbContext.");
    }

    private static string? ReadUserSecretsId(string apiProjectDirectory)
    {
        var projectFile = Path.Combine(apiProjectDirectory, "CDTN.API.csproj");
        var project = XDocument.Load(projectFile);
        return project.Descendants("UserSecretsId").Select(x => x.Value.Trim()).FirstOrDefault();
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
