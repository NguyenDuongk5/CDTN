using CDTN.API.Infrastructure;
using System.Text.Json;
using CDTN.BLL.Common;

namespace CDTN.API.Middleware;

/// <summary>
/// Bắt mọi exception và trả về JSON thống nhất. Lỗi không lường trước chỉ trả thông báo chung
/// kèm traceId; chi tiết kỹ thuật chỉ ghi vào log, không gửi cho client.
/// </summary>
public sealed class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Client đã hủy request, không cần phản hồi.
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
            {
                logger.LogError(ex, "Lỗi sau khi đã bắt đầu gửi phản hồi");
                throw;
            }

            var appEx = ex as AppException ?? DbErrorTranslator.Translate(ex);
            if (appEx is null)
            {
                logger.LogError(ex, "Lỗi không xử lý được tại {Method} {Path}", context.Request.Method, context.Request.Path);
                appEx = new AppException(500, ErrorCodes.InternalError, "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.");
            }
            else if (ex is not AppException)
            {
                logger.LogWarning(ex, "Lỗi ràng buộc dữ liệu: {Code}", appEx.Code);
            }

            await WriteAsync(context, appEx);
        }
    }

    private static Task WriteAsync(HttpContext context, AppException ex)
    {
        context.Response.Clear();
        context.Response.StatusCode = ex.StatusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsync(JsonSerializer.Serialize(new ErrorResponse
        {
            Code = ex.Code,
            Message = ex.Message,
            Errors = ex.Errors,
            TraceId = context.TraceIdentifier
        }, JsonDefaults.Web));
    }
}
