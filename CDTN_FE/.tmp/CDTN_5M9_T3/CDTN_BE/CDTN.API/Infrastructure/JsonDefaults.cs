using System.Text.Json;

namespace CDTN.API.Infrastructure;

/// <summary>Tùy chọn JSON cho phản hồi lỗi viết tay (camelCase, giống controller). .NET 8 chưa có JsonSerializerOptions.Web.</summary>
public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
}
