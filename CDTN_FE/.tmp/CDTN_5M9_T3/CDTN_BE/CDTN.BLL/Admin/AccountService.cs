using System.Text.RegularExpressions;
using CDTN.BLL.Auth;
using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Admin;

public interface IAccountService
{
    Task<PagedResult<LecturerDto>> ListLecturersAsync(AccountListQuery q, CancellationToken ct = default);
    Task<LecturerDto> GetLecturerAsync(int id, CancellationToken ct = default);
    Task<CreatedAccountResult<LecturerDto>> CreateLecturerAsync(CreateLecturerRequest r, CancellationToken ct = default);
    Task<LecturerDto> UpdateLecturerAsync(int id, UpdateLecturerRequest r, CancellationToken ct = default);

    Task<PagedResult<StudentDto>> ListStudentsAsync(AccountListQuery q, CancellationToken ct = default);
    Task<StudentDto> GetStudentAsync(int id, CancellationToken ct = default);
    Task<CreatedAccountResult<StudentDto>> CreateStudentAsync(CreateStudentRequest r, CancellationToken ct = default);
    Task<StudentDto> UpdateStudentAsync(int id, UpdateStudentRequest r, CancellationToken ct = default);

    /// <summary>Khóa/mở khóa tài khoản giảng viên hoặc sinh viên (không áp dụng cho Admin).</summary>
    Task SetActiveAsync(int userId, bool isActive, CancellationToken ct = default);
    Task<ResetPasswordResult> ResetPasswordAsync(int userId, CancellationToken ct = default);
}

public sealed partial class AccountService(AppDbContext db, IPasswordHasher hasher, TimeProvider clock, ICurrentUser currentUser) : IAccountService
{
    [GeneratedRegex("^[A-Za-z0-9._-]{3,50}$")]
    private static partial Regex UsernamePattern();

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Giảng viên ----------
    public async Task<PagedResult<LecturerDto>> ListLecturersAsync(AccountListQuery q, CancellationToken ct = default)
    {
        var query = db.Users.AsNoTracking().Where(u => u.Role == UserRole.Lecturer);
        if (q.IsActive is { } active) query = query.Where(u => u.IsActive == active);
        if (q.SafeKeyword is { } k)
            query = query.Where(u => u.Username.Contains(k) || u.FullName.Contains(k)
                                     || (u.Email != null && u.Email.Contains(k)) || u.Lecturer!.LecturerCode.Contains(k));

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(u => new LecturerDto(u.Id, u.Username, u.FullName, u.Email, u.Phone, u.IsActive, u.MustChangePassword,
                u.FacultyId, u.Faculty != null ? u.Faculty.Code : null, u.Faculty != null ? u.Faculty.Name : null,
                u.Lecturer!.LecturerCode, u.Lecturer.Department, u.Lecturer.AcademicTitle, u.CreatedAt))
            .ToListAsync(ct);
        return new PagedResult<LecturerDto>(items, total, q.SafePage, q.SafePageSize);
    }

    public async Task<LecturerDto> GetLecturerAsync(int id, CancellationToken ct = default) =>
        await db.Users.AsNoTracking().Where(u => u.Id == id && u.Role == UserRole.Lecturer)
            .Select(u => new LecturerDto(u.Id, u.Username, u.FullName, u.Email, u.Phone, u.IsActive, u.MustChangePassword,
                u.FacultyId, u.Faculty != null ? u.Faculty.Code : null, u.Faculty != null ? u.Faculty.Name : null,
                u.Lecturer!.LecturerCode, u.Lecturer.Department, u.Lecturer.AcademicTitle, u.CreatedAt))
            .SingleOrDefaultAsync(ct)
        ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy giảng viên.");

    public async Task<CreatedAccountResult<LecturerDto>> CreateLecturerAsync(CreateLecturerRequest r, CancellationToken ct = default)
    {
        EnsureAdmin();
        var username = ValidateUsername(r.Username);
        var code = r.LecturerCode.Trim();
        var email = NormalizeEmail(r.Email);
        var facultyId = await RequireFacultyAsync(r.FacultyId, ct);
        await EnsureUniqueAsync(username, email, null, ct);
        if (await db.Lecturers.AnyAsync(l => l.LecturerCode == code, ct))
            throw Duplicate("lecturerCode", "Mã giảng viên đã tồn tại.");

        var temp = PasswordGenerator.Generate();
        var user = NewUser(username, r, email, UserRole.Lecturer, temp);
        user.FacultyId = facultyId;
        user.Lecturer = new Lecturer
        {
            LecturerCode = code,
            Department = Clean(r.Department),
            AcademicTitle = Clean(r.AcademicTitle)
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return new CreatedAccountResult<LecturerDto>(await GetLecturerAsync(user.Id, ct), temp);
    }

    public async Task<LecturerDto> UpdateLecturerAsync(int id, UpdateLecturerRequest r, CancellationToken ct = default)
    {
        EnsureAdmin();
        var user = await db.Users.Include(u => u.Lecturer)
                       .SingleOrDefaultAsync(u => u.Id == id && u.Role == UserRole.Lecturer, ct)
                   ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy giảng viên.");
        var code = r.LecturerCode.Trim();
        var email = NormalizeEmail(r.Email);
        var facultyId = await RequireFacultyAsync(r.FacultyId, ct);
        await EnsureUniqueAsync(null, email, id, ct);
        if (await db.Lecturers.AnyAsync(l => l.LecturerCode == code && l.UserId != id, ct))
            throw Duplicate("lecturerCode", "Mã giảng viên đã tồn tại.");

        ApplyCommon(user, r, email);
        user.FacultyId = facultyId;
        user.Lecturer!.LecturerCode = code;
        user.Lecturer.Department = Clean(r.Department);
        user.Lecturer.AcademicTitle = Clean(r.AcademicTitle);
        await db.SaveChangesAsync(ct);
        return await GetLecturerAsync(id, ct);
    }

    // ---------- Sinh viên ----------
    public async Task<PagedResult<StudentDto>> ListStudentsAsync(AccountListQuery q, CancellationToken ct = default)
    {
        var query = db.Users.AsNoTracking().Where(u => u.Role == UserRole.Student);
        if (q.IsActive is { } active) query = query.Where(u => u.IsActive == active);
        if (q.ExcludeClassId is { } classId)
            query = query.Where(u => !db.ClassStudents.Any(cs => cs.ClassId == classId && cs.StudentId == u.Id && cs.RemovedAt == null));
        if (q.SafeKeyword is { } k)
            query = query.Where(u => u.Username.Contains(k) || u.FullName.Contains(k)
                                     || (u.Email != null && u.Email.Contains(k)) || u.Student!.StudentCode.Contains(k));

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(u => new StudentDto(u.Id, u.Username, u.FullName, u.Email, u.Phone, u.IsActive, u.MustChangePassword,
                u.FacultyId, u.Faculty != null ? u.Faculty.Code : null, u.Faculty != null ? u.Faculty.Name : null,
                u.Student!.StudentCode, u.Student.AdministrativeClass, u.Student.Major, u.Student.Cohort, u.CreatedAt))
            .ToListAsync(ct);
        return new PagedResult<StudentDto>(items, total, q.SafePage, q.SafePageSize);
    }

    public async Task<StudentDto> GetStudentAsync(int id, CancellationToken ct = default) =>
        await db.Users.AsNoTracking().Where(u => u.Id == id && u.Role == UserRole.Student)
            .Select(u => new StudentDto(u.Id, u.Username, u.FullName, u.Email, u.Phone, u.IsActive, u.MustChangePassword,
                u.FacultyId, u.Faculty != null ? u.Faculty.Code : null, u.Faculty != null ? u.Faculty.Name : null,
                u.Student!.StudentCode, u.Student.AdministrativeClass, u.Student.Major, u.Student.Cohort, u.CreatedAt))
            .SingleOrDefaultAsync(ct)
        ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy sinh viên.");

    public async Task<CreatedAccountResult<StudentDto>> CreateStudentAsync(CreateStudentRequest r, CancellationToken ct = default)
    {
        EnsureAdmin();
        var username = ValidateUsername(r.Username);
        var code = r.StudentCode.Trim();
        var email = NormalizeEmail(r.Email);
        var facultyId = await RequireFacultyAsync(r.FacultyId, ct);
        await EnsureUniqueAsync(username, email, null, ct);
        if (await db.Students.AnyAsync(s => s.StudentCode == code, ct))
            throw Duplicate("studentCode", "Mã sinh viên đã tồn tại.");

        var temp = PasswordGenerator.Generate();
        var user = NewUser(username, r, email, UserRole.Student, temp);
        user.FacultyId = facultyId;
        user.Student = new Student
        {
            StudentCode = code,
            AdministrativeClass = Clean(r.AdministrativeClass),
            Major = Clean(r.Major),
            Cohort = Clean(r.Cohort)
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return new CreatedAccountResult<StudentDto>(await GetStudentAsync(user.Id, ct), temp);
    }

    public async Task<StudentDto> UpdateStudentAsync(int id, UpdateStudentRequest r, CancellationToken ct = default)
    {
        EnsureAdmin();
        var user = await db.Users.Include(u => u.Student)
                       .SingleOrDefaultAsync(u => u.Id == id && u.Role == UserRole.Student, ct)
                   ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy sinh viên.");
        var code = r.StudentCode.Trim();
        var email = NormalizeEmail(r.Email);
        var facultyId = await RequireFacultyAsync(r.FacultyId, ct);
        await EnsureUniqueAsync(null, email, id, ct);
        if (await db.Students.AnyAsync(s => s.StudentCode == code && s.UserId != id, ct))
            throw Duplicate("studentCode", "Mã sinh viên đã tồn tại.");

        ApplyCommon(user, r, email);
        user.FacultyId = facultyId;
        user.Student!.StudentCode = code;
        user.Student.AdministrativeClass = Clean(r.AdministrativeClass);
        user.Student.Major = Clean(r.Major);
        user.Student.Cohort = Clean(r.Cohort);
        await db.SaveChangesAsync(ct);
        return await GetStudentAsync(id, ct);
    }

    // ---------- Khóa / đặt lại mật khẩu ----------
    public async Task SetActiveAsync(int userId, bool isActive, CancellationToken ct = default)
    {
        var user = await FindManagedUserAsync(userId, ct);
        if (user.IsActive == isActive) return;

        if (!isActive && user.Role == UserRole.Lecturer
                      && await db.TopicClasses.AnyAsync(c => c.MainLecturerId == userId && c.Status == ClassStatus.Open, ct))
            throw AppException.Conflict(ErrorCodes.InUse,
                "Không thể khóa giảng viên đang là giảng viên phụ trách chính của lớp đang mở. Hãy phân công giảng viên khác trước.");

        user.IsActive = isActive;
        if (!isActive) await RevokeSessionsAsync(userId, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(int userId, CancellationToken ct = default)
    {
        var user = await FindManagedUserAsync(userId, ct);
        var temp = PasswordGenerator.Generate();
        user.PasswordHash = hasher.Hash(temp);
        user.MustChangePassword = true;
        // Đổi PasswordChangedAt làm các access token cũ mất hiệu lực ngay (xem AuthService.IsSessionValidAsync).
        user.PasswordChangedAt = Now;
        await RevokeSessionsAsync(userId, ct);
        await db.SaveChangesAsync(ct);
        return new ResetPasswordResult(temp);
    }

    // ---------- Hỗ trợ ----------
    private async Task<User> FindManagedUserAsync(int id, CancellationToken ct) =>
        await db.Users.SingleOrDefaultAsync(u => u.Id == id && (u.Role == UserRole.Lecturer || u.Role == UserRole.Student), ct)
        ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy tài khoản.");

    private async Task RevokeSessionsAsync(int userId, CancellationToken ct)
    {
        var now = Now;
        var tokens = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in tokens) t.RevokedAt = now;
    }

    private User NewUser(string username, AccountRequestBase r, string? email, UserRole role, string tempPassword) => new()
    {
        Username = username,
        PasswordHash = hasher.Hash(tempPassword),
        FullName = r.FullName.Trim(),
        Email = email,
        Phone = Clean(r.Phone),
        Role = role,
        IsActive = true,
        MustChangePassword = true,
        PasswordChangedAt = Now
    };

    private static void ApplyCommon(User user, AccountRequestBase r, string? email)
    {
        user.FullName = r.FullName.Trim();
        user.Email = email;
        user.Phone = Clean(r.Phone);
    }

    private async Task EnsureUniqueAsync(string? username, string? email, int? exceptUserId, CancellationToken ct)
    {
        if (username is not null && await db.Users.AnyAsync(u => u.Username == username, ct))
            throw Duplicate("username", "Tên đăng nhập đã tồn tại.");
        if (email is not null && await db.Users.AnyAsync(u => u.Email == email && u.Id != exceptUserId, ct))
            throw Duplicate("email", "Email đã được sử dụng.");
    }

    private async Task<int> RequireFacultyAsync(int? facultyId, CancellationToken ct)
    {
        if (facultyId is null)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]> { ["facultyId"] = ["Vui lòng chọn khoa."] });
        if (!await db.Faculties.AnyAsync(f => f.Id == facultyId.Value, ct))
            throw AppException.BadRequest(ErrorCodes.InvalidReference, "Khoa không tồn tại.",
                new Dictionary<string, string[]> { ["facultyId"] = ["Khoa không tồn tại."] });
        return facultyId.Value;
    }

    private void EnsureAdmin()
    {
        if (!currentUser.IsAuthenticated)
            throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
        if (currentUser.Role != UserRole.Admin)
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Bạn không có quyền quản lý tài khoản.");
    }

    private static string ValidateUsername(string raw)
    {
        var username = raw.Trim();
        if (!UsernamePattern().IsMatch(username))
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]>
                {
                    ["username"] = ["Tên đăng nhập gồm 3–50 ký tự: chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang."]
                });
        return username;
    }

    private static AppException Duplicate(string field, string message) =>
        new(409, ErrorCodes.Duplicate, message, new Dictionary<string, string[]> { [field] = [message] });

    private static string? NormalizeEmail(string? email) => Clean(email)?.ToLowerInvariant();

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
