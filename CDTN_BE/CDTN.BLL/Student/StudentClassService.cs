using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using CDTN.BLL.Teaching;
using System.Text.Json;

namespace CDTN.BLL.Students;

public interface IStudentClassService
{
    Task<PagedResult<StudentClassDto>> ListAsync(StudentClassListQuery query, CancellationToken ct = default);
    Task<StudentClassDto> GetAsync(int classId, CancellationToken ct = default);
    Task<PagedResult<StudentLecturerGroupDto>> ListLecturerGroupsAsync(int classId, StudentLecturerGroupListQuery query, CancellationToken ct = default);
    Task<PagedResult<StudentTopicDto>> ListTopicsAsync(int classId, int groupId, StudentTopicListQuery query, CancellationToken ct = default);
    Task<StudentTopicDto> GetTopicAsync(int classId, int groupId, int topicId, CancellationToken ct = default);
    Task<StudentCurrentGroupDto?> GetCurrentGroupAsync(int classId, CancellationToken ct = default);
    Task<StartAssignmentResult> StartCurrentGroupAsync(int classId, CancellationToken ct = default);
    Task<LeaveStudentGroupResult> LeaveCurrentGroupAsync(int classId, CancellationToken ct = default);
    Task<TransferStudentGroupLeaderResult> TransferCurrentGroupLeaderAsync(
        int classId, TransferStudentGroupLeaderRequest request, CancellationToken ct = default);
    Task<PagedResult<StudentProgressUpdateDto>> ListCurrentGroupProgressAsync(
        int classId, StudentProgressListQuery query, CancellationToken ct = default);
    Task<StudentTopicRequestDto> SubmitRegistrationAsync(int classId, int groupId, int topicId, SubmitTopicRegistrationRequest request, CancellationToken ct = default);
    Task<StudentTopicRequestDto> SubmitProposalAsync(int classId, int groupId, SubmitTopicProposalRequest request, CancellationToken ct = default);
    Task<PagedResult<StudentRequestTrackingDto>> ListRequestsAsync(int classId, StudentRequestListQuery query, CancellationToken ct = default);
    Task<StudentRequestTrackingDto> GetRequestAsync(int classId, int requestId, CancellationToken ct = default);
}

public sealed class StudentClassService(AppDbContext db, ICurrentUser currentUser, IClassViewAccess access, TimeProvider clock)
    : IStudentClassService
{
    public StudentClassService(AppDbContext db, ICurrentUser currentUser, IClassViewAccess access)
        : this(db, currentUser, access, TimeProvider.System) { }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    public async Task<PagedResult<StudentClassDto>> ListAsync(StudentClassListQuery q, CancellationToken ct = default)
    {
        var query = await access.VisibleClassesAsync(ct: ct);
        if (q.Status is { } status) query = query.Where(c => c.Status == status);
        if (q.SafeKeyword is { } keyword)
            query = query.Where(c => c.Code.Contains(keyword) || c.Name.Contains(keyword)
                || c.Semester.Contains(keyword) || c.AcademicYear.Contains(keyword));

        var total = await query.CountAsync(ct);
        var studentId = currentUser.UserId;
        var ordered = query
            .OrderByDescending(c => c.Students.Where(s => s.StudentId == studentId && s.RemovedAt == null)
                .Select(s => s.AddedAt).Single())
            .ThenByDescending(c => c.Id);
        var rows = await Project(ordered)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .ToListAsync(ct);
        return new PagedResult<StudentClassDto>(rows, total, q.SafePage, q.SafePageSize);
    }

    public async Task<StudentClassDto> GetAsync(int classId, CancellationToken ct = default)
    {
        var query = await access.VisibleClassesAsync(ct: ct);
        return await Project(query.Where(c => c.Id == classId)).SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy lớp chuyên đề hoặc bạn không được cấp quyền truy cập.");
    }

    public async Task<PagedResult<StudentLecturerGroupDto>> ListLecturerGroupsAsync(
        int classId, StudentLecturerGroupListQuery q, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        var query = db.LecturerGroups.AsNoTracking().Where(g => g.ClassId == classId && g.IsActive);
        if (q.SafeKeyword is { } keyword)
            query = query.Where(g => g.Name.Contains(keyword) || (g.Description != null && g.Description.Contains(keyword)));
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(g => g.Name).ThenBy(g => g.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(g => new StudentLecturerGroupDto(
                g.Id, g.ClassId, g.Name, g.Description,
                g.Topics.Count(t => t.Status == TopicStatus.Published))
            {
                Lecturers = g.Members
                    .Where(m => m.Lecturer.User.IsActive && m.Lecturer.User.Role == UserRole.Lecturer)
                    .OrderBy(m => m.Role == LecturerGroupRole.Leader ? 0 : 1)
                    .ThenBy(m => m.Lecturer.User.FullName).ThenBy(m => m.LecturerId)
                    .Select(m => new StudentLecturerGroupMemberDto(
                        m.LecturerId, m.Lecturer.User.FullName, m.Role)).ToList()
            })
            .ToListAsync(ct);
        return new PagedResult<StudentLecturerGroupDto>(rows, total, q.SafePage, q.SafePageSize);
    }

    public async Task<PagedResult<StudentTopicDto>> ListTopicsAsync(
        int classId, int groupId, StudentTopicListQuery q, CancellationToken ct = default)
    {
        await RequireActiveGroupAsync(classId, groupId, ct);
        var query = VisibleTopics(classId, groupId);
        if (q.Difficulty is { } difficulty) query = query.Where(t => t.Difficulty == difficulty);
        if (q.SafeKeyword is { } keyword)
            query = query.Where(t => t.Title.Contains(keyword) || (t.Code != null && t.Code.Contains(keyword))
                || (t.Technologies != null && t.Technologies.Contains(keyword))
                || (t.Field != null && t.Field.Contains(keyword)));
        var total = await query.CountAsync(ct);
        var rows = await ProjectTopics(query.OrderBy(t => t.Title).ThenBy(t => t.Id))
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .ToListAsync(ct);
        return new PagedResult<StudentTopicDto>(rows, total, q.SafePage, q.SafePageSize);
    }

    public async Task<StudentTopicDto> GetTopicAsync(int classId, int groupId, int topicId, CancellationToken ct = default)
    {
        await RequireActiveGroupAsync(classId, groupId, ct);
        return await ProjectTopics(VisibleTopics(classId, groupId).Where(t => t.Id == topicId)).SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy chủ đề trong nhóm giảng viên được yêu cầu.");
    }

    public async Task<StudentCurrentGroupDto?> GetCurrentGroupAsync(int classId, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        var studentId = currentUser.UserId;
        var group = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.ClassId == classId && m.StudentId == studentId && m.LeftAt == null
                && m.Group.Status == StudentGroupStatus.Active)
            .Select(m => new
            {
                m.Group.Id,
                m.Group.ClassId,
                m.Group.Name,
                m.Group.Status,
                m.Group.LeaderStudentId,
                LeaderStudentCode = m.Group.Leader.StudentCode,
                LeaderName = m.Group.Leader.User.FullName,
                m.Group.CreatedAt
            })
            .SingleOrDefaultAsync(ct);

        if (group is null) return null;

        var members = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.GroupId == group.Id && m.ClassId == classId && m.LeftAt == null)
            .OrderBy(m => m.StudentId == group.LeaderStudentId ? 0 : 1)
            .ThenBy(m => m.ClassStudent.Student.User.FullName)
            .ThenBy(m => m.StudentId)
            .Select(m => new StudentCurrentGroupMemberDto(
                m.StudentId, m.ClassStudent.Student.StudentCode, m.ClassStudent.Student.User.FullName,
                m.StudentId == group.LeaderStudentId, m.JoinedAt))
            .ToListAsync(ct);

        var assignment = await db.TopicAssignments.AsNoTracking()
            .Where(a => a.StudentGroupId == group.Id && a.UnassignedAt == null)
            .Select(a => new
            {
                a.Id, a.TopicId, a.Topic.Code, a.Topic.Title, a.ProgressStatus,
                a.Topic.MaxMember, a.UnassignedAt, a.ReservationExpiresAt,
                ClassStatus = a.StudentGroup.Class.Status,
                a.StudentGroup.Class.MinGroupSize, a.StudentGroup.Class.MaxGroupSize
            }).SingleOrDefaultAsync(ct);
        var invalidMembers = await InvalidMemberCountAsync(group.Id, ct);
        var leaderMembershipValid = members.Any(m => m.StudentId == group.LeaderStudentId);
        var validTransferTargetExists = await db.StudentGroupMembers.AsNoTracking().AnyAsync(m =>
            m.GroupId == group.Id && m.LeftAt == null && m.StudentId != group.LeaderStudentId
            && m.ClassStudent.RemovedAt == null && m.ClassStudent.Student.User.IsActive
            && m.ClassStudent.Student.User.Role == UserRole.Student, ct);
        var membershipEvaluation = assignment is null
            ? new StudentGroupMembershipEvaluation(false, ErrorCodes.InvalidState, "Nhóm chưa có assignment hiệu lực.")
            : StudentGroupMembershipRules.Evaluate(assignment.ClassStatus, group.Status,
                assignment.ProgressStatus, assignment.UnassignedAt,
                assignment.ReservationExpiresAt, Now);
        var evaluation = assignment is null
            ? new AssignmentStartEvaluation(false, ErrorCodes.InvalidState, "Nhóm chưa có assignment hiệu lực.")
            : AssignmentStartRules.Evaluate(assignment.ClassStatus, group.Status, assignment.ProgressStatus,
                assignment.UnassignedAt, assignment.ReservationExpiresAt, Now,
                assignment.MaxMember, assignment.MinGroupSize, assignment.MaxGroupSize,
                members.Count, invalidMembers);
        int? effectiveMax = assignment?.MaxMember is int topicMax
            ? Math.Min(topicMax, assignment.MaxGroupSize) : null;

        return new StudentCurrentGroupDto(
            group.Id, group.ClassId, group.Name, group.Status,
            group.LeaderStudentId, group.LeaderStudentCode, group.LeaderName,
            group.LeaderStudentId == studentId, group.CreatedAt, members,
            assignment?.Id, assignment?.TopicId, assignment?.Code, assignment?.Title,
            assignment?.ProgressStatus, members.Count, assignment?.MinGroupSize ?? 0,
            effectiveMax, assignment?.ProgressStatus == ProgressStatus.NotStarted
                && members.Count < assignment.MinGroupSize,
            assignment?.ReservationExpiresAt,
            assignment?.ReservationExpiresAt is { } expiresAt && Now >= expiresAt,
            group.LeaderStudentId == studentId && evaluation.CanStart,
            group.LeaderStudentId == studentId && assignment is not null
                && ClassStatusRules.CanAddGroupMember(assignment.ClassStatus)
                && assignment.ProgressStatus == ProgressStatus.NotStarted && assignment.UnassignedAt is null
                && (assignment.ReservationExpiresAt is null || Now < assignment.ReservationExpiresAt),
            membershipEvaluation.Allowed && leaderMembershipValid && group.LeaderStudentId != studentId,
            membershipEvaluation.Allowed && leaderMembershipValid
                && group.LeaderStudentId == studentId && validTransferTargetExists);
    }

    public async Task<PagedResult<StudentProgressUpdateDto>> ListCurrentGroupProgressAsync(
        int classId, StudentProgressListQuery q, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        var studentId = currentUser.UserId;
        var assignmentId = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.ClassId == classId && m.StudentId == studentId && m.LeftAt == null
                && m.Group.Status == StudentGroupStatus.Active)
            .SelectMany(m => m.Group.Assignments.Where(a => a.UnassignedAt == null).Select(a => (int?)a.Id))
            .SingleOrDefaultAsync(ct);
        if (assignmentId is null)
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy nhóm hoặc assignment hiện tại của sinh viên trong lớp này.");

        var query = db.ProgressUpdates.AsNoTracking().Where(p => p.AssignmentId == assignmentId.Value);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(p => new StudentProgressUpdateDto(p.Id, p.Status, p.Content,
                db.Users.Where(u => u.Id == p.CreatedById).Select(u => u.FullName).FirstOrDefault() ?? "",
                p.CreatedAt)).ToListAsync(ct);
        return new(rows, total, q.SafePage, q.SafePageSize);
    }

    public async Task<StartAssignmentResult> StartCurrentGroupAsync(int classId, CancellationToken ct = default)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == currentUser.UserId
                && u.Role == UserRole.Student && u.IsActive, ct))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Tài khoản sinh viên không còn hoạt động.");

        var seed = await db.StudentGroups.AsNoTracking()
            .Where(g => g.ClassId == classId && g.LeaderStudentId == currentUser.UserId
                && g.Members.Any(m => m.StudentId == currentUser.UserId && m.LeftAt == null))
            .Select(g => new
            {
                GroupId = g.Id,
                Assignment = g.Assignments.Where(a => a.UnassignedAt == null)
                    .Select(a => new { a.Id, a.TopicId }).SingleOrDefault()
            }).SingleOrDefaultAsync(ct);
        if (seed is null || seed.Assignment is null) throw CurrentGroupNotFound();

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = await LockClassAsync(classId, ct);
        var topic = await LockTopicAsync(seed.Assignment.TopicId, ct);
        var classStudents = await LockClassStudentsAsync(classId, ct);
        var memberIds = await db.StudentGroupMembers.Where(m => m.GroupId == seed.GroupId && m.LeftAt == null)
            .OrderBy(m => m.StudentId).Select(m => m.StudentId).ToListAsync(ct);
        await LockUsersAsync(memberIds, ct);
        var group = await LockStudentGroupAsync(seed.GroupId, ct);
        var assignment = await LockAssignmentAsync(seed.Assignment.Id, ct);

        var callerRelation = classStudents.SingleOrDefault(x => x.StudentId == currentUser.UserId);
        if (callerRelation is null || callerRelation.RemovedAt is not null
            || group.ClassId != classId || group.LeaderStudentId != currentUser.UserId
            || !memberIds.Contains(currentUser.UserId))
            throw CurrentGroupNotFound();
        if (assignment.StudentGroupId != group.Id || assignment.TopicId != topic.Id)
            throw AppException.Conflict(ErrorCodes.ConcurrencyConflict, "Assignment vừa được thay đổi. Vui lòng tải lại.");

        var validMembers = await db.StudentGroupMembers.AsNoTracking().CountAsync(m => m.GroupId == group.Id
            && m.LeftAt == null && m.ClassStudent.RemovedAt == null
            && m.ClassStudent.Student.User.Role == UserRole.Student
            && m.ClassStudent.Student.User.IsActive, ct);
        var invalidCount = memberIds.Count - validMembers;
        var evaluation = AssignmentStartRules.Evaluate(cls.Status, group.Status, assignment.ProgressStatus,
            assignment.UnassignedAt, assignment.ReservationExpiresAt, Now,
            topic.MaxMember, cls.MinGroupSize, cls.MaxGroupSize,
            memberIds.Count, invalidCount);
        if (!evaluation.CanStart)
            throw AppException.Conflict(evaluation.ErrorCode!, evaluation.Message!);

        var now = Now;
        assignment.ProgressStatus = ProgressStatus.InProgress;
        var progress = new ProgressUpdate
        {
            AssignmentId = assignment.Id, Status = ProgressStatus.InProgress,
            Content = "Nhóm sinh viên bắt đầu thực hiện chủ đề.",
            CreatedById = currentUser.UserId, CreatedAt = now
        };
        db.ProgressUpdates.Add(progress);
        var invitations = await db.StudentGroupInvitations
            .Where(i => i.GroupId == group.Id && i.Status == InvitationStatus.Pending).ToListAsync(ct);
        foreach (var invitation in invitations)
        {
            invitation.Status = InvitationStatus.Cancelled;
            invitation.RespondedAt = now;
        }
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = currentUser.UserId, Action = "ASSIGNMENT_STARTED",
            EntityType = "TopicAssignment", EntityId = assignment.Id.ToString(),
            Details = JsonSerializer.Serialize(new { groupId = group.Id, topicId = topic.Id, activeMemberCount = memberIds.Count }),
            CreatedAt = now
        });
        foreach (var studentId in memberIds)
            db.Notifications.Add(new Notification
            {
                UserId = studentId, Type = "ASSIGNMENT_STARTED", Title = "Nhóm đã bắt đầu thực hiện",
                Content = $"Nhóm \"{group.Name}\" đã bắt đầu thực hiện chủ đề \"{topic.Title}\".", CreatedAt = now
            });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        await NotifyAssignmentStartedToLecturersAsync(group.Id, cls.Id, group.Name, topic.Title, now, ct);
        return new StartAssignmentResult(group.Id, assignment.Id, assignment.ProgressStatus,
            progress.CreatedAt, progress.CreatedById, memberIds.Count, false);
    }

    private async Task NotifyAssignmentStartedToLecturersAsync(int groupId, int classId, string groupName, string topicTitle, DateTime createdAt, CancellationToken ct)
    {
        try
        {
            var ids = await db.TopicAssignments.AsNoTracking().Where(a => a.StudentGroupId == groupId && a.UnassignedAt == null)
                .SelectMany(a => db.Users.Where(u => u.Id == a.Topic.SupervisorLecturerId && u.IsActive).Select(u => u.Id)
                    .Concat(db.LecturerGroupMembers.Where(m => m.GroupId == a.Topic.LecturerGroupId && m.Lecturer.User.IsActive).Select(m => m.LecturerId)))
                .Distinct().ToListAsync(ct);
            var link = $"/lecturer/classes/{classId}?tab=student-groups&groupId={groupId}&managementTab=progress";
            var existing = await db.Notifications.Where(n => ids.Contains(n.UserId) && n.Type == "PROGRESS_UPDATED" && n.Link == link).Select(n => n.UserId).ToListAsync(ct);
            foreach (var id in ids.Except(existing)) db.Notifications.Add(new Notification { UserId = id, Type = "PROGRESS_UPDATED", Title = "Nhóm đã bắt đầu thực hiện", Content = $"Nhóm \"{groupName}\" đã bắt đầu thực hiện chủ đề \"{topicTitle}\".", Link = link, CreatedAt = createdAt });
            if (ids.Except(existing).Any()) await db.SaveChangesAsync(ct);
        }
        catch (Exception) { foreach (var entry in db.ChangeTracker.Entries<Notification>().Where(e => e.State == EntityState.Added)) entry.State = EntityState.Detached; }
    }

    public async Task<LeaveStudentGroupResult> LeaveCurrentGroupAsync(
        int classId, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        var studentId = currentUser.UserId;
        var seed = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.ClassId == classId && m.StudentId == studentId && m.LeftAt == null)
            .Select(m => new
            {
                GroupId = m.GroupId,
                Assignment = m.Group.Assignments.Where(a => a.UnassignedAt == null)
                    .Select(a => new { a.Id, a.TopicId }).SingleOrDefault()
            }).SingleOrDefaultAsync(ct) ?? throw CurrentMembershipNotFound();
        if (seed.Assignment is null)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm không có assignment hiệu lực.");

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = await LockClassAsync(classId, ct);
        var topic = await LockTopicAsync(seed.Assignment.TopicId, ct);
        var classStudents = await LockClassStudentsAsync(classId, ct);
        var memberIds = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.GroupId == seed.GroupId && m.LeftAt == null)
            .OrderBy(m => m.StudentId).Select(m => m.StudentId).ToListAsync(ct);
        await LockUsersAsync(memberIds, ct);
        var group = await LockStudentGroupAsync(seed.GroupId, ct);
        var assignment = await LockAssignmentAsync(seed.Assignment.Id, ct);
        var memberships = await LockActiveMembershipsAsync(group.Id, ct);

        var callerMembership = memberships.SingleOrDefault(m => m.StudentId == studentId)
            ?? throw CurrentMembershipNotFound();
        EnsureLeaderMembership(group, memberships);
        EnsureMembershipMutationAllowed(cls, group, assignment);
        var callerClassStudent = classStudents.SingleOrDefault(cs => cs.StudentId == studentId);
        var caller = await db.Users.SingleAsync(u => u.Id == studentId, ct);
        if (callerClassStudent is null || callerClassStudent.RemovedAt is not null
            || !caller.IsActive || caller.Role != UserRole.Student)
            throw CurrentMembershipNotFound();
        if (group.LeaderStudentId == studentId)
            throw AppException.Conflict(ErrorCodes.LeaderTransferRequired,
                "Trưởng nhóm phải chuyển quyền trước khi rời nhóm.");

        var now = Now;
        callerMembership.LeftAt = now;
        callerMembership.LeaveReason = MemberLeaveReason.Left;
        var remaining = memberships.Where(m => m.StudentId != studentId).ToList();
        var validRemaining = remaining.Count(m =>
            classStudents.Any(cs => cs.StudentId == m.StudentId && cs.RemovedAt is null)
            && db.Users.Local.Any(u => u.Id == m.StudentId && u.IsActive && u.Role == UserRole.Student));
        var startEvaluation = AssignmentStartRules.Evaluate(cls.Status, group.Status,
            assignment.ProgressStatus, assignment.UnassignedAt, assignment.ReservationExpiresAt, Now,
            topic.MaxMember, cls.MinGroupSize, cls.MaxGroupSize,
            remaining.Count, remaining.Count - validRemaining);

        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = studentId, Action = "STUDENT_GROUP_MEMBER_LEFT",
            EntityType = "StudentGroupMember", EntityId = callerMembership.Id.ToString(),
            Details = JsonSerializer.Serialize(new { classId, groupId = group.Id, studentId,
                assignmentId = assignment.Id, activeMemberCount = remaining.Count }),
            CreatedAt = now
        });
        foreach (var memberId in remaining.Select(m => m.StudentId).Distinct())
            db.Notifications.Add(new Notification
            {
                UserId = memberId, Type = "GROUP_MEMBER_LEFT", Title = "Thành viên đã rời nhóm",
                Content = $"Một thành viên đã rời nhóm \"{group.Name}\".", CreatedAt = now
            });

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new LeaveStudentGroupResult(group.Id, studentId, now, remaining.Count,
            remaining.Count < cls.MinGroupSize, startEvaluation.CanStart);
    }

    public async Task<TransferStudentGroupLeaderResult> TransferCurrentGroupLeaderAsync(
        int classId, TransferStudentGroupLeaderRequest request, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        var callerId = currentUser.UserId;
        var seed = await db.StudentGroups.AsNoTracking()
            .Where(g => g.ClassId == classId && g.LeaderStudentId == callerId)
            .Select(g => new
            {
                GroupId = g.Id,
                Assignment = g.Assignments.Where(a => a.UnassignedAt == null)
                    .Select(a => new { a.Id, a.TopicId }).SingleOrDefault()
            }).SingleOrDefaultAsync(ct) ?? throw CurrentMembershipNotFound();
        if (seed.Assignment is null)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm không có assignment hiệu lực.");

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = await LockClassAsync(classId, ct);
        _ = await LockTopicAsync(seed.Assignment.TopicId, ct);
        var classStudents = await LockClassStudentsAsync(classId, ct);
        var memberIds = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.GroupId == seed.GroupId && m.LeftAt == null)
            .OrderBy(m => m.StudentId).Select(m => m.StudentId).ToListAsync(ct);
        await LockUsersAsync(memberIds, ct);
        var group = await LockStudentGroupAsync(seed.GroupId, ct);
        var assignment = await LockAssignmentAsync(seed.Assignment.Id, ct);
        var memberships = await LockActiveMembershipsAsync(group.Id, ct);

        if (group.LeaderStudentId != callerId)
            throw CurrentMembershipNotFound();
        EnsureLeaderMembership(group, memberships);
        EnsureMembershipMutationAllowed(cls, group, assignment);

        if (request.NewLeaderStudentId == callerId)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new TransferStudentGroupLeaderResult(group.Id, callerId, callerId, false, null);
        }

        if (!memberships.Any(m => m.StudentId == request.NewLeaderStudentId))
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy thành viên nhận quyền trong nhóm hiện tại.");
        var targetClassStudent = classStudents.SingleOrDefault(cs => cs.StudentId == request.NewLeaderStudentId);
        var target = await db.Users.SingleOrDefaultAsync(u => u.Id == request.NewLeaderStudentId, ct);
        if (targetClassStudent is null || targetClassStudent.RemovedAt is not null
            || target is null || !target.IsActive || target.Role != UserRole.Student)
            throw AppException.Conflict(ErrorCodes.InvalidMember,
                "Thành viên nhận quyền không còn là sinh viên hợp lệ trong lớp.");

        var previousLeaderId = group.LeaderStudentId;
        var now = Now;
        group.LeaderStudentId = request.NewLeaderStudentId;
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = callerId, Action = "STUDENT_GROUP_LEADER_TRANSFERRED",
            EntityType = "StudentGroup", EntityId = group.Id.ToString(),
            Details = JsonSerializer.Serialize(new { classId, groupId = group.Id,
                assignmentId = assignment.Id, previousLeaderStudentId = previousLeaderId,
                newLeaderStudentId = request.NewLeaderStudentId }),
            CreatedAt = now
        });
        foreach (var memberId in memberships.Select(m => m.StudentId).Distinct())
            db.Notifications.Add(new Notification
            {
                UserId = memberId, Type = "GROUP_LEADER_CHANGED", Title = "Nhóm đã chuyển trưởng nhóm",
                Content = memberId == request.NewLeaderStudentId
                    ? $"Bạn đã trở thành trưởng nhóm \"{group.Name}\"."
                    : $"Nhóm \"{group.Name}\" đã chuyển trưởng nhóm.",
                CreatedAt = now
            });

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new TransferStudentGroupLeaderResult(group.Id, previousLeaderId,
            request.NewLeaderStudentId, true, now);
    }

    public async Task<PagedResult<StudentRequestTrackingDto>> ListRequestsAsync(
        int classId, StudentRequestListQuery q, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        var query = OwnRequests(classId);
        var total = await query.CountAsync(ct);
        var rows = await ProjectRequests(query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id))
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .ToListAsync(ct);
        return new PagedResult<StudentRequestTrackingDto>(rows, total, q.SafePage, q.SafePageSize);
    }

    public async Task<StudentRequestTrackingDto> GetRequestAsync(
        int classId, int requestId, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        return await ProjectRequests(OwnRequests(classId).Where(r => r.Id == requestId)).SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy yêu cầu trong lớp chuyên đề hoặc yêu cầu không thuộc về bạn.");
    }

    public async Task<StudentTopicRequestDto> SubmitRegistrationAsync(
        int classId, int groupId, int topicId, SubmitTopicRegistrationRequest input, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = await LockClassAsync(classId, ct);
        var lecturerGroup = await LockLecturerGroupAsync(groupId, ct);
        var topic = await LockTopicAsync(topicId, ct);
        await RequireLockedClassStudentAsync(classId, ct);
        EnsureClassAcceptsRequests(cls);
        if (lecturerGroup.ClassId != classId || !lecturerGroup.IsActive)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm giảng viên đang hoạt động trong lớp được yêu cầu.");
        if (topic.ClassId != classId || topic.LecturerGroupId != groupId)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề trong nhóm giảng viên được yêu cầu.");
        if (topic.Status != TopicStatus.Published || TopicConfigurationRules.RequiresCompletion(topic))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Chủ đề chưa được công bố hoặc chưa hoàn thiện thông tin bắt buộc.");
        if (topic.RegistrationStatus != TopicRegistrationStatus.Open)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Đăng ký chủ đề đang bị khóa.");
        EnsureTopicRegistrationWindow(cls, topic);
        await EnsureStudentHasNoActiveGroupAsync(classId, ct);
        if (await db.TopicAssignments.AnyAsync(a => a.TopicId == topicId && a.UnassignedAt == null, ct))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Chủ đề đã được giữ chỗ hoặc giao cho một nhóm khác.");
        if (await db.TopicRequests.AnyAsync(r => r.ClassId == classId && r.SubmittedById == currentUser.UserId
                && r.Type == RequestType.Register && r.TopicId == topicId && r.Status == RequestStatus.Pending, ct))
            throw new AppException(409, ErrorCodes.Duplicate, "Bạn đã có yêu cầu đăng ký chủ đề này đang chờ duyệt.");

        var request = new TopicRequest
        {
            ClassId = classId, LecturerGroupId = groupId, TopicId = topicId, StudentGroupId = null,
            Type = RequestType.Register, SubmittedById = currentUser.UserId, Status = RequestStatus.Pending,
            StudentNote = Clean(input.StudentNote)
        };
        db.TopicRequests.Add(request);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ToStudentRequest(request);
    }

    public async Task<StudentTopicRequestDto> SubmitProposalAsync(
        int classId, int groupId, SubmitTopicProposalRequest input, CancellationToken ct = default)
    {
        await access.RequireVisibleAsync(classId, ct);
        var title = Required(input.Title, "title", "Vui lòng nhập tên chủ đề đề xuất.", 300);
        var description = Required(input.Description, "description", "Vui lòng nhập mô tả đề xuất.", 8000);
        var objective = Required(input.Objective, "objective", "Vui lòng nhập mục tiêu đề xuất.", 8000);
        var technologies = Optional(input.Technologies, "technologies", 500);
        var field = Optional(input.Field, "field", 150);
        var note = Optional(input.StudentNote, "studentNote", 1000);
        if (input.Difficulty is { } difficulty && !Enum.IsDefined(difficulty))
            throw Validation("difficulty", "Mức độ khó không hợp lệ.");

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = await LockClassAsync(classId, ct);
        var lecturerGroup = await LockLecturerGroupAsync(groupId, ct);
        await RequireLockedClassStudentAsync(classId, ct);
        EnsureClassAcceptsRequests(cls);
        if (!cls.AllowProposal)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Lớp chuyên đề hiện không nhận đề xuất chủ đề mới.");
        if (lecturerGroup.ClassId != classId || !lecturerGroup.IsActive)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm giảng viên đang hoạt động trong lớp được yêu cầu.");
        await EnsureStudentHasNoActiveGroupAsync(classId, ct);
        if (await db.TopicRequests.AnyAsync(r => r.ClassId == classId && r.LecturerGroupId == groupId
                && r.SubmittedById == currentUser.UserId && r.Type == RequestType.Proposal
                && r.ProposedTitle == title && r.Status == RequestStatus.Pending, ct))
            throw new AppException(409, ErrorCodes.Duplicate, "Bạn đã có đề xuất cùng tên trong nhóm giảng viên này đang chờ duyệt.");

        var request = new TopicRequest
        {
            ClassId = classId, LecturerGroupId = groupId, StudentGroupId = null,
            Type = RequestType.Proposal, SubmittedById = currentUser.UserId, Status = RequestStatus.Pending,
            ProposedTitle = title, ProposedDescription = description, ProposedObjective = objective,
            ProposedTechnologies = technologies, ProposedField = field, ProposedDifficulty = input.Difficulty,
            StudentNote = note
        };
        db.TopicRequests.Add(request);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ToStudentRequest(request);
    }

    private async Task<TopicClass> LockClassAsync(int classId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id` = {classId} FOR UPDATE").SingleOrDefaultAsync(ct)
              ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề.")
            : await db.TopicClasses.SingleOrDefaultAsync(c => c.Id == classId, ct)
              ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề.");

    private async Task<LecturerGroup> LockLecturerGroupAsync(int groupId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.LecturerGroups.FromSqlInterpolated($"SELECT * FROM `lecturer_groups` WHERE `id` = {groupId} FOR UPDATE").SingleOrDefaultAsync(ct)
              ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm giảng viên.")
            : await db.LecturerGroups.SingleOrDefaultAsync(g => g.Id == groupId, ct)
              ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm giảng viên.");

    private async Task<Topic> LockTopicAsync(int topicId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id` = {topicId} FOR UPDATE").SingleOrDefaultAsync(ct)
              ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề.")
            : await db.Topics.SingleOrDefaultAsync(t => t.Id == topicId, ct)
              ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề.");

    private async Task<List<ClassStudent>> LockClassStudentsAsync(int classId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.ClassStudents.FromSqlInterpolated($"SELECT * FROM `class_students` WHERE `class_id` = {classId} ORDER BY `student_id` FOR UPDATE").ToListAsync(ct)
            : await db.ClassStudents.Where(cs => cs.ClassId == classId).OrderBy(cs => cs.StudentId).ToListAsync(ct);

    private async Task LockUsersAsync(IReadOnlyList<int> userIds, CancellationToken ct)
    {
        foreach (var userId in userIds.OrderBy(x => x))
        {
            _ = db.Database.IsRelational()
                ? await db.Users.FromSqlInterpolated($"SELECT * FROM `users` WHERE `id` = {userId} FOR UPDATE").SingleAsync(ct)
                : await db.Users.SingleAsync(u => u.Id == userId, ct);
        }
    }

    private async Task<StudentGroup> LockStudentGroupAsync(int groupId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id` = {groupId} FOR UPDATE").SingleAsync(ct)
            : await db.StudentGroups.SingleAsync(g => g.Id == groupId, ct);

    private async Task<TopicAssignment> LockAssignmentAsync(int assignmentId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.TopicAssignments.FromSqlInterpolated($"SELECT * FROM `topic_assignments` WHERE `id` = {assignmentId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicAssignments.SingleAsync(a => a.Id == assignmentId, ct);

    private async Task<List<StudentGroupMember>> LockActiveMembershipsAsync(int groupId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.StudentGroupMembers.FromSqlInterpolated(
                $"SELECT * FROM `student_group_members` WHERE `group_id` = {groupId} AND `left_at` IS NULL ORDER BY `id` FOR UPDATE")
                .ToListAsync(ct)
            : await db.StudentGroupMembers.Where(m => m.GroupId == groupId && m.LeftAt == null)
                .OrderBy(m => m.Id).ToListAsync(ct);

    private void EnsureMembershipMutationAllowed(
        TopicClass cls, StudentGroup group, TopicAssignment assignment)
    {
        if (assignment.ClassId != cls.Id || assignment.StudentGroupId != group.Id)
            throw AppException.Conflict(ErrorCodes.ConcurrencyConflict,
                "Assignment vừa được thay đổi. Vui lòng tải lại.");
        var evaluation = StudentGroupMembershipRules.Evaluate(cls.Status, group.Status,
            assignment.ProgressStatus, assignment.UnassignedAt,
            assignment.ReservationExpiresAt, Now);
        if (!evaluation.Allowed)
            throw AppException.Conflict(evaluation.ErrorCode!, evaluation.Message!);
    }

    private static void EnsureLeaderMembership(
        StudentGroup group, IReadOnlyCollection<StudentGroupMember> memberships)
    {
        if (!memberships.Any(m => m.StudentId == group.LeaderStudentId))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Dữ liệu nhóm không hợp lệ: trưởng nhóm không có membership hiệu lực.");
    }

    private Task<int> InvalidMemberCountAsync(int groupId, CancellationToken ct) =>
        db.StudentGroupMembers.AsNoTracking().CountAsync(m => m.GroupId == groupId && m.LeftAt == null
            && (m.ClassStudent.RemovedAt != null || !m.ClassStudent.Student.User.IsActive
                || m.ClassStudent.Student.User.Role != UserRole.Student), ct);

    private static AppException CurrentGroupNotFound() => AppException.NotFound(ErrorCodes.NotFound,
        "Không tìm thấy nhóm bạn đang lãnh đạo hoặc bạn không còn quyền truy cập nhóm.");

    private static AppException CurrentMembershipNotFound() => AppException.NotFound(ErrorCodes.NotFound,
        "Không tìm thấy nhóm hiện tại hoặc bạn không còn quyền thao tác.");

    private async Task RequireLockedClassStudentAsync(int classId, CancellationToken ct)
    {
        var studentId = currentUser.UserId;
        var relation = db.Database.IsRelational()
            ? await db.ClassStudents.FromSqlInterpolated($"SELECT * FROM `class_students` WHERE `class_id` = {classId} AND `student_id` = {studentId} FOR UPDATE").SingleOrDefaultAsync(ct)
            : await db.ClassStudents.SingleOrDefaultAsync(s => s.ClassId == classId && s.StudentId == studentId, ct);
        if (relation is null || relation.RemovedAt is not null)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề hoặc bạn không còn quyền truy cập.");
    }

    private void EnsureClassAcceptsRequests(TopicClass cls)
    {
        if (!ClassStatusRules.CanSubmitRequest(cls.Status))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Lớp chuyên đề hiện không mở đăng ký.");
        if (cls.RegistrationStart is null || cls.RegistrationEnd is null || Now < AsUtc(cls.RegistrationStart.Value) || Now >= AsUtc(cls.RegistrationEnd.Value))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Hiện không nằm trong thời gian đăng ký của lớp chuyên đề.");
    }

    private void EnsureTopicRegistrationWindow(TopicClass cls, Topic topic)
    {
        var start = Later(cls.RegistrationStart, topic.RegistrationStart);
        var end = Earlier(cls.RegistrationEnd, topic.RegistrationEnd);
        if (start is null || end is null || Now < AsUtc(start.Value) || Now >= AsUtc(end.Value))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Hiện không nằm trong thời gian đăng ký hiệu lực của chủ đề.");
    }

    private async Task EnsureStudentHasNoActiveGroupAsync(int classId, CancellationToken ct)
    {
        if (await db.StudentGroupMembers.AnyAsync(m => m.ClassId == classId && m.StudentId == currentUser.UserId
                && m.LeftAt == null && m.Group.Status == StudentGroupStatus.Active, ct))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Bạn đã thuộc một nhóm sinh viên đang hoạt động trong lớp này.");
    }

    private IQueryable<TopicRequest> OwnRequests(int classId) => db.TopicRequests.AsNoTracking()
        .Where(r => r.ClassId == classId && r.SubmittedById == currentUser.UserId);

    private IQueryable<StudentRequestTrackingDto> ProjectRequests(IQueryable<TopicRequest> source) =>
        source.Select(r => new StudentRequestTrackingDto(
            r.Id, r.ClassId, r.LecturerGroupId, r.LecturerGroup.Name,
            r.Type, r.Status, r.CreatedAt, r.ClosedAt, r.ClosedReason, r.ReviewNote, r.StudentNote,
            r.TopicId, r.Topic != null ? r.Topic.Code : null, r.Topic != null ? r.Topic.Title : null,
            r.ProposedTitle, r.ProposedDescription, r.ProposedObjective,
            r.ProposedTechnologies, r.ProposedField, r.ProposedDifficulty,
            r.StudentGroupId, r.StudentGroup != null ? r.StudentGroup.Name : null,
            r.StudentGroupId == null ? null : r.StudentGroup!.Members.Count(m => m.LeftAt == null),
            db.TopicAssignments.Where(a => a.RequestId == r.Id).Select(a => (int?)a.Id).FirstOrDefault(),
            db.TopicAssignments.Where(a => a.RequestId == r.Id).Select(a => (ProgressStatus?)a.ProgressStatus).FirstOrDefault(),
            db.TopicAssignments.Where(a => a.RequestId == r.Id).Select(a => (DateTime?)a.AssignedAt).FirstOrDefault(),
            db.TopicAssignments.Any(a => a.RequestId == r.Id && a.UnassignedAt == null),
            r.Status == RequestStatus.Approved
                && r.StudentGroup != null && r.StudentGroup.Status == StudentGroupStatus.Active
                && db.TopicAssignments.Any(a => a.RequestId == r.Id && a.UnassignedAt == null
                    && a.ProgressStatus == ProgressStatus.NotStarted)
                && r.StudentGroup.Members.Count(m => m.LeftAt == null)
                    < db.TopicClasses.Where(c => c.Id == r.ClassId).Select(c => c.MinGroupSize).First(),
            db.TopicAssignments.Where(a => a.RequestId == r.Id
                    && db.AuditLogs.Any(l => (l.Action == "TOPIC_RESERVATION_RELEASED" || l.Action == "TOPIC_RESERVATION_EXPIRED")
                        && l.EntityType == "TopicAssignment" && l.EntityId == a.Id.ToString()))
                .Select(a => a.UnassignedAt).FirstOrDefault(),
            db.TopicAssignments.Where(a => a.RequestId == r.Id
                    && db.AuditLogs.Any(l => (l.Action == "TOPIC_RESERVATION_RELEASED" || l.Action == "TOPIC_RESERVATION_EXPIRED")
                        && l.EntityType == "TopicAssignment" && l.EntityId == a.Id.ToString()))
                .Select(a => a.UnassignReason).FirstOrDefault(),
            db.TopicAssignments.Where(a => a.RequestId == r.Id)
                .Select(a => a.ReservationExpiresAt).FirstOrDefault(),
            db.TopicAssignments.Any(a => a.RequestId == r.Id && a.ReservationExpiresAt != null
                && a.ReservationExpiresAt <= Now),
            db.TopicAssignments.Where(a => a.RequestId == r.Id && a.UnassignedAt != null)
                .Select(a => db.AuditLogs.Any(l => l.Action == "TOPIC_RESERVATION_EXPIRED"
                        && l.EntityType == "TopicAssignment" && l.EntityId == a.Id.ToString()) ? "EXPIRED" :
                    db.AuditLogs.Any(l => l.Action == "TOPIC_RESERVATION_RELEASED"
                        && l.EntityType == "TopicAssignment" && l.EntityId == a.Id.ToString()) ? "MANUAL" : null)
                .FirstOrDefault()));

    private static StudentTopicRequestDto ToStudentRequest(TopicRequest r) => new(
        r.Id, r.ClassId, r.LecturerGroupId, r.Type, r.Status, r.TopicId, r.StudentGroupId,
        r.SubmittedById, r.ProposedTitle, r.ProposedDescription, r.ProposedObjective, r.CreatedAt);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string Required(string? value, string field, string message, int max)
    {
        var clean = Clean(value);
        if (clean is null) throw Validation(field, message);
        if (clean.Length > max) throw Validation(field, $"Tối đa {max} ký tự.");
        return clean;
    }
    private static string? Optional(string? value, string field, int max)
    {
        var clean = Clean(value);
        if (clean?.Length > max) throw Validation(field, $"Tối đa {max} ký tự.");
        return clean;
    }
    private static AppException Validation(string field, string message) =>
        AppException.BadRequest(ErrorCodes.ValidationFailed, "Dữ liệu yêu cầu không hợp lệ.", new Dictionary<string, string[]> { [field] = [message] });
    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value, DateTimeKind.Local => value.ToUniversalTime(), _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
    private static DateTime? Later(DateTime? a, DateTime? b) => a is null ? b : b is null ? a : AsUtc(a.Value) > AsUtc(b.Value) ? a : b;
    private static DateTime? Earlier(DateTime? a, DateTime? b) => a is null ? b : b is null ? a : AsUtc(a.Value) < AsUtc(b.Value) ? a : b;

    private async Task RequireActiveGroupAsync(int classId, int groupId, CancellationToken ct)
    {
        await access.RequireVisibleAsync(classId, ct);
        if (!await db.LecturerGroups.AsNoTracking().AnyAsync(g => g.Id == groupId && g.ClassId == classId && g.IsActive, ct))
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy nhóm giảng viên trong lớp chuyên đề được yêu cầu.");
    }

    private IQueryable<CDTN.DAL.Entities.Topic> VisibleTopics(int classId, int groupId) =>
        db.Topics.AsNoTracking().Where(t => t.ClassId == classId && t.LecturerGroupId == groupId
            && t.LecturerGroup.IsActive && t.Status == TopicStatus.Published);

    private static IQueryable<StudentTopicDto> ProjectTopics(IQueryable<CDTN.DAL.Entities.Topic> query) =>
        query.Select(t => new StudentTopicDto(
            t.Id, t.ClassId, t.LecturerGroupId, t.LecturerGroup.Name,
            t.Code, t.Title, t.Description, t.Objective, t.Requirements, t.ExpectedOutput,
            t.Technologies, t.Field, t.Difficulty, t.Source, t.Status,
            t.SupervisorLecturerId, t.SupervisorLecturer == null ? null : t.SupervisorLecturer.User.FullName,
            t.MaxMember, t.RegistrationStart, t.RegistrationEnd, t.RegistrationStatus,
            t.Code == null || t.Objective == null || t.SupervisorLecturerId == null
            || t.MaxMember == null || t.RegistrationStatus == null,
            t.Assignments.Where(a => a.UnassignedAt == null)
                .Select(a => new StudentTopicAssignmentDto(
                    a.Id, a.StudentGroupId, a.StudentGroup.Name,
                    a.StudentGroup.LeaderStudentId, a.StudentGroup.Leader.User.FullName,
                    a.StudentGroup.Leader.StudentCode, a.ProgressStatus, a.AssignedAt,
                    a.StudentGroup.Members.Where(m => m.LeftAt == null)
                        .OrderBy(m => m.StudentId == a.StudentGroup.LeaderStudentId ? 0 : 1)
                        .ThenBy(m => m.ClassStudent.Student.User.FullName).ThenBy(m => m.StudentId)
                        .Select(m => new StudentTopicAssignmentMemberDto(
                            m.StudentId, m.ClassStudent.Student.User.FullName,
                            m.ClassStudent.Student.StudentCode,
                            m.StudentId == a.StudentGroup.LeaderStudentId)).ToList()))
                .SingleOrDefault()));

    private IQueryable<StudentClassDto> Project(IQueryable<CDTN.DAL.Entities.TopicClass> query)
    {
        var studentId = currentUser.UserId;
        return query.Select(c => new StudentClassDto(
            c.Id, c.Code, c.Name, c.Semester, c.AcademicYear, c.Description,
            c.FacultyId, c.Faculty == null ? null : c.Faculty.Code, c.Faculty == null ? null : c.Faculty.Name,
            c.Status, c.MainLecturerId, c.MainLecturer == null ? null : c.MainLecturer.User.FullName,
            c.RegistrationStart, c.RegistrationEnd, c.ReservationDurationHours, c.MinGroupSize, c.MaxGroupSize,
            c.AllowProposal, c.ApprovalPolicy,
            c.Students.Where(s => s.StudentId == studentId && s.RemovedAt == null).Select(s => s.AddedAt).Single()));
    }
}
