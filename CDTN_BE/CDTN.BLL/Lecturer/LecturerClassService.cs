using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CDTN.BLL.Teaching;

public interface ILecturerClassService
{
    Task<PagedResult<LecturerClassDto>> ListClassesAsync(LecturerClassListQuery q, CancellationToken ct = default);
    Task<LecturerClassDto> GetClassAsync(int classId, CancellationToken ct = default);

    Task<IReadOnlyList<LecturerGroupDto>> ListGroupsAsync(int classId, CancellationToken ct = default);
    Task<LecturerGroupDto> CreateGroupAsync(int classId, CreateLecturerGroupRequest r, CancellationToken ct = default);
    Task<LecturerGroupDto> UpdateGroupAsync(int groupId, LecturerGroupRequest r, CancellationToken ct = default);
    Task<LecturerGroupDto> SetGroupActiveAsync(int groupId, bool isActive, CancellationToken ct = default);
    Task DeleteGroupAsync(int groupId, CancellationToken ct = default);

    Task<LecturerGroupDto> AddMemberAsync(int groupId, AddGroupMemberRequest r, CancellationToken ct = default);
    Task<LecturerGroupDto> SetMemberRoleAsync(int groupId, int lecturerId, LecturerGroupRole role, CancellationToken ct = default);
    Task<LecturerGroupDto> RemoveMemberAsync(int groupId, int lecturerId, CancellationToken ct = default);

    Task<IReadOnlyList<LecturerLookupDto>> LookupLecturersAsync(int classId, int? groupId, string? keyword, CancellationToken ct = default);
}

/// <summary>Lớp và nhóm giảng viên phụ trách (cấp 2). Không nhầm với nhóm sinh viên thực hiện chủ đề (cấp 4).</summary>
public sealed class LecturerClassService : ILecturerClassService
{
    private readonly AppDbContext db;
    private readonly ICurrentUser user;
    private readonly ILecturerAccess access;
    private readonly TimeProvider clock;
    private readonly IClassViewAccess classView;

    public LecturerClassService(AppDbContext db, ICurrentUser user, ILecturerAccess access, TimeProvider clock,
        IClassViewAccess classView)
    {
        this.db = db; this.user = user; this.access = access; this.clock = clock; this.classView = classView;
    }

    public LecturerClassService(AppDbContext db, ICurrentUser user, ILecturerAccess access, TimeProvider clock)
        : this(db, user, access, clock, new ClassViewAccess(db, user)) { }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Lớp của tôi ----------
    public async Task<PagedResult<LecturerClassDto>> ListClassesAsync(LecturerClassListQuery q, CancellationToken ct = default)
    {
        var me = user.UserId;
        var query = await classView.VisibleClassesAsync(ct: ct);
        if (q.Status is { } status) query = query.Where(c => c.Status == status);
        if (q.SafeKeyword is { } k)
            query = query.Where(c => c.Code.Contains(k) || c.Name.Contains(k) || c.Semester.Contains(k) || c.AcademicYear.Contains(k));

        var total = await query.CountAsync(ct);
        var page = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(c => new ClassRow(
                c.Id, c.Code, c.Name, c.Semester, c.AcademicYear, c.Description,
                c.FacultyId, c.Faculty == null ? null : c.Faculty.Code, c.Faculty == null ? null : c.Faculty.Name, c.Status,
                c.MainLecturer == null ? null : c.MainLecturer.User.FullName, c.MainLecturerId == me,
                c.RegistrationStart, c.RegistrationEnd, c.ReservationDurationHours, c.MinGroupSize, c.MaxGroupSize, c.AllowProposal, c.ApprovalPolicy,
                c.Students.Count(s => s.RemovedAt == null),
                c.LecturerGroups.Count(g => c.MainLecturerId == me || (g.IsActive && g.Members.Any(m => m.LecturerId == me))),
                db.Topics.Count(t => t.ClassId == c.Id && (c.MainLecturerId == me || (t.LecturerGroup.IsActive && t.LecturerGroup.Members.Any(m => m.LecturerId == me))))))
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
                c.Id, c.Code, c.Name, c.Semester, c.AcademicYear, c.Description,
                c.FacultyId, c.Faculty == null ? null : c.Faculty.Code, c.Faculty == null ? null : c.Faculty.Name, c.Status,
                c.MainLecturer == null ? null : c.MainLecturer.User.FullName, c.MainLecturerId == me,
                c.RegistrationStart, c.RegistrationEnd, c.ReservationDurationHours,
                c.MinGroupSize, c.MaxGroupSize, c.AllowProposal, c.ApprovalPolicy,
                c.Students.Count(s => s.RemovedAt == null),
                c.LecturerGroups.Count(g => c.MainLecturerId == me || (g.IsActive && g.Members.Any(m => m.LecturerId == me))),
                db.Topics.Count(t => t.ClassId == c.Id && (c.MainLecturerId == me || (t.LecturerGroup.IsActive && t.LecturerGroup.Members.Any(m => m.LecturerId == me))))))
            .SingleAsync(ct);
        var mine = await MyGroupsAsync(me, [classId], ct);
        return row.ToDto(mine.GetValueOrDefault(classId) ?? []);
    }

    private async Task<Dictionary<int, List<MyGroupDto>>> MyGroupsAsync(int me, List<int> classIds, CancellationToken ct)
    {
        var rows = await db.LecturerGroupMembers.AsNoTracking()
            .Where(m => m.LecturerId == me && m.Group.IsActive && classIds.Contains(m.Group.ClassId))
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
            .Where(g => g.ClassId == classId && (acc.IsMain || (g.IsActive && g.Members.Any(m => m.LecturerId == me))))
            .OrderBy(g => g.Name)
            .Select(g => new GroupRow(g.Id, g.ClassId, g.Name, g.Description, g.IsActive, g.Topics.Count()))
            .ToListAsync(ct);
        return await ToDtosAsync(groups, me, ct);
    }

    public async Task<LecturerGroupDto> CreateGroupAsync(int classId, CreateLecturerGroupRequest r, CancellationToken ct = default)
    {
        var acc = await access.ForClassAsync(classId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("tạo nhóm giảng viên");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockClassForManagementAsync(classId, ct);
        await EnsureActiveLecturerAsync(r.LeaderLecturerId, "leaderLecturerId", ct);
        var name = r.Name.Trim();
        await EnsureNameFreeAsync(classId, name, null, ct);
        var group = new LecturerGroup
        {
            ClassId = classId, Name = name, Description = Clean(r.Description), IsActive = true, CreatedById = user.UserId
        };
        db.LecturerGroups.Add(group);
        await db.SaveChangesAsync(ct);
        db.LecturerGroupMembers.Add(new LecturerGroupMember
        {
            GroupId = group.Id, LecturerId = r.LeaderLecturerId, Role = LecturerGroupRole.Leader,
            AssignedById = user.UserId, AssignedAt = Now
        });
        Notify(r.LeaderLecturerId, "LECTURER_GROUP_ADDED", "Bạn được phân công trưởng nhóm giảng viên",
            $"Bạn là trưởng nhóm \"{name}\" của lớp {acc.ClassName}.");
        AddAudit("LECTURER_GROUP_CREATED", "LecturerGroup", group.Id,
            new { group.ClassId, group.Name, LeaderLecturerId = r.LeaderLecturerId });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetGroupAsync(group.Id, ct);
    }

    public async Task<LecturerGroupDto> UpdateGroupAsync(int groupId, LecturerGroupRequest r, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("chỉnh sửa nhóm giảng viên");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var group = await LockGroupForUpdateAsync(groupId, ct);
        var name = r.Name.Trim();
        await EnsureNameFreeAsync(group.ClassId, name, groupId, ct);
        var description = Clean(r.Description);
        if (group.Name == name && group.Description == description)
            return await GetGroupAsync(groupId, ct);
        var previousName = group.Name;
        group.Name = name;
        group.Description = description;
        AddAudit("LECTURER_GROUP_UPDATED", "LecturerGroup", groupId,
            new { group.ClassId, PreviousName = previousName, Name = name });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<LecturerGroupDto> SetGroupActiveAsync(int groupId, bool isActive, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("thay đổi trạng thái nhóm giảng viên");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var group = await LockGroupForUpdateAsync(groupId, ct);
        if (group.IsActive == isActive) return await GetGroupAsync(groupId, ct);
        if (isActive && await db.LecturerGroupMembers.CountAsync(
                m => m.GroupId == groupId && m.Role == LecturerGroupRole.Leader, ct) != 1)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Nhóm phải có đúng một trưởng nhóm trước khi được kích hoạt.");
        group.IsActive = isActive;
        AddAudit(isActive ? "LECTURER_GROUP_ACTIVATED" : "LECTURER_GROUP_DEACTIVATED",
            "LecturerGroup", groupId, new { group.ClassId });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task DeleteGroupAsync(int groupId, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("xóa nhóm giảng viên");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var group = await LockGroupForUpdateAsync(groupId, ct);
        // Nhóm đã có dữ liệu nghiệp vụ hoặc lịch sử phân công thì giữ lại; chỉ được tắt.
        if (await db.Topics.AnyAsync(t => t.LecturerGroupId == groupId, ct)
            || await db.TopicRequests.AnyAsync(r => r.LecturerGroupId == groupId, ct)
            || await db.LecturerGroupMembers.AnyAsync(m => m.GroupId == groupId, ct))
            throw AppException.Conflict(ErrorCodes.InUse,
                "Nhóm đã có dữ liệu hoặc lịch sử phân công nên không thể xóa. Bạn có thể tắt nhóm thay vì xóa.");
        AddAudit("LECTURER_GROUP_DELETED", "LecturerGroup", groupId,
            new { group.ClassId, group.Name });
        db.LecturerGroups.Remove(group);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    // ---------- Thành viên nhóm ----------
    public async Task<LecturerGroupDto> AddMemberAsync(int groupId, AddGroupMemberRequest r, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("thêm thành viên nhóm");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockGroupForUpdateAsync(groupId, ct);
        await EnsureActiveLecturerAsync(r.LecturerId, "lecturerId", ct);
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
        if (r.Role == LecturerGroupRole.Leader) await PromoteToLeaderLockedAsync(groupId, member, ct);
        AddAudit("LECTURER_GROUP_MEMBER_ADDED", "LecturerGroup", groupId,
            new { LecturerId = r.LecturerId, Role = r.Role });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<LecturerGroupDto> SetMemberRoleAsync(int groupId, int lecturerId, LecturerGroupRole role, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("đổi vai trò thành viên nhóm");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var group = await LockGroupForUpdateAsync(groupId, ct);
        var member = await db.LecturerGroupMembers.SingleOrDefaultAsync(m => m.GroupId == groupId && m.LecturerId == lecturerId, ct)
                     ?? throw AppException.NotFound(ErrorCodes.NotFound, "Giảng viên không thuộc nhóm này.");
        if (member.Role == role) return await GetGroupAsync(groupId, ct);

        if (role == LecturerGroupRole.Leader)
        {
            await EnsureActiveLecturerAsync(lecturerId, "lecturerId", ct);
            await PromoteToLeaderLockedAsync(groupId, member, ct);
        }
        else
        {
            if (group.IsActive && member.Role == LecturerGroupRole.Leader)
                throw AppException.Conflict(ErrorCodes.InvalidState,
                    "Không thể hạ trưởng nhóm khi nhóm đang hoạt động. Hãy chuyển quyền trưởng nhóm trước.");
            member.Role = LecturerGroupRole.Support;
        }
        AddAudit("LECTURER_GROUP_LEADER_CHANGED", "LecturerGroup", groupId,
            new { LecturerId = lecturerId, Role = role });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<LecturerGroupDto> RemoveMemberAsync(int groupId, int lecturerId, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireManageGroups();
        acc.RequireNotClosed("gỡ thành viên nhóm");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var group = await LockGroupForUpdateAsync(groupId, ct);
        var member = await db.LecturerGroupMembers.SingleOrDefaultAsync(m => m.GroupId == groupId && m.LecturerId == lecturerId, ct)
                      ?? throw AppException.NotFound(ErrorCodes.NotFound, "Giảng viên không thuộc nhóm này.");
        if (group.IsActive && member.Role == LecturerGroupRole.Leader)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Không thể gỡ trưởng nhóm khi nhóm đang hoạt động. Hãy chuyển quyền trưởng nhóm trước.");
        var groupName = await db.LecturerGroups.Where(g => g.Id == groupId).Select(g => g.Name).SingleAsync(ct);
        db.LecturerGroupMembers.Remove(member);
        Notify(lecturerId, "LECTURER_GROUP_REMOVED", "Bạn đã được gỡ khỏi nhóm giảng viên",
            $"Bạn không còn thuộc nhóm \"{groupName}\" của lớp {acc.ClassName}.");
        AddAudit("LECTURER_GROUP_MEMBER_REMOVED", "LecturerGroup", groupId,
            new { LecturerId = lecturerId, PreviousRole = member.Role });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetGroupAsync(groupId, ct);
    }

    public async Task<IReadOnlyList<LecturerLookupDto>> LookupLecturersAsync(int classId, int? groupId, string? keyword, CancellationToken ct = default)
    {
        var acc = await access.ForClassAsync(classId, ct);
        acc.RequireManageGroups();

        if (groupId is { } requestedGroupId && !await db.LecturerGroups.AnyAsync(
                g => g.Id == requestedGroupId && g.ClassId == classId, ct))
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy nhóm giảng viên trong lớp này.");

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
    /// <summary>Caller đã khóa lớp rồi nhóm và đang ở trong transaction.</summary>
    private async Task PromoteToLeaderLockedAsync(int groupId, LecturerGroupMember target, CancellationToken ct)
    {
        var current = await db.LecturerGroupMembers
            .Where(m => m.GroupId == groupId && m.Role == LecturerGroupRole.Leader && m.LecturerId != target.LecturerId)
            .ToListAsync(ct);
        foreach (var c in current) c.Role = LecturerGroupRole.Support;
        // MySQL kiểm tra unique leader_key theo từng câu UPDATE, nên giải phóng Leader cũ trước.
        // Transaction giữ thay đổi này vô hình với request khác cho tới khi Leader mới đã được gán.
        await db.SaveChangesAsync(ct);
        target.Role = LecturerGroupRole.Leader;
    }

    private async Task EnsureActiveLecturerAsync(int lecturerId, string field, CancellationToken ct)
    {
        User? account;
        if (db.Database.IsRelational())
            account = await db.Users.FromSqlInterpolated(
                $"SELECT * FROM `users` WHERE `id` = {lecturerId} FOR UPDATE").SingleOrDefaultAsync(ct);
        else
            account = await db.Users.SingleOrDefaultAsync(u => u.Id == lecturerId, ct);
        var valid = account is { Role: UserRole.Lecturer, IsActive: true }
            && await db.Lecturers.AnyAsync(l => l.UserId == lecturerId, ct);
        if (!valid)
            throw AppException.BadRequest(ErrorCodes.InvalidReference,
                "Giảng viên không tồn tại hoặc tài khoản đã bị khóa.",
                new Dictionary<string, string[]> { [field] = ["Giảng viên không hợp lệ."] });
    }

    private async Task<TopicClass> LockClassForManagementAsync(int classId, CancellationToken ct)
    {
        var cls = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated(
                $"SELECT * FROM `topic_classes` WHERE `id` = {classId} FOR UPDATE").SingleOrDefaultAsync(ct)
            : await db.TopicClasses.SingleOrDefaultAsync(c => c.Id == classId, ct);
        if (cls is null)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề.");
        var actorActive = await db.Users.AnyAsync(u => u.Id == user.UserId
            && u.Role == UserRole.Lecturer && u.IsActive, ct);
        if (!actorActive || cls.MainLecturerId != user.UserId)
            throw AppException.Forbidden(ErrorCodes.Forbidden,
                "Chỉ giảng viên phụ trách chính đang hoạt động mới được quản lý nhóm giảng viên.");
        return cls;
    }

    private async Task<LecturerGroup> LockGroupForUpdateAsync(int groupId, CancellationToken ct)
    {
        var classId = await db.LecturerGroups.AsNoTracking().Where(g => g.Id == groupId)
            .Select(g => (int?)g.ClassId).SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm giảng viên.");
        await LockClassForManagementAsync(classId, ct);
        return db.Database.IsRelational()
            ? await db.LecturerGroups.FromSqlInterpolated(
                $"SELECT * FROM `lecturer_groups` WHERE `id` = {groupId} FOR UPDATE").SingleAsync(ct)
            : await db.LecturerGroups.SingleAsync(g => g.Id == groupId, ct);
    }

    private void AddAudit(string action, string entityType, int entityId, object details) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId.ToString(),
            Details = JsonSerializer.Serialize(details),
            CreatedAt = Now
        });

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

        var classAccess = new Dictionary<int, ClassAccess>();
        foreach (var classId in groups.Select(g => g.ClassId).Distinct())
            classAccess[classId] = await access.ForClassAsync(classId, ct);

        return groups.Select(g =>
        {
            var list = byGroup.GetValueOrDefault(g.Id) ?? [];
            return new LecturerGroupDto(g.Id, g.ClassId, g.Name, g.Description, g.IsActive, g.TopicCount, list)
            {
                MyRole = list.FirstOrDefault(m => m.LecturerId == me)?.Role,
                CanEditTopics = !classAccess[g.ClassId].IsClosed && classAccess[g.ClassId].CanEditTopics(g.Id)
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
        int Id, string Code, string Name, string Semester, string AcademicYear, string? Description,
        int? FacultyId, string? FacultyCode, string? FacultyName, ClassStatus Status,
        string? MainLecturerName, bool IsMain, DateTime? RegistrationStart, DateTime? RegistrationEnd,
        int? ReservationDurationHours,
        int MinGroupSize, int MaxGroupSize, bool AllowProposal, ApprovalPolicy Policy,
        int StudentCount, int GroupCount, int TopicCount)
    {
        public LecturerClassDto ToDto(IReadOnlyList<MyGroupDto> mine) => new(
            Id, Code, Name, Semester, AcademicYear, Description, FacultyId, FacultyCode, FacultyName, Status, MainLecturerName, IsMain,
            ClassAccess.CanManageGroupsFor(IsMain, Status),
            RegistrationStart, RegistrationEnd, ReservationDurationHours, MinGroupSize, MaxGroupSize, AllowProposal, Policy,
            StudentCount, GroupCount, TopicCount, mine);
    }
}
