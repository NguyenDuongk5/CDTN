using System.Text.Json;
using System.Threading.RateLimiting;
using CDTN.BLL.Common;
using Microsoft.AspNetCore.RateLimiting;

namespace CDTN.API.Infrastructure;

/// <summary>Giới hạn số lần gọi theo IP để chống dò mật khẩu.</summary>
public static class RateLimitPolicies
{
    public const string Login = "login";
    public const string Refresh = "refresh";

    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Login, ctx => FixedWindow(ctx, permits: 10, TimeSpan.FromMinutes(1)));
            options.AddPolicy(Refresh, ctx => FixedWindow(ctx, permits: 30, TimeSpan.FromMinutes(1)));
            options.OnRejected = async (ctx, ct) =>
            {
                ctx.HttpContext.Response.ContentType = "application/json; charset=utf-8";
                await ctx.HttpContext.Response.WriteAsync(JsonSerializer.Serialize(new ErrorResponse
                {
                    Code = ErrorCodes.TooManyRequests,
                    Message = "Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.",
                    TraceId = ctx.HttpContext.TraceIdentifier
                }, JsonDefaults.Web), ct);
            };
        });
        return services;
    }

    private static RateLimitPartition<string> FixedWindow(HttpContext ctx, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });
}
