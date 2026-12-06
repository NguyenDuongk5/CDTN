using CDTN.BLL.Common;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CDTN.API.Infrastructure;

public sealed class CorsSettings
{
    public const string Section = "Cors";
    public string[] AllowedOrigins { get; set; } = [];
}

/// <summary>
/// Bảo vệ CSRF cho các endpoint xác thực bằng cookie (refresh, logout).
/// Ngoài SameSite=Strict còn kiểm tra:
/// 1) Header X-Requested-With: form HTML của site khác không tự đặt được header tùy ý,
///    và fetch cross-origin có header này phải qua preflight CORS (bị chặn nếu origin không được phép).
/// 2) Header Origin (nếu trình duyệt gửi) phải là chính API hoặc nằm trong danh sách CORS.
/// Các API còn lại dùng access token trong header Authorization nên không bị CSRF.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireCsrfHeaderAttribute : Attribute, IResourceFilter
{
    public const string HeaderName = "X-Requested-With";
    public const string HeaderValue = "XMLHttpRequest";

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;

        if (!string.Equals(request.Headers[HeaderName], HeaderValue, StringComparison.Ordinal))
            throw AppException.Forbidden(ErrorCodes.CsrfCheckFailed, "Yêu cầu không hợp lệ.");

        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin)) return;

        var self = $"{request.Scheme}://{request.Host}";
        var allowed = context.HttpContext.RequestServices
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<CorsSettings>>().Value.AllowedOrigins;

        if (!string.Equals(origin, self, StringComparison.OrdinalIgnoreCase)
            && !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase))
            throw AppException.Forbidden(ErrorCodes.CsrfCheckFailed, "Yêu cầu không hợp lệ.");
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
