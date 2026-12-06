using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace CDTN.BLL.Common;

/// <summary>
/// Chuyển lỗi ràng buộc của MySQL thành lỗi nghiệp vụ dễ hiểu.
/// Đây là lớp bảo vệ cuối: BLL vẫn phải kiểm tra trước, DB chỉ chặn khi có tranh chấp đồng thời.
/// </summary>
public static class DbErrorTranslator
{
    private const int DuplicateKey = 1062;
    private const int RowIsReferenced = 1451;
    private const int NoReferencedRow = 1452;
    private const int LockWaitTimeout = 1205;
    private const int Deadlock = 1213;
    private const int CheckConstraintViolated = 3819;

    public static AppException? Translate(Exception ex)
    {
        if (ex is DbUpdateConcurrencyException)
            return AppException.Conflict(ErrorCodes.ConcurrencyConflict,
                "Dữ liệu đã được người khác thay đổi. Vui lòng tải lại và thử lại.");

        var mysql = FindMySqlException(ex);
        if (mysql is null) return null;

        return mysql.Number switch
        {
            DuplicateKey => AppException.Conflict(ErrorCodes.Duplicate,
                "Dữ liệu bị trùng hoặc vi phạm quy tắc duy nhất. Vui lòng tải lại và kiểm tra."),
            RowIsReferenced => AppException.Conflict(ErrorCodes.InUse,
                "Không thể xóa vì dữ liệu đang được sử dụng ở nơi khác."),
            NoReferencedRow => AppException.BadRequest(ErrorCodes.InvalidReference,
                "Dữ liệu liên kết không tồn tại hoặc không thuộc cùng lớp chuyên đề."),
            CheckConstraintViolated => AppException.BadRequest(ErrorCodes.ConstraintViolated,
                "Dữ liệu không hợp lệ theo quy tắc của hệ thống."),
            Deadlock or LockWaitTimeout => AppException.Conflict(ErrorCodes.ConcurrencyConflict,
                "Hệ thống đang bận xử lý yêu cầu khác trên cùng dữ liệu. Vui lòng thử lại."),
            _ => null
        };
    }

    private static MySqlException? FindMySqlException(Exception? ex)
    {
        while (ex is not null)
        {
            if (ex is MySqlException m) return m;
            ex = ex.InnerException;
        }
        return null;
    }
}
