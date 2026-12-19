using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Students;

public interface IStudentInvitationService
{
    Task<PagedResult<InvitationCandidateDto>> ListCandidatesAsync(int classId, InvitationCandidateQuery query, CancellationToken ct = default);
    Task<PagedResult<StudentInvitationDto>> ListOutgoingAsync(int classId, StudentInvitationListQuery query, CancellationToken ct = default);
    Task<StudentInvitationDto> CreateAsync(int classId, CreateStudentInvitationRequest request, CancellationToken ct = default);
    Task<StudentInvitationDto> CancelAsync(int classId, int invitationId, CancellationToken ct = default);
    Task<PagedResult<StudentInvitationDto>> ListReceivedAsync(StudentInvitationListQuery query, CancellationToken ct = default);
    Task<StudentInvitationDto> GetReceivedAsync(int invitationId, CancellationToken ct = default);
    Task<StudentInvitationDto> AcceptAsync(int invitationId, CancellationToken ct = default);
    Task<StudentInvitationDto> DeclineAsync(int invitationId, CancellationToken ct = default);
}

public sealed class StudentInvitationService(AppDbContext db, ICurrentUser user, TimeProvider clock) : IStudentInvitationService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<InvitationCandidateDto>> ListCandidatesAsync(int classId, InvitationCandidateQuery q, CancellationToken ct = default)
    {
        var scope = await RequireLeaderScopeAsync(classId, ct);
        EnsureCanAdd(scope);
        var candidates = db.ClassStudents.AsNoTracking().Where(cs => cs.ClassId == classId && cs.RemovedAt == null
            && cs.StudentId != user.UserId && cs.Student.User.IsActive && cs.Student.User.Role == UserRole.Student
            && !db.StudentGroupMembers.Any(m => m.ClassId == classId && m.StudentId == cs.StudentId && m.LeftAt == null)
            && !db.StudentGroupInvitations.Any(i => i.GroupId == scope.GroupId && i.InvitedStudentId == cs.StudentId
                && i.Status == InvitationStatus.Pending));
        if (q.SafeKeyword is { } keyword)
            candidates = candidates.Where(cs => cs.Student.StudentCode.Contains(keyword) || cs.Student.User.FullName.Contains(keyword));
        var total = await candidates.CountAsync(ct);
        var rows = await candidates.OrderBy(cs => cs.Student.User.FullName).ThenBy(cs => cs.StudentId)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(cs => new InvitationCandidateDto(cs.StudentId, cs.Student.StudentCode, cs.Student.User.FullName)).ToListAsync(ct);
        return new(rows, total, q.SafePage, q.SafePageSize);
    }

    public async Task<PagedResult<StudentInvitationDto>> ListOutgoingAsync(int classId, StudentInvitationListQuery q, CancellationToken ct = default)
    {
        var scope = await RequireLeaderScopeAsync(classId, ct);
        var query = db.StudentGroupInvitations.AsNoTracking().Where(i => i.GroupId == scope.GroupId && i.ClassId == classId);
        if (q.Status is { } status) query = query.Where(i => i.Status == status);
        return await PageAsync(query, q, ct);
    }

    public async Task<StudentInvitationDto> CreateAsync(int classId, CreateStudentInvitationRequest input, CancellationToken ct = default)
    {
        var seed = await RequireLeaderScopeAsync(classId, ct);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        await LockClassAsync(classId, ct);
        var topic = await LockTopicAsync(seed.TopicId, ct);
        var invited = await LockClassStudentAsync(classId, input.StudentId, ct);
        var group = await LockGroupAsync(seed.GroupId, ct);
        var assignment = await LockAssignmentAsync(seed.AssignmentId, ct);
        var scope = new Scope(group.Id, classId, assignment.Id, topic.Id, topic.MaxMember, group.Status,
            assignment.ProgressStatus, assignment.UnassignedAt, assignment.ReservationExpiresAt,
            (await db.TopicClasses.AsNoTracking().SingleAsync(c => c.Id == classId, ct)).Status,
            await db.TopicClasses.AsNoTracking().Where(c => c.Id == classId).Select(c => c.MaxGroupSize).SingleAsync(ct));
        EnsureLeader(group);
        EnsureCanAdd(scope);
        if (invited.RemovedAt is not null || !await db.Users.AsNoTracking().AnyAsync(u => u.Id == input.StudentId && u.Role == UserRole.Student && u.IsActive, ct))
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy sinh viên đủ điều kiện trong lớp.");
        await EnsureNoActiveGroupAsync(classId, input.StudentId, ct);
        await EnsureCapacityAsync(scope, ct);
        if (await db.StudentGroupInvitations.AnyAsync(i => i.GroupId == group.Id && i.InvitedStudentId == input.StudentId && i.Status == InvitationStatus.Pending, ct))
            throw AppException.Conflict(ErrorCodes.Duplicate, "Nhóm đã gửi lời mời đang chờ cho sinh viên này.");

        var invitation = new StudentGroupInvitation
        {
            GroupId = group.Id, ClassId = classId, InvitedStudentId = input.StudentId,
            InvitedById = user.UserId, Status = InvitationStatus.Pending
        };
        db.StudentGroupInvitations.Add(invitation);
        Notify(input.StudentId, "GROUP_INVITATION_RECEIVED", "Bạn nhận được lời mời vào nhóm",
            $"Bạn được mời tham gia nhóm \"{group.Name}\".");
        try { await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (DbErrorTranslator.Translate(ex)?.Code == ErrorCodes.Duplicate)
        { throw AppException.Conflict(ErrorCodes.Duplicate, "Lời mời đang chờ đã tồn tại hoặc dữ liệu vừa thay đổi."); }
        return await GetInvitationAsync(invitation.Id, ct);
    }

    public async Task<StudentInvitationDto> CancelAsync(int classId, int invitationId, CancellationToken ct = default)
    {
        var scope = await RequireLeaderScopeAsync(classId, ct);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        await LockClassAsync(classId, ct);
        var group = await LockGroupAsync(scope.GroupId, ct);
        EnsureLeader(group);
        var invitation = await LockInvitationAsync(invitationId, ct);
        if (invitation.GroupId != scope.GroupId || invitation.ClassId != classId) throw NotFound();
        EnsurePending(invitation);
        invitation.Status = InvitationStatus.Cancelled;
        invitation.RespondedAt = Now;
        Notify(invitation.InvitedStudentId, "GROUP_INVITATION_CANCELLED", "Lời mời vào nhóm đã được thu hồi", "Trưởng nhóm đã thu hồi lời mời đang chờ.");
        await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct);
        return await GetInvitationAsync(invitation.Id, ct);
    }

    public async Task<PagedResult<StudentInvitationDto>> ListReceivedAsync(StudentInvitationListQuery q, CancellationToken ct = default)
    {
        await EnsureActiveStudentAsync(ct);
        var query = db.StudentGroupInvitations.AsNoTracking().Where(i => i.InvitedStudentId == user.UserId);
        if (q.Status is { } status) query = query.Where(i => i.Status == status);
        return await PageAsync(query, q, ct);
    }

    public async Task<StudentInvitationDto> GetReceivedAsync(int invitationId, CancellationToken ct = default)
    {
        await EnsureActiveStudentAsync(ct);
        return await Project(db.StudentGroupInvitations.AsNoTracking().Where(i => i.Id == invitationId && i.InvitedStudentId == user.UserId))
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
    }

    public async Task<StudentInvitationDto> AcceptAsync(int invitationId, CancellationToken ct = default)
    {
        await EnsureActiveStudentAsync(ct);
        var seed = await db.StudentGroupInvitations.AsNoTracking().Where(i => i.Id == invitationId && i.InvitedStudentId == user.UserId)
            .Select(i => new { i.ClassId, i.GroupId, Assignment = i.Group.Assignments.Where(a => a.UnassignedAt == null).Select(a => new { a.Id, a.TopicId }).FirstOrDefault() })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        if (seed.Assignment is null) throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm không còn assignment hiệu lực.");

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = await LockClassAsync(seed.ClassId, ct);
        var topic = await LockTopicAsync(seed.Assignment.TopicId, ct);
        var classStudent = await LockClassStudentAsync(seed.ClassId, user.UserId, ct);
        var group = await LockGroupAsync(seed.GroupId, ct);
        var assignment = await LockAssignmentAsync(seed.Assignment.Id, ct);
        var invitation = await LockInvitationAsync(invitationId, ct);
        if (invitation.InvitedStudentId != user.UserId || invitation.GroupId != group.Id) throw NotFound();
        EnsurePending(invitation);
        if (classStudent.RemovedAt is not null) throw NotFound();
        if (await db.StudentGroupMembers.AnyAsync(m => m.ClassId == seed.ClassId && m.StudentId == user.UserId && m.LeftAt == null, ct))
            throw AppException.Conflict(ErrorCodes.AlreadyInGroup, "Bạn đã thuộc một nhóm sinh viên hiệu lực trong lớp này.");
        var scope = new Scope(group.Id, seed.ClassId, assignment.Id, topic.Id, topic.MaxMember, group.Status,
            assignment.ProgressStatus, assignment.UnassignedAt, assignment.ReservationExpiresAt, cls.Status, cls.MaxGroupSize);
        EnsureCanAdd(scope);
        await EnsureCapacityAsync(scope, ct);

        var now = Now;
        db.StudentGroupMembers.Add(new StudentGroupMember
        { GroupId = group.Id, ClassId = seed.ClassId, StudentId = user.UserId, JoinedAt = now });
        invitation.Status = InvitationStatus.Accepted;
        invitation.RespondedAt = now;
        var others = await db.StudentGroupInvitations.Where(i => i.Id != invitation.Id && i.ClassId == seed.ClassId
            && i.InvitedStudentId == user.UserId && i.Status == InvitationStatus.Pending).ToListAsync(ct);
        foreach (var other in others) { other.Status = InvitationStatus.Cancelled; other.RespondedAt = now; }
        Notify(group.LeaderStudentId, "GROUP_INVITATION_ACCEPTED", "Sinh viên đã tham gia nhóm",
            $"Sinh viên đã chấp nhận lời mời tham gia nhóm \"{group.Name}\".");
        Notify(user.UserId, "GROUP_JOINED", "Bạn đã tham gia nhóm", $"Bạn đã tham gia nhóm \"{group.Name}\".");
        try { await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (DbErrorTranslator.Translate(ex)?.Code == ErrorCodes.Duplicate)
        { throw AppException.Conflict(ErrorCodes.AlreadyInGroup, "Bạn đã thuộc một nhóm sinh viên hiệu lực trong lớp này."); }
        return await GetInvitationAsync(invitation.Id, ct);
    }

    public async Task<StudentInvitationDto> DeclineAsync(int invitationId, CancellationToken ct = default)
    {
        await EnsureActiveStudentAsync(ct);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var invitation = await LockInvitationAsync(invitationId, ct);
        if (invitation.InvitedStudentId != user.UserId) throw NotFound();
        EnsurePending(invitation);
        invitation.Status = InvitationStatus.Declined;
        invitation.RespondedAt = Now;
        Notify(invitation.InvitedById, "GROUP_INVITATION_DECLINED", "Sinh viên đã từ chối lời mời", "Sinh viên đã từ chối lời mời tham gia nhóm.");
        await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct);
        return await GetInvitationAsync(invitation.Id, ct);
    }

    private async Task<Scope> RequireLeaderScopeAsync(int classId, CancellationToken ct)
    {
        await EnsureActiveStudentAsync(ct);
        var scope = await db.StudentGroups.AsNoTracking().Where(g => g.ClassId == classId && g.LeaderStudentId == user.UserId
                && g.Status == StudentGroupStatus.Active && g.Members.Any(m => m.StudentId == user.UserId && m.LeftAt == null))
            .Select(g => g.Assignments.Where(a => a.UnassignedAt == null).Select(a => new Scope(g.Id, classId, a.Id, a.TopicId,
                a.Topic.MaxMember, g.Status, a.ProgressStatus, a.UnassignedAt, a.ReservationExpiresAt,
                g.Class.Status, g.Class.MaxGroupSize)).SingleOrDefault())
            .SingleOrDefaultAsync(ct);
        return scope ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm bạn đang lãnh đạo hoặc nhóm chưa có assignment hiệu lực.");
    }

    private void EnsureCanAdd(Scope s)
    {
        if (!ClassStatusRules.CanAddGroupMember(s.ClassStatus))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Lớp đang khóa hoặc đã đóng nên không thể thêm thành viên.");
        if (s.GroupStatus != StudentGroupStatus.Active || s.UnassignedAt is not null || s.Progress != ProgressStatus.NotStarted)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Chỉ có thể bổ sung thành viên khi nhóm active và assignment chưa bắt đầu.");
        if (s.ReservationExpiresAt is { } expiresAt && Now >= expiresAt)
            throw AppException.Conflict(ErrorCodes.ReservationExpired,
                "Thời hạn giữ chỗ đã hết. Vui lòng chờ hệ thống giải phóng chỗ.");
        if (s.TopicMax is null) throw AppException.Conflict(ErrorCodes.InvalidState, "Chủ đề chưa có giới hạn thành viên; cần hoàn thiện trước khi mời.");
    }

    private async Task EnsureCapacityAsync(Scope s, CancellationToken ct)
    {
        var count = await db.StudentGroupMembers.CountAsync(m => m.GroupId == s.GroupId && m.LeftAt == null, ct);
        if (count >= Math.Min(s.TopicMax!.Value, s.ClassMax))
            throw AppException.Conflict(ErrorCodes.GroupFull, "Nhóm đã đạt giới hạn thành viên.");
    }

    private async Task EnsureNoActiveGroupAsync(int classId, int studentId, CancellationToken ct)
    {
        if (await db.StudentGroupMembers.AnyAsync(m => m.ClassId == classId && m.StudentId == studentId && m.LeftAt == null, ct))
            throw AppException.Conflict(ErrorCodes.AlreadyInGroup, "Sinh viên đã thuộc một nhóm hiệu lực trong lớp này.");
    }

    private async Task EnsureActiveStudentAsync(CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == user.UserId && u.Role == UserRole.Student && u.IsActive, ct))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Tài khoản sinh viên không còn hoạt động.");
    }

    private void EnsureLeader(StudentGroup group)
    {
        if (group.LeaderStudentId != user.UserId) throw NotFound();
    }
    private static void EnsurePending(StudentGroupInvitation i)
    {
        if (i.Status != InvitationStatus.Pending) throw AppException.Conflict(ErrorCodes.InvalidState, "Lời mời đã được xử lý hoặc hủy.");
    }
    private static AppException NotFound() => AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lời mời hoặc bạn không có quyền truy cập.");
    private void Notify(int userId, string type, string title, string content) => db.Notifications.Add(new Notification
    { UserId = userId, Type = type, Title = title, Content = content, CreatedAt = Now });

    private async Task<PagedResult<StudentInvitationDto>> PageAsync(IQueryable<StudentGroupInvitation> query, StudentInvitationListQuery q, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var rows = await Project(query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id))
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize).ToListAsync(ct);
        return new(rows, total, q.SafePage, q.SafePageSize);
    }
    private Task<StudentInvitationDto> GetInvitationAsync(int id, CancellationToken ct) =>
        Project(db.StudentGroupInvitations.AsNoTracking().Where(i => i.Id == id)).SingleAsync(ct);
    private static IQueryable<StudentInvitationDto> Project(IQueryable<StudentGroupInvitation> query) => query.Select(i => new StudentInvitationDto(
        i.Id, i.ClassId, i.Group.Class.Name, i.GroupId, i.Group.Name,
        i.InvitedStudentId, i.InvitedClassStudent.Student.StudentCode, i.InvitedClassStudent.Student.User.FullName,
        i.InvitedById, i.InvitedBy.User.FullName, i.Status,
        i.Group.Assignments.Where(a => a.UnassignedAt == null).Select(a => a.TopicId).FirstOrDefault(),
        i.Group.Assignments.Where(a => a.UnassignedAt == null).Select(a => a.Topic.Code).FirstOrDefault(),
        i.Group.Assignments.Where(a => a.UnassignedAt == null).Select(a => a.Topic.Title).FirstOrDefault() ?? "Chủ đề không còn hiệu lực",
        i.CreatedAt, i.RespondedAt,
        i.Status == InvitationStatus.Pending && i.Group.Class.Status == ClassStatus.Open,
        i.Status == InvitationStatus.Pending,
        i.Status == InvitationStatus.Pending));

    private Task<TopicClass> LockClassAsync(int id, CancellationToken ct) => db.Database.IsRelational()
        ? db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={id} FOR UPDATE").SingleAsync(ct)
        : db.TopicClasses.SingleAsync(x => x.Id == id, ct);
    private Task<Topic> LockTopicAsync(int id, CancellationToken ct) => db.Database.IsRelational()
        ? db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id`={id} FOR UPDATE").SingleAsync(ct)
        : db.Topics.SingleAsync(x => x.Id == id, ct);
    private Task<ClassStudent> LockClassStudentAsync(int classId, int studentId, CancellationToken ct) => db.Database.IsRelational()
        ? db.ClassStudents.FromSqlInterpolated($"SELECT * FROM `class_students` WHERE `class_id`={classId} AND `student_id`={studentId} FOR UPDATE").SingleOrDefaultAsync(ct).ContinueWith(t => t.Result ?? throw NotFound(), ct)
        : db.ClassStudents.SingleOrDefaultAsync(x => x.ClassId == classId && x.StudentId == studentId, ct).ContinueWith(t => t.Result ?? throw NotFound(), ct);
    private Task<StudentGroup> LockGroupAsync(int id, CancellationToken ct) => db.Database.IsRelational()
        ? db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id`={id} FOR UPDATE").SingleAsync(ct)
        : db.StudentGroups.SingleAsync(x => x.Id == id, ct);
    private Task<TopicAssignment> LockAssignmentAsync(int id, CancellationToken ct) => db.Database.IsRelational()
        ? db.TopicAssignments.FromSqlInterpolated($"SELECT * FROM `topic_assignments` WHERE `id`={id} FOR UPDATE").SingleAsync(ct)
        : db.TopicAssignments.SingleAsync(x => x.Id == id, ct);
    private Task<StudentGroupInvitation> LockInvitationAsync(int id, CancellationToken ct) => db.Database.IsRelational()
        ? db.StudentGroupInvitations.FromSqlInterpolated($"SELECT * FROM `student_group_invitations` WHERE `id`={id} FOR UPDATE").SingleOrDefaultAsync(ct).ContinueWith(t => t.Result ?? throw NotFound(), ct)
        : db.StudentGroupInvitations.SingleOrDefaultAsync(x => x.Id == id, ct).ContinueWith(t => t.Result ?? throw NotFound(), ct);

    private sealed record Scope(int GroupId, int ClassId, int AssignmentId, int TopicId, int? TopicMax,
        StudentGroupStatus GroupStatus, ProgressStatus Progress, DateTime? UnassignedAt,
        DateTime? ReservationExpiresAt, ClassStatus ClassStatus, int ClassMax);
}
