using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Teaching;

public interface ILecturerClassService
{
    Task<PagedResult<LecturerClassDto>> ListClassesAsync(LecturerClassListQuery q, CancellationToken ct = default);
    Task<LecturerClassDto> GetClassAsync(int classId, CancellationToken ct = default);

    Task<IReadOnlyList<LecturerGroupDto>> ListGroupsAsync(int classId, CancellationToken ct = default);
    Task<LecturerGroupDto> CreateGroupAsync(int classId, LecturerGroupRequest r, CancellationToken ct = default);
    Task<LecturerGroupDto> UpdateGroupAsync(int groupId, LecturerGroupRequest r, CancellationToken ct = default);
    Task<LecturerGroupDto> SetGroupActiveAsync(int groupId, bool isActive, CancellationToken ct = default);
    Task DeleteGroupAsync(int groupId, CancellationToken ct = default);

    Task<LecturerGroupDto> AddMemberAsync(int groupId, AddGroupMemberRequest r, CancellationToken ct = default);
    Task<LecturerGroupDto> SetMemberRoleAsync(int groupId, int lecturerId, LecturerGroupRole role, CancellationToken ct = default);
    Task<LecturerGroupDto> RemoveMemberAsync(int groupId, int lecturerId, CancellationToken ct = default);

    Task<IReadOnlyList<LecturerLookupDto>> LookupLecturersAsync(int classId, int? groupId, string? keyword, CancellationToken ct = default);
}

/// <summary>Lớp và nhóm giảng viên phụ trách (cấp 2). Không nhầm với nhóm sinh viên thực hiện chủ đề (cấp 4).</summary>
public sealed class LecturerClassService(AppDbContext db, ICurrentUser user, ILecturerAccess access, TimeProvider clock)
    : ILecturerClassService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Lớp của tôi ----------
    public async Task<PagedResult<LecturerClassDto>> ListClassesAsync(LecturerClassListQuery q, CancellationToken ct = default)
    {
        var me = user.UserId;
        var query = db.TopicClasses.AsNoTracking()
            .Where(c => c.MainLecturerId == me || c.LecturerGroups.Any(g => g.Members.Any(m => m.LecturerId == me)));
        if (q.Status is { } status) query = query.Where(c => c.Status == status);
        if (q.SafeKeyword is { } k)
            query = query.Where(c => c.Code.Contains(k) || c.Name.Contains(k) || c.Semester.Contains(k) || c.AcademicYear.Contains(k));

        var total = await query.CountAsync(ct);
        var page = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(c => new ClassRow(
                c.Id, c.Code, c.Name, c.Semester, c.AcademicYear, c.Description, c.Status,
                c.MainLecturer == null ? null : c.MainLecturer.User.FullName, c.MainLecturerId == me,
                c.RegistrationStart, c.RegistrationEnd, c.MinGroupSize, c.MaxGroupSize, c.AllowProposal, c.ApprovalPolicy,
                c.Students.Count(s => s.RemovedAt == null),
                c.LecturerGroups.Count(g => c.MainLecturerId == me || g.Members.Any(m => m.LecturerId == me)),
                db.Topics.Count(t => t.ClassId == c.Id && (c.MainLecturerId == me || t.LecturerGroup.Members.Any(m => m.LecturerId == me)))))
            .ToListAsync(ct);

        var ids = page.Select(c => c.Id).ToList();
        var mine = await MyGroupsAsync(me, ids, ct);
        var items = page.Select(c => c.ToDto(mine.GetValueOrDefault(c.Id) ?? [])).ToList();
        return new PagedResult<LecturerClassDto>(items, total, q.SafePage, q.SafePageSize);
    }

    public async Task<LecturerClassDto> GetClassAsync(int classId, CancellationToken ct = default)
    {
        var me = user.UserId;
        await access.ForClassAsync(classId, ct);
        var row = await db.TopicClasses.AsNoTracking().Where(c => c.Id == classId)
            .Select(c => new ClassRow(
                c.Id, c.Code, c.Name, c.Semester, c.AcademicYear, c.Description, c.Status,
                c.MainLecturer == null ? null : c.MainLecturer.User.FullName, c.MainLecturerId == me,
                c.RegistrationStart, c.RegistrationEnd, c.MinGroupSize, c.MaxGroupSize, c.AllowProposal, c.ApprovalPolicy,
                c.Students.Count(s => s.RemovedAt == null),
                c.LecturerGroups.Count(g => c.MainLecturerId == me || g.Members.Any(m => m.LecturerId == me)),
                db.Topics.Count(t => t.ClassId == c.Id && (c.MainLecturerId == me || t.LecturerGroup.Members.Any(m => m.LecturerId == me)))))
            .SingleAsync(ct);
        var mine = await MyGroupsAsync(me, [classId], ct);
        return row.ToDto(mine.GetValueOrDefault(classId) ?? []);
    }

    private async Task<Dictionary<int, List<MyGroupDto>>> MyGroupsAsync(int me, List<int> classIds, CancellationToken ct)
    {
        var rows = await db.LecturerGroupMembers.AsNoTracking()
            .Where(m => m.LecturerId == me && classIds.Contains(m.Group.ClassId))
            .OrderBy(m => m.Group.Name)
            .Select(m => new { m.Group.ClassId, m.GroupId, m.Group.Name, m.Role })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.ClassId)
            .ToDictionary(g => g.Key, g => g.Select(r => new MyGroupDto(r.GroupId, r.Name, r.Role)).ToList());
    }

    // ---------- Nhóm giảng viên ----------
    public async Task<IReadOnlyList<LecturerGroupDto>> ListGroupsAsync(int classId, CancellationToken ct = default)
    {
        var me = user.UserId;
        var acc = await access.ForClassAsync(classId, ct);
        var groups = await db.LecturerGroups.AsNoTracking()
            .Where(g => g.ClassId == classId && (acc.IsMain || g.Members.Any(m => m.LecturerId == me)))
            .OrderBy(g => g.Name)
            .Select(g => new GroupRow(g.Id, g.ClassId, g.Name, g.Description, g.IsActive, g.Topics.Count()))
            .ToListAsync(ct);
        return await ToDtosAsync(groups, me, ct);
    }

    public async Task<LecturerGroupDto> CreateGroupAsync(int classId, LecturerGroupRequest r, CancellationToken ct = default)
    {
        var acc = await access.ForClassAsync(classId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("tạo nhóm giảng viên");

        var name = r.Name.Trim();
        await EnsureNameFreeAsync(classId, name, null, ct);
        var group = new LecturerGroup
        {
            ClassId = classId, Name = name, Description = Clean(r.Description), IsActive = true, CreatedById = user.UserId
        };
        db.LecturerGroups.Add(group);
        await db.SaveChangesAsync(ct);
        return await GetGroupAsync(group.Id, ct);
    }

    public async Task<LecturerGroupDto> UpdateGroupAsync(int groupId, LecturerGroupRequest r, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("chỉnh sửa nhóm giảng viên");

        var group = await db.LecturerGroups.SingleAsync(g => g.Id == groupId, ct);
        var name = r.Name.Trim();
        await EnsureNameFreeAsync(group.ClassId, name, groupId, ct);
        group.Name = name;
        group.Description = Clean(r.Description);
        await db.SaveChangesAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<LecturerGroupDto> SetGroupActiveAsync(int groupId, bool isActive, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("thay đổi trạng thái nhóm giảng viên");

        var group = await db.LecturerGroups.SingleAsync(g => g.Id == groupId, ct);
        group.IsActive = isActive;
        await db.SaveChangesAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task DeleteGroupAsync(int groupId, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("xóa nhóm giảng viên");

        // Nhóm đã có chủ đề hoặc yêu cầu thì giữ lại để không mất lịch sử; chỉ được tắt.
        if (await db.Topics.AnyAsync(t => t.LecturerGroupId == groupId, ct)
            || await db.TopicRequests.AnyAsync(r => r.LecturerGroupId == groupId, ct))
            throw AppException.Conflict(ErrorCodes.InUse, "Nhóm đã có chủ đề hoặc yêu cầu nên không thể xóa. Bạn có thể tắt nhóm thay vì xóa.");

        var group = await db.LecturerGroups.Include(g => g.Members).SingleAsync(g => g.Id == groupId, ct);
        db.LecturerGroupMembers.RemoveRange(group.Members);
        db.LecturerGroups.Remove(group);
        await db.SaveChangesAsync(ct);
    }

    // ---------- Thành viên nhóm ----------
    public async Task<LecturerGroupDto> AddMemberAsync(int groupId, AddGroupMemberRequest r, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("thêm thành viên nhóm");

        var ok = await db.Users.AnyAsync(u => u.Id == r.LecturerId && u.Role == UserRole.Lecturer && u.IsActive, ct);
        if (!ok)
            throw AppException.BadRequest(ErrorCodes.InvalidReference, "Giảng viên không tồn tại hoặc tài khoản đã bị khóa.",
                new Dictionary<string, string[]> { ["lecturerId"] = ["Giảng viên không hợp lệ."] });
        if (await db.LecturerGroupMembers.AnyAsync(m => m.GroupId == groupId && m.LecturerId == r.LecturerId, ct))
            throw new AppException(409, ErrorCodes.Duplicate, "Giảng viên đã thuộc nhóm này.",
                new Dictionary<string, string[]> { ["lecturerId"] = ["Giảng viên đã thuộc nhóm này."] });

        var member = new LecturerGroupMember
        {
            GroupId = groupId, LecturerId = r.LecturerId, Role = LecturerGroupRole.Support,
            AssignedById = user.UserId, AssignedAt = Now
        };
        db.LecturerGroupMembers.Add(member);
        var groupName = await db.LecturerGroups.Where(g => g.Id == groupId).Select(g => g.Name).SingleAsync(ct);
        Notify(r.LecturerId, "LECTURER_GROUP_ADDED", "Bạn được thêm vào nhóm giảng viên",
            $"Bạn được thêm vào nhóm \"{groupName}\" của lớp {acc.ClassName}.");
        await db.SaveChangesAsync(ct);

        if (r.Role == LecturerGroupRole.Leader) await PromoteToLeaderAsync(groupId, member, ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<LecturerGroupDto> SetMemberRoleAsync(int groupId, int lecturerId, LecturerGroupRole role, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("đổi vai trò thành viên nhóm");

        var member = await db.LecturerGroupMembers.SingleOrDefaultAsync(m => m.GroupId == groupId && m.LecturerId == lecturerId, ct)
                     ?? throw AppException.NotFound(ErrorCodes.NotFound, "Giảng viên không thuộc nhóm này.");
        if (member.Role == role) return await GetGroupAsync(groupId, ct);

        if (role == LecturerGroupRole.Leader) await PromoteToLeaderAsync(groupId, member, ct);
        else
        {
            member.Role = LecturerGroupRole.Support;
            await db.SaveChangesAsync(ct);
        }
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<LecturerGroupDto> RemoveMemberAsync(int groupId, int lecturerId, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("gỡ thành viên nhóm");

        var member = await db.LecturerGroupMembers.SingleOrDefaultAsync(m => m.GroupId == groupId && m.LecturerId == lecturerId, ct)
                     ?? throw AppException.NotFound(ErrorCodes.NotFound, "Giảng viên không thuộc nhóm này.");
        var groupName = await db.LecturerGroups.Where(g => g.Id == groupId).Select(g => g.Name).SingleAsync(ct);
        db.LecturerGroupMembers.Remove(member);
        Notify(lecturerId, "LECTURER_GROUP_REMOVED", "Bạn đã được gỡ khỏi nhóm giảng viên",
            $"Bạn không còn thuộc nhóm \"{groupName}\" của lớp {acc.ClassName}.");
        await db.SaveChangesAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<IReadOnlyList<LecturerLookupDto>> LookupLecturersAsync(int classId, int? groupId, string? keyword, CancellationToken ct = default)
    {
        var acc = await access.ForClassAsync(classId, ct);
        acc.RequireManageGroups();

        var query = db.Lecturers.AsNoTracking().Where(l => l.User.IsActive);
        if (groupId is { } gid) query = query.Where(l => !db.LecturerGroupMembers.Any(m => m.GroupId == gid && m.LecturerId == l.UserId));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(l => l.User.FullName.Contains(k) || l.LecturerCode.Contains(k) || l.User.Username.Contains(k));
        }
        return await query.OrderBy(l => l.User.FullName).ThenBy(l => l.UserId).Take(20)
            .Select(l => new LecturerLookupDto(l.UserId, l.User.FullName, l.LecturerCode, l.Department))
            .ToListAsync(ct);
    }

    // ---------- Hỗ trợ ----------
    /// <summary>Mỗi nhóm chỉ có một trưởng nhóm (unique trên cột sinh leader_key): hạ trưởng nhóm cũ trước rồi mới nâng người mới.</summary>
    private async Task PromoteToLeaderAsync(int groupId, LecturerGroupMember target, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var current = await db.LecturerGroupMembers
            .Where(m => m.GroupId == groupId && m.Role == LecturerGroupRole.Leader && m.LecturerId != target.LecturerId)
            .ToListAsync(ct);
        foreach (var c in current) c.Role = LecturerGroupRole.Support;
        await db.SaveChangesAsync(ct);

        target.Role = LecturerGroupRole.Leader;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<LecturerGroupDto> GetGroupAsync(int groupId, CancellationToken ct)
    {
        var row = await db.LecturerGroups.AsNoTracking().Where(g => g.Id == groupId)
            .Select(g => new GroupRow(g.Id, g.ClassId, g.Name, g.Description, g.IsActive, g.Topics.Count()))
            .SingleAsync(ct);
        return (await ToDtosAsync([row], user.UserId, ct))[0];
    }

    private async Task<List<LecturerGroupDto>> ToDtosAsync(List<GroupRow> groups, int me, CancellationToken ct)
    {
        var ids = groups.Select(g => g.Id).ToList();
        var members = await db.LecturerGroupMembers.AsNoTracking()
            .Where(m => ids.Contains(m.GroupId))
            .OrderBy(m => m.Role).ThenBy(m => m.Lecturer.User.FullName)
            .Select(m => new { m.GroupId, Dto = new GroupMemberDto(m.LecturerId, m.Lecturer.User.FullName, m.Lecturer.LecturerCode, m.Lecturer.Department, m.Role) })
            .ToListAsync(ct);
        var byGroup = members.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.Select(x => x.Dto).ToList());

        return groups.Select(g =>
        {
            var list = byGroup.GetValueOrDefault(g.Id) ?? [];
            return new LecturerGroupDto(g.Id, g.ClassId, g.Name, g.Description, g.IsActive, g.TopicCount, list)
            {
                MyRole = list.FirstOrDefault(m => m.LecturerId == me)?.Role
            };
        }).ToList();
    }

    private async Task EnsureNameFreeAsync(int classId, string name, int? exceptGroupId, CancellationToken ct)
    {
        // So sánh theo collation của cột (không phân biệt hoa thường, phân biệt dấu) giống ràng buộc unique.
        if (await db.LecturerGroups.AnyAsync(g => g.ClassId == classId && g.Name == name && g.Id != exceptGroupId, ct))
            throw new AppException(409, ErrorCodes.Duplicate, "Tên nhóm đã tồn tại trong lớp này.",
                new Dictionary<string, string[]> { ["name"] = ["Tên nhóm đã tồn tại trong lớp này."] });
    }

    private void Notify(int userId, string type, string title, string content) =>
        db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Content = content, CreatedAt = Now });

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed record GroupRow(int Id, int ClassId, string Name, string? Description, bool IsActive, int TopicCount);

    private sealed record ClassRow(
        int Id, string Code, string Name, string Semester, string AcademicYear, string? Description, ClassStatus Status,
        string? MainLecturerName, bool IsMain, DateTime? RegistrationStart, DateTime? RegistrationEnd,
        int MinGroupSize, int MaxGroupSize, bool AllowProposal, ApprovalPolicy Policy,
        int StudentCount, int GroupCount, int TopicCount)
    {
        public LecturerClassDto ToDto(IReadOnlyList<MyGroupDto> mine) => new(
            Id, Code, Name, Semester, AcademicYear, Description, Status, MainLecturerName, IsMain,
            RegistrationStart, RegistrationEnd, MinGroupSize, MaxGroupSize, AllowProposal, Policy,
            StudentCount, GroupCount, TopicCount, mine);
    }
}
