using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Common;

/// <summary>One source of truth for class visibility. Faculty never grants access by itself.</summary>
public interface IClassViewAccess
{
    Task<IQueryable<TopicClass>> VisibleClassesAsync(bool tracking = false, CancellationToken ct = default);
    Task RequireVisibleAsync(int classId, CancellationToken ct = default);
}

public sealed class ClassViewAccess(AppDbContext db, ICurrentUser currentUser) : IClassViewAccess
{
    public async Task<IQueryable<TopicClass>> VisibleClassesAsync(bool tracking = false, CancellationToken ct = default)
    {
        var userId = currentUser.UserId;
        var role = currentUser.Role;
        var active = await db.Users.AsNoTracking()
            .AnyAsync(u => u.Id == userId && u.Role == role && u.IsActive, ct);
        if (!active)
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Tài khoản không còn hoạt động.");

        IQueryable<TopicClass> query = tracking ? db.TopicClasses : db.TopicClasses.AsNoTracking();
        return role switch
        {
            UserRole.Admin => query,
            UserRole.Lecturer => query.Where(c => c.MainLecturerId == userId
                || c.LecturerGroups.Any(g => g.IsActive && g.Members.Any(m => m.LecturerId == userId))),
            UserRole.Student => query.Where(c => c.Students.Any(s => s.StudentId == userId && s.RemovedAt == null)),
            _ => query.Where(_ => false)
        };
    }

    public async Task RequireVisibleAsync(int classId, CancellationToken ct = default)
    {
        var query = await VisibleClassesAsync(ct: ct);
        if (!await query.AnyAsync(c => c.Id == classId, ct))
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy lớp chuyên đề hoặc bạn không được cấp quyền truy cập.");
    }
}
