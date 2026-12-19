using CDTN.BLL.Auth;
using CDTN.BLL.Seed;
using CDTN.DAL;
using Microsoft.Extensions.DependencyInjection;

namespace CDTN.BLL;

public static class DependencyInjection
{
    /// <summary>Đăng ký lớp nghiệp vụ và lớp dữ liệu. Options (Jwt, Seed) được bind ở lớp API.</summary>
    public static IServiceCollection AddBusinessLayer(this IServiceCollection services, string connectionString)
    {
        services.AddDataAccess(connectionString);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher>(new BCryptPasswordHasher());
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<Admin.IAccountService, Admin.AccountService>();
        services.AddScoped<Admin.IFacultyService, Admin.FacultyService>();
        services.AddScoped<TopicPeriods.ITopicPeriodService, TopicPeriods.TopicPeriodService>();
        services.AddScoped<Admin.IClassService, Admin.ClassService>();
        services.AddScoped<Common.IClassViewAccess, Common.ClassViewAccess>();
        services.AddScoped<Teaching.ILecturerAccess, Teaching.LecturerAccess>();
        services.AddScoped<Teaching.ILecturerClassService, Teaching.LecturerClassService>();
        services.AddScoped<Teaching.ITopicService, Teaching.TopicService>();
        services.AddScoped<Teaching.IRequestService, Teaching.RequestService>();
        services.AddScoped<Teaching.IStudentGroupService, Teaching.StudentGroupService>();
        services.AddScoped<Students.IStudentClassService, Students.StudentClassService>();
        services.AddScoped<Students.IStudentInvitationService, Students.StudentInvitationService>();
        services.AddScoped<Notifications.INotificationService, Notifications.NotificationService>();
        services.AddScoped<Dashboard.IDashboardService, Dashboard.DashboardService>();
        services.AddScoped<Reservations.IReservationExpirationProcessor, Reservations.ReservationExpirationProcessor>();
        services.AddSingleton<AI.IAiQuotaGate, AI.InMemoryAiQuotaGate>();
        services.AddSingleton<AI.IAiBudgetGate, AI.InMemoryAiBudgetGate>();
        services.AddScoped<AI.ITopicSuggestionService, AI.TopicSuggestionService>();
        services.AddScoped<AI.IAiSuggestionProvider, AI.DisabledAiSuggestionProvider>();
        services.AddScoped<Reports.IReportService, Reports.ReportService>();
        services.AddSingleton<Reports.IReportFileStorage, Reports.LocalReportFileStorage>();
        services.AddScoped<AdminSeeder>();

        return services;
    }
}
