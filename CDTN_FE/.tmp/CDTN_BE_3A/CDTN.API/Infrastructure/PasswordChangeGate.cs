using System.Text.Json;
using CDTN.BLL.Common;

namespace CDTN.API.Infrastructure;

/// <summary>Đánh dấu endpoint vẫn dùng được khi người dùng chưa đổi mật khẩu lần đầu.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowWhenPasswordChangeRequiredAttribute : Attribute;

/// <summary>
/// Chặn mọi API (trừ các endpoint được đánh dấu) khi tài khoản còn dùng mật khẩu tạm do Admin cấp.
/// Kiểm tra ở Backend nên không thể vượt qua bằng cách sửa giao diện.
/// </summary>
public sealed class PasswordChangeGateMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated == true
            && user.FindFirst(AppClaims.MustChangePassword)?.Value == "true"
            && context.GetEndpoint()?.Metadata.GetMetadata<AllowWhenPasswordChangeRequiredAttribute>() is null)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new ErrorResponse
            {
                Code = ErrorCodes.PasswordChangeRequired,
                Message = "Bạn cần đổi mật khẩu trước khi sử dụng hệ thống.",
                TraceId = context.TraceIdentifier
            }, JsonDefaults.Web));
            return;
        }

        await next(context);
    }
}
