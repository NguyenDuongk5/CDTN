namespace CDTN.BLL.Common;

/// <summary>
/// Lỗi nghiệp vụ có chủ đích. Middleware ở lớp API chuyển thành JSON với đúng HTTP status.
/// Message phải an toàn để hiển thị cho người dùng (không chứa chi tiết kỹ thuật).
/// </summary>
public class AppException(int statusCode, string code, string message,
    IDictionary<string, string[]>? errors = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public IDictionary<string, string[]>? Errors { get; } = errors;

    public static AppException BadRequest(string code, string message, IDictionary<string, string[]>? errors = null)
        => new(400, code, message, errors);
    public static AppException Unauthorized(string code, string message) => new(401, code, message);
    public static AppException Forbidden(string code, string message) => new(403, code, message);
    public static AppException NotFound(string code, string message) => new(404, code, message);
    public static AppException Conflict(string code, string message) => new(409, code, message);
}

public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string InvalidRefreshToken = "INVALID_REFRESH_TOKEN";
    public const string PasswordChangeRequired = "PASSWORD_CHANGE_REQUIRED";
    public const string InvalidCurrentPassword = "INVALID_CURRENT_PASSWORD";
    public const string WeakPassword = "WEAK_PASSWORD";
    public const string CsrfCheckFailed = "CSRF_CHECK_FAILED";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string Duplicate = "DUPLICATE";
    public const string InvalidReference = "INVALID_REFERENCE";
    public const string InUse = "IN_USE";
    public const string InvalidState = "INVALID_STATE";
    public const string ReservationExpired = "RESERVATION_EXPIRED";
    public const string AlreadyInGroup = "ALREADY_IN_GROUP";
    public const string GroupFull = "GROUP_FULL";
    public const string InvalidMember = "INVALID_MEMBER";
    public const string InsufficientMembers = "INSUFFICIENT_MEMBERS";
    public const string LeaderTransferRequired = "LEADER_TRANSFER_REQUIRED";
    public const string ConstraintViolated = "CONSTRAINT_VIOLATED";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string TooManyRequests = "TOO_MANY_REQUESTS";
    public const string AiTimeout = "AI_TIMEOUT";
    public const string AiProviderUnavailable = "AI_PROVIDER_UNAVAILABLE";
    public const string AiInvalidResponse = "AI_INVALID_RESPONSE";
    public const string AiBudgetExceeded = "AI_BUDGET_EXCEEDED";
    public const string AiQuotaStoreUnavailable = "AI_QUOTA_STORE_UNAVAILABLE";
    public const string InternalError = "INTERNAL_ERROR";
}
