using System.Text.Json;
using System.Text.Json.Serialization;
using CDTN.API;
using CDTN.API.Infrastructure;
using CDTN.API.Infrastructure.AI;
using CDTN.API.Middleware;
using CDTN.BLL;
using CDTN.BLL.AI;
using CDTN.BLL.Auth;
using CDTN.BLL.Common;
using CDTN.BLL.Seed;
using CDTN.BLL.Reports;
using CDTN.DAL;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---- Cấu hình bảo mật: chỉ lấy từ user-secrets / biến môi trường, không ghi trong mã nguồn ----
// Khi kiểm thử tích hợp ở Development có thể chọn một connection string riêng bằng tên khóa,
// tránh ghi đè ConnectionStrings:Default hoặc vô tình chạy migration trên DB chính.
var configuredConnectionName = builder.Environment.IsDevelopment()
    ? Environment.GetEnvironmentVariable("CDTN_CONNECTION_STRING_NAME")?.Trim()
    : null;
var connectionName = string.IsNullOrWhiteSpace(configuredConnectionName) ? "Default" : configuredConnectionName;
if (!System.Text.RegularExpressions.Regex.IsMatch(connectionName, "^[A-Za-z0-9_-]+$"))
    throw new InvalidOperationException("Tên connection string không hợp lệ.");
var connectionString = config.GetConnectionString(connectionName);
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        $"Chưa cấu hình ConnectionStrings:{connectionName}.");

var jwt = config.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (!jwt.HasValidSigningKey)
    throw new InvalidOperationException(
        $"Chưa cấu hình Jwt:SigningKey hoặc khóa ngắn hơn {JwtOptions.MinSigningKeyBytes} byte.");

builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
builder.Services.Configure<SeedOptions>(config.GetSection(SeedOptions.Section));
builder.Services.PostConfigure<SeedOptions>(options =>
{
    // Production giữ hành vi seeder hiện có; Development phải bật rõ ràng trong cấu hình.
    if (!builder.Environment.IsDevelopment()) options.AllowAdminCreation = true;
});
builder.Services.Configure<ReservationExpirationWorkerOptions>(config.GetSection(ReservationExpirationWorkerOptions.Section));
builder.Services.Configure<AuthCookieOptions>(config.GetSection(AuthCookieOptions.Section));
builder.Services.Configure<CorsSettings>(config.GetSection(CorsSettings.Section));
builder.Services.Configure<AiOptions>(config.GetSection(AiOptions.Section));
builder.Services.Configure<ReportOptions>(config.GetSection(ReportOptions.Section));

// ---- Các lớp BLL + DAL ----
builder.Services.AddBusinessLayer(connectionString);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddHttpClient<OpenAiTopicSuggestionProvider>((sp, client) =>
{
    var ai = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiOptions>>().Value;
    if (Uri.TryCreate(ai.BaseUrl, UriKind.Absolute, out var baseUri)) client.BaseAddress = baseUri;
    client.Timeout = Timeout.InfiniteTimeSpan;
});
builder.Services.AddHttpClient<GeminiTopicSuggestionProvider>((sp, client) =>
{
    var ai = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiOptions>>().Value;
    if (Uri.TryCreate(ai.BaseUrl, UriKind.Absolute, out var baseUri)) client.BaseAddress = baseUri;
    client.Timeout = Timeout.InfiniteTimeSpan;
});
builder.Services.AddScoped<IAiSuggestionProvider>(sp =>
{
    var ai = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiOptions>>().Value;
    return AiSuggestionProviderFactory.Create(sp, ai.Provider);
});
builder.Services.AddSingleton<MockTopicSuggestionProvider>();

// ---- Xác thực JWT ----
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // giữ nguyên tên claim "sub", "role"...
        options.TokenValidationParameters = new TokenService(Microsoft.Extensions.Options.Options.Create(jwt))
            .GetValidationParameters();
        options.Events = new JwtBearerEvents
        {
            // Token hợp lệ về chữ ký vẫn bị từ chối nếu tài khoản bị khóa hoặc mật khẩu đã đổi.
            OnTokenValidated = async ctx =>
            {
                var principal = ctx.Principal!;
                var valid = int.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                            && long.TryParse(principal.FindFirst(AppClaims.PasswordVersion)?.Value, out var pwv)
                            && await ctx.HttpContext.RequestServices.GetRequiredService<IAuthService>()
                                .IsSessionValidAsync(userId, pwv, ctx.HttpContext.RequestAborted);
                if (!valid) ctx.Fail("Phiên đăng nhập không còn hiệu lực.");
            },
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                await WriteError(ctx.Response, 401, ErrorCodes.Unauthenticated,
                    "Phiên đăng nhập đã hết hạn hoặc không hợp lệ. Vui lòng đăng nhập lại.", ctx.HttpContext.TraceIdentifier);
            },
            OnForbidden = ctx => WriteError(ctx.Response, 403, ErrorCodes.Forbidden,
                "Bạn không có quyền thực hiện thao tác này.", ctx.HttpContext.TraceIdentifier)
        };
    });

builder.Services.AddAuthorizationBuilder()
    // Mặc định mọi API đều yêu cầu đăng nhập; API công khai phải ghi rõ [AllowAnonymous].
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build());

// ---- CORS: chỉ cho phép đúng origin của frontend, có gửi kèm cookie ----
const string CorsPolicy = "frontend";
var allowedOrigins = config.GetSection(CorsSettings.Section).Get<CorsSettings>()?.AllowedOrigins ?? [];
builder.Services.AddCors(o => o.AddPolicy(CorsPolicy, p => p
    .WithOrigins(allowedOrigins)
    .AllowCredentials()
    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
    .WithHeaders("Authorization", "Content-Type", RequireCsrfHeaderAttribute.HeaderName)));

builder.Services.AddAppRateLimiting();

// ---- Controllers + JSON ----
builder.Services.AddControllers()
    .AddJsonOptions(o =>
        // Enum trả về dạng chuỗi giống trong DB, vd: "ADMIN", "NOT_STARTED".
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper)))
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
        new BadRequestObjectResult(new ErrorResponse
        {
            Code = ErrorCodes.ValidationFailed,
            Message = "Dữ liệu gửi lên không hợp lệ.",
            Errors = ctx.ModelState
                .Where(kv => kv.Value?.Errors.Count > 0)
                .ToDictionary(
                    kv => JsonNamingPolicy.CamelCase.ConvertName(kv.Key),
                    kv => kv.Value!.Errors.Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "Giá trị không hợp lệ." : e.ErrorMessage).ToArray()),
            TraceId = ctx.HttpContext.TraceIdentifier
        }));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHostedService<CDTN.API.ReservationExpirationWorker>();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "CDTN API", Version = "v1" });
    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    c.AddSecurityDefinition("Bearer", scheme);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = [] });
});

var app = builder.Build();

app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(CorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<PasswordChangeGateMiddleware>();
app.UseAuthorization();
app.MapControllers();

await CheckDatabaseAndSeedAsync(app);

app.Run();

// Không tự chạy migration: chỉ cảnh báo nếu DB chưa cập nhật, rồi tạo Admin đầu tiên nếu cần.
static async Task CheckDatabaseAndSeedAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
    if (pending.Count > 0)
    {
        logger.LogWarning("Database còn {Count} migration chưa áp dụng: {Migrations}. Bỏ qua bước tạo Admin",
            pending.Count, string.Join(", ", pending));
        return;
    }

    await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync();
}

static Task WriteError(HttpResponse response, int status, string code, string message, string traceId)
{
    response.StatusCode = status;
    response.ContentType = "application/json; charset=utf-8";
    return response.WriteAsync(JsonSerializer.Serialize(
        new ErrorResponse { Code = code, Message = message, TraceId = traceId }, JsonDefaults.Web));
}

public partial class Program;
