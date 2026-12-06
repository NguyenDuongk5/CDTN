namespace CDTN.BLL.Common;

/// <summary>Định dạng phản hồi thống nhất cho mọi API.</summary>
public sealed class ApiResponse<T>
{
    public bool Success { get; init; } = true;
    public T? Data { get; init; }
    public string? Message { get; init; }

    public static ApiResponse<T> Ok(T data, string? message = null) => new() { Data = data, Message = message };
}

public sealed class ApiResponse
{
    public bool Success { get; init; } = true;
    public string? Message { get; init; }

    public static ApiResponse Ok(string? message = null) => new() { Message = message };
}

public sealed class ErrorResponse
{
    public bool Success { get; init; }
    public string Code { get; init; } = null!;
    public string Message { get; init; } = null!;
    public IDictionary<string, string[]>? Errors { get; init; }
    public string? TraceId { get; init; }
}
