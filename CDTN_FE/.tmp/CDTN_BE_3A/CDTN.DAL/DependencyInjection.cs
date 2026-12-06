using Microsoft.Extensions.DependencyInjection;

namespace CDTN.DAL;

public static class DependencyInjection
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services, string connectionString)
    {
        // Không bật EnableRetryOnFailure: xung đột với transaction tự mở ở BLL (duyệt yêu cầu).
        services.AddDbContext<AppDbContext>(options => DbSetup.Configure(options, connectionString));
        return services;
    }
}
