using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Teaching;

public interface IStudentGroupService
{
    Task<PagedResult<StudentGroupDto>> ListAsync(int classId, StudentGroupListQuery q, CancellationToken ct = default);
    Task<StudentGroupDetailDto> GetAsync(int groupId, CancellationToken ct = default);
    Task<ProgressUpdateDto> AddProgressAsync(int groupId, AddProgressRequest r, CancellationToken ct = default);
    Task<StudentGroupDto> UnassignAsync(int groupId, UnassignTopicRequest r, CancellationToken ct = default);
}

/// <summary>
/// Giảng viên theo dõi nhóm sinh viên và cập nhật tiến độ. Nhóm sinh viên (cấp 4) KHÁC nhóm giảng viên (cấp 2).
/// </summary>
public sealed class StudentGroupService(AppDbContext db, ICurrentUser user, ILecturerAccess access, TimeProvider clock) : IStudentGroupService
{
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
                a.UnassignedAt, a.UnassignedById == null ? null : db.Users.Where(u => u.Id == a.UnassignedById).Select(u => u.FullName).FirstOrDefault(), a.UnassignReason))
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
        var assignment = await db.TopicAssignments.Where(a => a.StudentGroupId == groupId && a.UnassignedAt == null)
            .Select(a => new { a.Id, a.Topic.LecturerGroupId }).SingleOrDefaultAsync(ct);
        if (assignment is null)
            throw AppException.NotFound(ErrorCodes.NotFound, "Nhóm sinh viên này chưa có chủ đề đang thực hiện.");

        var acc = await access.ForGroupAsync(assignment.LecturerGroupId, ct);
        acc.RequireUpdateProgress(assignment.LecturerGroupId);

        var now = Now;
        var update = new ProgressUpdate
        {
            AssignmentId = assignment.Id, Status = r.Status, Content = r.Content.Trim(), CreatedById = user.UserId, CreatedAt = now
        };
        db.ProgressUpdates.Add(update);

        var asmt = await db.TopicAssignments.SingleAsync(a => a.Id == assignment.Id, ct);
        asmt.ProgressStatus = r.Status;
        await db.SaveChangesAsync(ct);

        var members = await db.StudentGroupMembers.AsNoTracking().Where(m => m.GroupId == groupId && m.LeftAt == null)
            .Select(m => m.StudentId).ToListAsync(ct);
        foreach (var studentId in members)
            Notify(studentId, "PROGRESS_UPDATED", "Cập nhật tiến độ", $"Giảng viên vừa cập nhật tiến độ chủ đề của nhóm bạn: {r.Content.Trim()}");
        await db.SaveChangesAsync(ct);

        return new ProgressUpdateDto(update.Id, update.Status, update.Content,
            db.Users.AsNoTracking().Where(u => u.Id == user.UserId).Select(u => u.FullName).FirstOrDefault() ?? "", now);
    }

    public async Task<StudentGroupDto> UnassignAsync(int groupId, UnassignTopicRequest r, CancellationToken ct = default)
    {
        var assignment = await db.TopicAssignments.Where(a => a.StudentGroupId == groupId && a.UnassignedAt == null)
            .Select(a => new { a.Id, a.Topic.LecturerGroupId, a.Topic.Title }).SingleOrDefaultAsync(ct);
        if (assignment is null)
            throw AppException.NotFound(ErrorCodes.NotFound, "Nhóm sinh viên này chưa có chủ đề đang thực hiện.");

        var acc = await access.ForGroupAsync(assignment.LecturerGroupId, ct);
        acc.RequireReview(assignment.LecturerGroupId);
        acc.RequireNotClosed("gỡ chủ đề khỏi nhóm sinh viên");

        var asmt = await db.TopicAssignments.SingleAsync(a => a.Id == assignment.Id, ct);
        asmt.UnassignedById = user.UserId;
        asmt.UnassignedAt = Now;
        asmt.UnassignReason = r.Reason.Trim();

        var members = await db.StudentGroupMembers.AsNoTracking().Where(m => m.GroupId == groupId && m.LeftAt == null)
            .Select(m => m.StudentId).ToListAsync(ct);
        foreach (var studentId in members)
            Notify(studentId, "TOPIC_UNASSIGNED", "Chủ đề bị gỡ khỏi nhóm",
                $"Giảng viên đã gỡ chủ đề \"{assignment.Title}\" khỏi nhóm bạn. Lý do: {asmt.UnassignReason}");
        await db.SaveChangesAsync(ct);

        return (await ProjectSummaryAsync([groupId], acc, ct))[0];
    }

    // ---------- Hỗ trợ ----------
    private void Notify(int userId, string type, string title, string content) =>
        db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Content = content, CreatedAt = Now });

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
                    a.ProgressStatus, a.AssignedAt)
            }).ToListAsync(ct);
        var topicByGroup = topics.ToDictionary(t => t.StudentGroupId, t => t.Dto);

        var pendingCounts = await db.TopicRequests.AsNoTracking()
            .Where(r => ids.Contains(r.StudentGroupId) && r.Status == RequestStatus.Pending)
            .GroupBy(r => r.StudentGroupId).Select(g => new { GroupId = g.Key, Count = g.Count() }).ToListAsync(ct);
        var pendingByGroup = pendingCounts.ToDictionary(p => p.GroupId, p => p.Count);

        return groups.Select(g =>
        {
            var topic = topicByGroup.GetValueOrDefault(g.Id);
            return new StudentGroupDto(g.Id, g.ClassId, g.Name, g.Status, pendingByGroup.GetValueOrDefault(g.Id, 0), g.CreatedAt)
            {
                Members = membersByGroup.GetValueOrDefault(g.Id) ?? [],
                Topic = topic,
                CanUpdateProgress = topic is not null && acc.CanUpdateProgress(topic.LecturerGroupId),
                CanUnassign = topic is not null && !acc.IsClosed && acc.CanReview(topic.LecturerGroupId)
            };
        }).ToList();
    }
}
