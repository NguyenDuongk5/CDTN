using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Admin;

public interface IFacultyService
{
    Task<IReadOnlyList<FacultyDto>> ListAsync(CancellationToken ct = default);
    Task<FacultyDto> CreateAsync(CreateFacultyRequest request, CancellationToken ct = default);
    Task<FacultyDto> UpdateAsync(int id, UpdateFacultyRequest request, CancellationToken ct = default);
}

public sealed class FacultyService(AppDbContext db, ICurrentUser currentUser) : IFacultyService
{
    public async Task<IReadOnlyList<FacultyDto>> ListAsync(CancellationToken ct = default) =>
        await db.Faculties.AsNoTracking()
            .OrderBy(f => f.Name).ThenBy(f => f.Id)
            .Select(f => ToDto(f))
            .ToListAsync(ct);

    public async Task<FacultyDto> CreateAsync(CreateFacultyRequest request, CancellationToken ct = default)
    {
        EnsureAdmin();
        var code = Required(request.Code, "code", "Vui lòng nhập mã khoa.").ToUpperInvariant();
        var name = Required(request.Name, "name", "Vui lòng nhập tên khoa.");
        await EnsureUniqueAsync(code, name, null, ct);

        var faculty = new Faculty { Code = code, Name = name };
        db.Faculties.Add(faculty);
        await db.SaveChangesAsync(ct);
        return ToDto(faculty);
    }

    public async Task<FacultyDto> UpdateAsync(int id, UpdateFacultyRequest request, CancellationToken ct = default)
    {
        EnsureAdmin();
        var faculty = await db.Faculties.SingleOrDefaultAsync(f => f.Id == id, ct)
                      ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy khoa.");
        var code = Required(request.Code, "code", "Vui lòng nhập mã khoa.").ToUpperInvariant();
        var name = Required(request.Name, "name", "Vui lòng nhập tên khoa.");
        await EnsureUniqueAsync(code, name, id, ct);

        faculty.Code = code;
        faculty.Name = name;
        await db.SaveChangesAsync(ct);
        return ToDto(faculty);
    }

    private async Task EnsureUniqueAsync(string code, string name, int? exceptId, CancellationToken ct)
    {
        if (await db.Faculties.AnyAsync(f => f.Code == code && f.Id != exceptId, ct))
            throw Duplicate("code", "Mã khoa đã tồn tại.");
        if (await db.Faculties.AnyAsync(f => f.Name == name && f.Id != exceptId, ct))
            throw Duplicate("name", "Tên khoa đã tồn tại.");
    }

    private static FacultyDto ToDto(Faculty f) => new(f.Id, f.Code, f.Name, f.CreatedAt, f.UpdatedAt);

    private void EnsureAdmin()
    {
        if (!currentUser.IsAuthenticated)
            throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
        if (currentUser.Role != UserRole.Admin)
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Bạn không có quyền quản lý khoa.");
    }

    private static string Required(string? value, string field, string message)
    {
        if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Dữ liệu gửi lên không hợp lệ.",
            new Dictionary<string, string[]> { [field] = [message] });
    }

    private static AppException Duplicate(string field, string message) =>
        new(409, ErrorCodes.Duplicate, message, new Dictionary<string, string[]> { [field] = [message] });
}
