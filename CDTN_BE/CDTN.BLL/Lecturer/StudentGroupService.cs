using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CDTN.BLL.Teaching;

public interface IStudentGroupService
{
    Task<PagedResult<StudentGroupDto>> ListAsync(int classId, StudentGroupListQuery q, CancellationToken ct = default);
    Task<StudentGroupDetailDto> GetAsync(int groupId, CancellationToken ct = default);
    Task<ProgressUpdateDto> AddProgressAsync(int groupId, AddProgressRequest r, CancellationToken ct = default);
    Task<StudentGroupDto> UnassignAsync(int groupId, UnassignTopicRequest r, CancellationToken ct = default);
    Task<ExtendReservationResult> ExtendReservationAsync(int groupId, ExtendReservationRequest r, CancellationToken ct = default);
}

/// <summary>
/// Giảng viên theo dõi nhóm sinh viên và cập nhật tiến độ. Nhóm sinh viên (cấp 4) KHÁC nhóm giảng viên (cấp 2).
/// </summary>
public sealed class StudentGroupService(AppDbContext db, ICurrentUser user, ILecturerAccess access, TimeProvider clock) : IStudentGroupService
{
    private const int MaximumReservationHours = 2160;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<StudentGroupDto>> ListAsync(int classId, StudentGroupListQuery q, CancellationToken ct = default)
    {
        var acc = await access.ForClassAsync(classId, ct);
        var query = db.StudentGroups.AsNoTracking().Where(g => g.ClassId == classId);

        // Giảng viên phụ trách chính thấy cả lớp; giảng viên khác chỉ thấy nhóm đang làm chủ đề của nhóm giảng viên mình.
        if (!acc.IsMain)
        {
            var mine = acc.GroupRoles.Keys.ToList();
            query = query.Where(g => db.TopicAssignments.Any(a =>
                a.StudentGroupId == g.Id && a.UnassignedAt == null && mine.Contains(a.Topic.LecturerGroupId)));
        }

        if (q.HasTopic is { } has)
            query = has
                ? query.Where(g => db.TopicAssignments.Any(a => a.StudentGroupId == g.Id && a.UnassignedAt == null))
                : query.Where(g => !db.TopicAssignments.Any(a => a.StudentGroupId == g.Id && a.UnassignedAt == null));
        if (q.Progress is { } p)
            query = query.Where(g => db.TopicAssignments.Any(a => a.StudentGroupId == g.Id && a.UnassignedAt == null && a.ProgressStatus == p));
        if (q.SafeKeyword is { } k)
            query = query.Where(g => g.Name.Contains(k) || db.StudentGroupMembers.Any(m => m.GroupId == g.Id && m.LeftAt == null
                && (m.ClassStudent.Student.User.FullName.Contains(k) || m.ClassStudent.Student.StudentCode.Contains(k))));

        var total = await query.CountAsync(ct);
        var ids = await query.OrderByDescending(g => g.CreatedAt).ThenByDescending(g => g.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize).Select(g => g.Id).ToListAsync(ct);
        var items = await ProjectSummaryAsync(ids, acc, ct);
        return new PagedResult<StudentGroupDto>(items, total, q.SafePage, q.SafePageSize);
    }

    public async Task<StudentGroupDetailDto> GetAsync(int groupId, CancellationToken ct = default)
    {
        var classId = await db.StudentGroups.AsNoTracking().Where(g => g.Id == groupId).Select(g => (int?)g.ClassId).SingleOrDefaultAsync(ct)
                      ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm sinh viên.");
        var acc = await access.ForClassAsync(classId, ct);

        var summary = await ProjectSummaryAsync([groupId], acc, ct);
        // Cùng quy tắc với ListAsync: giảng viên không phải phụ trách chính chỉ xem nhóm sinh viên
        // đang thực hiện chủ đề của nhóm giảng viên mình thuộc về.
        if (summary.Count == 0 || (!acc.IsMain && !(summary[0].Topic is { } t && acc.IsMemberOf(t.LecturerGroupId))))
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm sinh viên hoặc bạn không được phân công theo dõi nhóm này.");

        var history = await db.TopicAssignments.AsNoTracking().Where(a => a.StudentGroupId == groupId)
            .OrderByDescending(a => a.AssignedAt).ThenByDescending(a => a.Id)
            .Select(a => new AssignmentHistoryDto(a.Id, a.TopicId, a.Topic.Title, a.ProgressStatus, a.AssignedAt,
                a.ReservationExpiresAt, a.ReservationExpiresAt != null && a.ReservationExpiresAt <= Now,
                a.UnassignedAt, a.UnassignedById == null ? null : db.Users.Where(u => u.Id == a.UnassignedById).Select(u => u.FullName).FirstOrDefault(), a.UnassignReason,
                db.AuditLogs.Any(l => l.Action == "TOPIC_RESERVATION_EXPIRED" && l.EntityType == "TopicAssignment" && l.EntityId == a.Id.ToString()) ? "EXPIRED" :
                db.AuditLogs.Any(l => l.Action == "TOPIC_RESERVATION_RELEASED" && l.EntityType == "TopicAssignment" && l.EntityId == a.Id.ToString()) ? "MANUAL" : null))
            .ToListAsync(ct);

        var activeId = history.FirstOrDefault(h => h.UnassignedAt == null)?.AssignmentId;
        var progress = activeId is null
            ? []
            : await db.ProgressUpdates.AsNoTracking().Where(p => p.AssignmentId == activeId)
                .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
                .Select(p => new ProgressUpdateDto(p.Id, p.Status, p.Content,
                    db.Users.Where(u => u.Id == p.CreatedById).Select(u => u.FullName).FirstOrDefault() ?? "", p.CreatedAt))
                .ToListAsync(ct);

        return new StudentGroupDetailDto(summary[0], history, progress);
    }

    public async Task<ProgressUpdateDto> AddProgressAsync(int groupId, AddProgressRequest r, CancellationToken ct = default)
    {
        var content = r.Content?.Trim() ?? string.Empty;
        if (content.Length is < 1 or > 4000)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Nội dung cập nhật phải có từ 1 đến 4000 ký tự.");
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var assignment = await db.TopicAssignments.Where(a => a.StudentGroupId == groupId && a.UnassignedAt == null)
            .Select(a => new { a.Id, a.Topic.LecturerGroupId }).SingleOrDefaultAsync(ct);
        if (assignment is null)
            throw AppException.NotFound(ErrorCodes.NotFound, "Nhóm sinh viên này chưa có chủ đề đang thực hiện.");

        var acc = await access.ForGroupAsync(assignment.LecturerGroupId, ct);
        acc.RequireUpdateProgress(assignment.LecturerGroupId);

        var seed = await db.TopicAssignments.AsNoTracking().Where(a => a.Id == assignment.Id)
            .Select(a => new { a.ClassId, a.TopicId }).SingleAsync(ct);
        var lockedClass = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={seed.ClassId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicClasses.SingleAsync(c => c.Id == seed.ClassId, ct);
        var lockedTopic = db.Database.IsRelational()
            ? await db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id`={seed.TopicId} FOR UPDATE").SingleAsync(ct)
            : await db.Topics.SingleAsync(t => t.Id == seed.TopicId, ct);
        _ = db.Database.IsRelational()
            ? await db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id`={groupId} FOR UPDATE").SingleAsync(ct)
            : await db.StudentGroups.SingleAsync(g => g.Id == groupId, ct);
        var lockedAssignment = db.Database.IsRelational()
            ? await db.TopicAssignments.FromSqlInterpolated($"SELECT * FROM `topic_assignments` WHERE `id`={assignment.Id} FOR UPDATE").SingleAsync(ct)
            : await db.TopicAssignments.SingleAsync(a => a.Id == assignment.Id, ct);
        if (lockedAssignment.UnassignedAt is not null || lockedAssignment.StudentGroupId != groupId)
            throw AppException.Conflict(ErrorCodes.ConcurrencyConflict, "Assignment vừa được thay đổi. Vui lòng tải lại.");
        if (lockedAssignment.ProgressStatus == ProgressStatus.NotStarted)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Chỉ Leader sinh viên được bắt đầu assignment.");
        if (r.ExpectedCurrentStatus is { } expected && expected != lockedAssignment.ProgressStatus)
            throw AppException.Conflict(ErrorCodes.ConcurrencyConflict,
                "Trạng thái assignment đã thay đổi. Vui lòng tải lại dữ liệu.");
        if (lockedAssignment.ProgressStatus == ProgressStatus.Completed)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Assignment đã hoàn thành và không nhận cập nhật mới.");

        var callerActive = await db.Users.AnyAsync(u => u.Id == user.UserId
            && u.IsActive && u.Role == UserRole.Lecturer, ct);
        var activeGroupMember = lockedTopic.LecturerGroupId == assignment.LecturerGroupId
            && await db.LecturerGroups.AnyAsync(g => g.Id == lockedTopic.LecturerGroupId && g.IsActive
                && g.Members.Any(m => m.LecturerId == user.UserId
                    && m.Lecturer.User.IsActive && m.Lecturer.User.Role == UserRole.Lecturer), ct);
        var isMain = callerActive && lockedClass.MainLecturerId == user.UserId;
        var isValidSupervisor = callerActive && activeGroupMember
            && lockedTopic.SupervisorLecturerId == user.UserId;
        var canAddNote = isMain || activeGroupMember;
        var requestedStatus = r.NewStatus ?? r.Status;
        var changesStatus = requestedStatus is { } target && target != lockedAssignment.ProgressStatus;
        if (requestedStatus == ProgressStatus.NotStarted)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Không thể chuyển assignment về NOT_STARTED.");

        if (!canAddNote)
            throw AppException.Forbidden(ErrorCodes.Forbidden,
                "Bạn không còn được phân công cập nhật tiến độ của chủ đề này.");
        if (changesStatus)
        {
            if (r.ExpectedCurrentStatus is null)
                throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                    "Cần gửi expectedCurrentStatus khi chuyển trạng thái.");
            if (!isMain && !isValidSupervisor)
                throw AppException.Forbidden(ErrorCodes.Forbidden,
                    "Chỉ giảng viên chính hoặc giảng viên hướng dẫn hợp lệ được chuyển trạng thái.");
            if (!ProgressTransitionRules.CanTransition(lockedAssignment.ProgressStatus, requestedStatus!.Value))
                throw AppException.Conflict(ErrorCodes.InvalidState,
                    $"Không thể chuyển từ {lockedAssignment.ProgressStatus} sang {requestedStatus.Value}.");
        }

        var now = Now;
        var previousStatus = lockedAssignment.ProgressStatus;
        var effectiveStatus = changesStatus ? requestedStatus!.Value : previousStatus;
        var update = new ProgressUpdate
        {
            AssignmentId = assignment.Id, Status = effectiveStatus, Content = content, CreatedById = user.UserId, CreatedAt = now
        };
        db.ProgressUpdates.Add(update);

        if (changesStatus)
        {
            lockedAssignment.ProgressStatus = effectiveStatus;
            var action = effectiveStatus switch
            {
                ProgressStatus.Suspended => "ASSIGNMENT_SUSPENDED",
                ProgressStatus.InProgress => "ASSIGNMENT_RESUMED",
                ProgressStatus.Completed => "ASSIGNMENT_COMPLETED",
                _ => throw new InvalidOperationException("Unsupported progress transition")
            };
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = user.UserId, Action = action, EntityType = "TopicAssignment",
                EntityId = lockedAssignment.Id.ToString(), CreatedAt = now,
                Details = JsonSerializer.Serialize(new { groupId, previousStatus, newStatus = effectiveStatus, content })
            });
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        await NotifyProgressToStudentsAsync(groupId, assignment.Id, content, effectiveStatus, changesStatus, now, ct);

        return new ProgressUpdateDto(update.Id, update.Status, update.Content,
            db.Users.AsNoTracking().Where(u => u.Id == user.UserId).Select(u => u.FullName).FirstOrDefault() ?? "", now);
    }

    public async Task<StudentGroupDto> UnassignAsync(int groupId, UnassignTopicRequest r, CancellationToken ct = default)
    {
        var reason = r.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 1 or > 1000)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Vui lòng nhập lý do giải phóng từ 1 đến 1000 ký tự.",
                new Dictionary<string, string[]> { ["reason"] = ["Lý do sau khi loại bỏ khoảng trắng phải có từ 1 đến 1000 ký tự."] });

        var seed = await db.TopicAssignments.AsNoTracking()
            .Where(a => a.StudentGroupId == groupId)
            .OrderByDescending(a => a.AssignedAt).ThenByDescending(a => a.Id)
            .Select(a => new { a.Id, a.ClassId, a.TopicId }).FirstOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Nhóm sinh viên này chưa có lịch sử phân công chủ đề.");
        var acc = await access.ForClassAsync(seed.ClassId, ct);
        if (!acc.IsMain)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm sinh viên hoặc bạn không phải giảng viên phụ trách chính của lớp.");

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={seed.ClassId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicClasses.SingleAsync(c => c.Id == seed.ClassId, ct);
        var topic = db.Database.IsRelational()
            ? await db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id`={seed.TopicId} FOR UPDATE").SingleAsync(ct)
            : await db.Topics.SingleAsync(t => t.Id == seed.TopicId, ct);
        var actorActive = db.Database.IsRelational()
            ? await db.Users.FromSqlInterpolated($"SELECT * FROM `users` WHERE `id`={user.UserId} FOR UPDATE")
                .AnyAsync(u => u.IsActive && u.Role == UserRole.Lecturer, ct)
            : await db.Users.AnyAsync(u => u.Id == user.UserId && u.IsActive && u.Role == UserRole.Lecturer, ct);
        var group = db.Database.IsRelational()
            ? await db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id`={groupId} FOR UPDATE").SingleOrDefaultAsync(ct)
            : await db.StudentGroups.SingleOrDefaultAsync(g => g.Id == groupId, ct);
        var assignment = db.Database.IsRelational()
            ? await db.TopicAssignments.FromSqlInterpolated($"SELECT * FROM `topic_assignments` WHERE `id`={seed.Id} FOR UPDATE").SingleAsync(ct)
            : await db.TopicAssignments.SingleAsync(a => a.Id == seed.Id, ct);

        if (!actorActive || cls.MainLecturerId != user.UserId)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm sinh viên hoặc bạn không phải giảng viên phụ trách chính đang hoạt động của lớp.");
        if (!ClassStatusRules.CanReleaseReservation(cls.Status) || group is null || group.ClassId != cls.Id || group.Status != StudentGroupStatus.Active
            || assignment.ClassId != cls.Id || assignment.TopicId != topic.Id || assignment.StudentGroupId != groupId
            || assignment.UnassignedAt is not null || assignment.ProgressStatus != ProgressStatus.NotStarted)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Chỉ có thể giải phóng assignment còn hiệu lực, chưa bắt đầu, của nhóm đang hoạt động trong lớp đang mở.");
        if (assignment.ReservationExpiresAt is { } expiresAt && Now >= expiresAt)
            throw AppException.Conflict(ErrorCodes.ReservationExpired,
                "Thời hạn giữ chỗ đã hết; tác vụ nền sẽ giải phóng theo loại EXPIRED.");

        var now = Now;
        assignment.UnassignedById = user.UserId;
        assignment.UnassignedAt = now;
        assignment.UnassignReason = reason;
        group.Status = StudentGroupStatus.Disbanded;
        group.DisbandedAt = now;

        var memberships = await db.StudentGroupMembers
            .Where(m => m.GroupId == groupId && m.LeftAt == null).OrderBy(m => m.Id).ToListAsync(ct);
        foreach (var membership in memberships)
        {
            membership.LeftAt = now;
            membership.LeaveReason = MemberLeaveReason.Disbanded;
        }

        var invitations = await db.StudentGroupInvitations
            .Where(i => i.GroupId == groupId && i.Status == InvitationStatus.Pending).OrderBy(i => i.Id).ToListAsync(ct);
        foreach (var invitation in invitations)
        {
            invitation.Status = InvitationStatus.Cancelled;
            invitation.RespondedAt = now;
        }

        var pendingGroupRequests = await db.TopicRequests
            .Where(q => q.StudentGroupId == groupId && q.Status == RequestStatus.Pending).OrderBy(q => q.Id).ToListAsync(ct);
        foreach (var request in pendingGroupRequests)
        {
            request.Status = RequestStatus.Cancelled;
            request.ClosedReason = RequestClosedReason.GroupDisbanded;
            request.ClosedAt = now;
            request.ReviewNote = "Nhóm sinh viên đã bị giải tán khi giải phóng chủ đề đang giữ.";
        }

        var hiddenRequestCount = 0;
        if (topic.Source == TopicSource.Proposal)
        {
            topic.Status = TopicStatus.Hidden;
            topic.RegistrationStatus = TopicRegistrationStatus.Locked;
            var topicPending = await db.TopicRequests.Where(q => q.TopicId == topic.Id && q.Status == RequestStatus.Pending
                    && (q.StudentGroupId == null || q.StudentGroupId != groupId))
                .OrderBy(q => q.Id).ToListAsync(ct);
            foreach (var request in topicPending)
            {
                request.Status = RequestStatus.Rejected;
                request.ClosedReason = RequestClosedReason.TopicHidden;
                request.ClosedAt = now;
                request.ReviewNote = "Chủ đề đề xuất đã bị ẩn sau khi giải phóng chỗ.";
            }
            hiddenRequestCount = topicPending.Count;
            var pendingGroupIds = topicPending.Where(q => q.StudentGroupId.HasValue)
                .Select(q => q.StudentGroupId!.Value).Distinct().ToList();
            var pendingRecipients = pendingGroupIds.Count == 0
                ? []
                : await db.StudentGroupMembers.Where(m => pendingGroupIds.Contains(m.GroupId) && m.LeftAt == null)
                    .Select(m => m.StudentId).Distinct().ToListAsync(ct);
            pendingRecipients.AddRange(topicPending.Where(q => !q.StudentGroupId.HasValue).Select(q => q.SubmittedById));
            foreach (var studentId in pendingRecipients.Distinct())
                Notify(studentId, "REQUEST_REJECTED_TOPIC_HIDDEN", "Yêu cầu đăng ký chủ đề bị từ chối",
                    $"Chủ đề \"{topic.Title}\" đã bị ẩn sau khi giải phóng chỗ nên yêu cầu của bạn bị từ chối.");
        }

        foreach (var studentId in memberships.Select(m => m.StudentId).Distinct())
            Notify(studentId, "TOPIC_RESERVATION_RELEASED", "Chủ đề giữ chỗ đã được giải phóng",
                $"Giảng viên phụ trách chính đã giải phóng chủ đề \"{topic.Title}\" và giải tán nhóm. Lý do: {reason}");
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.UserId, Action = "TOPIC_RESERVATION_RELEASED",
            EntityType = "TopicAssignment", EntityId = assignment.Id.ToString(),
            Details = JsonSerializer.Serialize(new
            {
                assignmentId = assignment.Id, topicId = topic.Id, groupId,
                endedMemberships = memberships.Count, cancelledInvitations = invitations.Count,
                cancelledGroupRequests = pendingGroupRequests.Count, rejectedTopicRequests = hiddenRequestCount
            }),
            CreatedAt = now
        });

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return (await ProjectSummaryAsync([groupId], acc, ct))[0];
    }

    // ---------- Hỗ trợ ----------
    public async Task<ExtendReservationResult> ExtendReservationAsync(int groupId, ExtendReservationRequest r, CancellationToken ct = default)
    {
        var reason = r.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 1 or > 1000)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Vui lòng nhập lý do gia hạn từ 1 đến 1000 ký tự.",
                new Dictionary<string, string[]> { ["reason"] = ["Lý do sau khi loại bỏ khoảng trắng phải có từ 1 đến 1000 ký tự."] });
        var rawDeadline = r.NewExpiresAt?.Trim() ?? string.Empty;
        if (!Regex.IsMatch(rawDeadline, @"(Z|[+-]\d{2}:\d{2})$", RegexOptions.IgnoreCase)
            || !DateTimeOffset.TryParse(rawDeadline, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind, out var parsedDeadline))
            throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                "Hạn giữ chỗ mới phải là thời gian ISO-8601 có múi giờ rõ ràng.",
                new Dictionary<string, string[]> { ["newExpiresAt"] = ["Dùng định dạng ISO-8601 kết thúc bằng Z hoặc offset, ví dụ 2026-11-15T08:00:00+07:00."] });
        // MySQL datetime(6) chỉ lưu đến microsecond. Chuẩn hóa trước khi so sánh để không báo thành công
        // cho một giá trị tăng vài tick nhưng cuối cùng vẫn được lưu bằng đúng deadline cũ.
        var parsedUtc = parsedDeadline.UtcDateTime;
        var newDeadline = new DateTime(parsedUtc.Ticks - parsedUtc.Ticks % 10, DateTimeKind.Utc);

        var seed = await db.TopicAssignments.AsNoTracking()
            .Where(a => a.StudentGroupId == groupId)
            .OrderByDescending(a => a.AssignedAt).ThenByDescending(a => a.Id)
            .Select(a => new { a.Id, a.ClassId, a.TopicId }).FirstOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Nhóm sinh viên này chưa có lịch sử phân công chủ đề.");
        var acc = await access.ForClassAsync(seed.ClassId, ct);
        if (!acc.IsMain)
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy nhóm sinh viên hoặc bạn không phải giảng viên phụ trách chính của lớp.");

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={seed.ClassId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicClasses.SingleAsync(c => c.Id == seed.ClassId, ct);
        _ = db.Database.IsRelational()
            ? await db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id`={seed.TopicId} FOR UPDATE").SingleAsync(ct)
            : await db.Topics.SingleAsync(t => t.Id == seed.TopicId, ct);
        var actorActive = db.Database.IsRelational()
            ? await db.Users.FromSqlInterpolated($"SELECT * FROM `users` WHERE `id`={user.UserId} FOR UPDATE")
                .AnyAsync(u => u.IsActive && u.Role == UserRole.Lecturer, ct)
            : await db.Users.AnyAsync(u => u.Id == user.UserId && u.IsActive && u.Role == UserRole.Lecturer, ct);
        var group = db.Database.IsRelational()
            ? await db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id`={groupId} FOR UPDATE").SingleOrDefaultAsync(ct)
            : await db.StudentGroups.SingleOrDefaultAsync(g => g.Id == groupId, ct);
        var assignment = db.Database.IsRelational()
            ? await db.TopicAssignments.FromSqlInterpolated($"SELECT * FROM `topic_assignments` WHERE `id`={seed.Id} FOR UPDATE").SingleAsync(ct)
            : await db.TopicAssignments.SingleAsync(a => a.Id == seed.Id, ct);

        if (!actorActive || cls.MainLecturerId != user.UserId)
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy nhóm sinh viên hoặc bạn không phải giảng viên phụ trách chính đang hoạt động của lớp.");
        if (!ClassStatusRules.CanExtendReservation(cls.Status) || group is null || group.ClassId != cls.Id || group.Status != StudentGroupStatus.Active
            || assignment.ClassId != cls.Id || assignment.StudentGroupId != groupId
            || assignment.UnassignedAt is not null || assignment.ProgressStatus != ProgressStatus.NotStarted)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Chỉ có thể gia hạn assignment còn hiệu lực, chưa bắt đầu, của nhóm đang hoạt động trong lớp đang mở.");
        if (assignment.ReservationExpiresAt is not { } previousDeadline)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Assignment này không có thời hạn giữ chỗ để gia hạn.");
        var now = Now;
        if (now >= previousDeadline)
            throw AppException.Conflict(ErrorCodes.ReservationExpired, "Thời hạn giữ chỗ đã hết và không thể gia hạn.");
        if (newDeadline <= previousDeadline)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Hạn mới phải lớn hơn hạn giữ chỗ hiện tại.",
                new Dictionary<string, string[]> { ["newExpiresAt"] = ["Hạn mới phải lớn hơn hạn giữ chỗ hiện tại."] });
        var maximumDeadline = assignment.AssignedAt.AddHours(MaximumReservationHours);
        if (newDeadline > maximumDeadline)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                $"Hạn mới không được vượt quá {MaximumReservationHours} giờ kể từ lúc duyệt.",
                new Dictionary<string, string[]> { ["newExpiresAt"] = [$"Hạn tối đa là {maximumDeadline:O}."] });

        assignment.ReservationExpiresAt = newDeadline;
        var members = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.GroupId == groupId && m.LeftAt == null).Select(m => m.StudentId).Distinct().ToListAsync(ct);
        foreach (var studentId in members)
            Notify(studentId, "TOPIC_RESERVATION_EXTENDED", "Thời hạn giữ chỗ đã được gia hạn",
                $"Thời hạn giữ chỗ của nhóm đã được gia hạn đến {newDeadline:O}. Lý do: {reason}");
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.UserId, Action = "TOPIC_RESERVATION_EXTENDED",
            EntityType = "TopicAssignment", EntityId = assignment.Id.ToString(),
            Details = JsonSerializer.Serialize(new { assignmentId = assignment.Id, groupId, previousExpiresAt = previousDeadline, newExpiresAt = newDeadline, reason }),
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new ExtendReservationResult(assignment.Id, previousDeadline, newDeadline, reason);
    }

    private void Notify(int userId, string type, string title, string content) =>
        db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Content = content, CreatedAt = Now });

    private async Task NotifyProgressToStudentsAsync(int groupId, int assignmentId, string content, ProgressStatus status, bool changesStatus, DateTime createdAt, CancellationToken ct)
    {
        try
        {
            var ids = await db.StudentGroupMembers.AsNoTracking().Where(m => m.GroupId == groupId && m.LeftAt == null
                && m.ClassStudent.RemovedAt == null && m.ClassStudent.Student.User.IsActive
                && m.ClassStudent.Student.User.Role == UserRole.Student).Select(m => m.StudentId).ToListAsync(ct);
            var type = changesStatus ? status switch
            {
                ProgressStatus.Suspended => "ASSIGNMENT_SUSPENDED",
                ProgressStatus.InProgress => "ASSIGNMENT_RESUMED",
                ProgressStatus.Completed => "ASSIGNMENT_COMPLETED",
                _ => "PROGRESS_UPDATED"
            } : "PROGRESS_UPDATED";
            var title = changesStatus ? status switch
            {
                ProgressStatus.Suspended => "Assignment đã tạm dừng",
                ProgressStatus.InProgress => "Assignment đã tiếp tục",
                ProgressStatus.Completed => "Assignment đã hoàn thành",
                _ => "Cập nhật tiến độ"
            } : "Cập nhật tiến độ";
            var link = $"/student/classes/{(await db.StudentGroups.Where(g => g.Id == groupId).Select(g => g.ClassId).SingleAsync(ct))}/my-group?tab=progress&assignmentId={assignmentId}";
            var existing = await db.Notifications.Where(n => ids.Contains(n.UserId) && n.Type == type && n.Link == link).Select(n => n.UserId).ToListAsync(ct);
            foreach (var id in ids.Except(existing)) db.Notifications.Add(new Notification { UserId = id, Type = type, Title = title, Content = $"Giảng viên vừa cập nhật tiến độ chủ đề của nhóm bạn: {content}", Link = link, CreatedAt = createdAt });
            if (ids.Except(existing).Any()) await db.SaveChangesAsync(ct);
        }
        catch (Exception) { foreach (var entry in db.ChangeTracker.Entries<Notification>().Where(e => e.State == EntityState.Added)) entry.State = EntityState.Detached; }
    }

    private async Task<List<StudentGroupDto>> ProjectSummaryAsync(List<int> ids, ClassAccess acc, CancellationToken ct)
    {
        var groups = await db.StudentGroups.AsNoTracking().Where(g => ids.Contains(g.Id))
            .OrderByDescending(g => g.CreatedAt).ThenByDescending(g => g.Id)
            .Select(g => new { g.Id, g.ClassId, g.Name, g.Status, g.CreatedAt }).ToListAsync(ct);

        var members = await db.StudentGroupMembers.AsNoTracking().Where(m => ids.Contains(m.GroupId) && m.LeftAt == null)
            .OrderBy(m => m.JoinedAt).Select(m => new
            {
                m.GroupId,
                Dto = new StudentMemberDto(m.StudentId, m.ClassStudent.Student.User.FullName, m.ClassStudent.Student.StudentCode,
                    m.Group.LeaderStudentId == m.StudentId)
            }).ToListAsync(ct);
        var membersByGroup = members.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.Select(x => x.Dto).ToList());

        var topics = await db.TopicAssignments.AsNoTracking().Where(a => ids.Contains(a.StudentGroupId) && a.UnassignedAt == null)
            .Select(a => new
            {
                a.StudentGroupId,
                Dto = new CurrentTopicDto(a.Id, a.TopicId, a.Topic.Title, a.Topic.LecturerGroupId, a.Topic.LecturerGroup.Name,
                    a.ProgressStatus, a.AssignedAt, a.ReservationExpiresAt,
                    a.ReservationExpiresAt != null && a.ReservationExpiresAt <= Now),
                CanTransition = acc.IsMain || (a.Topic.SupervisorLecturerId == user.UserId
                    && a.Topic.LecturerGroup.IsActive
                    && a.Topic.LecturerGroup.Members.Any(m => m.LecturerId == user.UserId
                        && m.Lecturer.User.IsActive && m.Lecturer.User.Role == UserRole.Lecturer))
            }).ToListAsync(ct);
        var topicByGroup = topics.ToDictionary(t => t.StudentGroupId);

        var pendingCounts = await db.TopicRequests.AsNoTracking()
            .Where(r => r.StudentGroupId.HasValue && ids.Contains(r.StudentGroupId.Value) && r.Status == RequestStatus.Pending)
            .GroupBy(r => r.StudentGroupId!.Value).Select(g => new { GroupId = g.Key, Count = g.Count() }).ToListAsync(ct);
        var pendingByGroup = pendingCounts.ToDictionary(p => p.GroupId, p => p.Count);

        return groups.Select(g =>
        {
            var topicRow = topicByGroup.GetValueOrDefault(g.Id);
            var topic = topicRow?.Dto;
            return new StudentGroupDto(g.Id, g.ClassId, g.Name, g.Status, pendingByGroup.GetValueOrDefault(g.Id, 0), g.CreatedAt)
            {
                Members = membersByGroup.GetValueOrDefault(g.Id) ?? [],
                Topic = topic,
                CanUpdateProgress = topic is not null && acc.CanUpdateProgress(topic.LecturerGroupId)
                    && ProgressTransitionRules.CanAddNote(topic.ProgressStatus),
                CanAddProgressUpdate = topic is not null && acc.CanUpdateProgress(topic.LecturerGroupId)
                    && ProgressTransitionRules.CanAddNote(topic.ProgressStatus),
                AllowedProgressTransitions = topic is null || topicRow?.CanTransition != true
                    ? [] : ProgressTransitionRules.AllowedTransitions(topic.ProgressStatus),
                CanUnassign = topic is not null && g.Status == StudentGroupStatus.Active
                    && ClassStatusRules.CanReleaseReservation(acc.Status) && acc.IsMain
                    && topic.ProgressStatus == ProgressStatus.NotStarted && !topic.IsReservationExpired
            };
        }).ToList();
    }
}
