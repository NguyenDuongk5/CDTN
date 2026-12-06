using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Teaching;

public interface ITopicService
{
    Task<PagedResult<TopicDto>> ListAsync(int classId, TopicListQuery q, CancellationToken ct = default);
    Task<TopicDto> GetAsync(int topicId, CancellationToken ct = default);
    Task<TopicDto> CreateAsync(int groupId, TopicUpsertRequest r, CancellationToken ct = default);
    Task<TopicDto> UpdateAsync(int topicId, TopicUpsertRequest r, CancellationToken ct = default);
    Task<HideTopicResult> SetStatusAsync(int topicId, TopicStatus status, CancellationToken ct = default);
    Task DeleteAsync(int topicId, CancellationToken ct = default);
}

/// <summary>
/// Chủ đề chính thức (cấp 3) thuộc một nhóm giảng viên. Đề xuất của sinh viên KHÔNG nằm ở đây
/// cho đến khi được duyệt (bảng topic_requests).
/// </summary>
public sealed class TopicService(AppDbContext db, ICurrentUser user, ILecturerAccess access, TimeProvider clock) : ITopicService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<TopicDto>> ListAsync(int classId, TopicListQuery q, CancellationToken ct = default)
    {
        var acc = await access.ForClassAsync(classId, ct);
        var query = db.Topics.AsNoTracking().Where(t => t.ClassId == classId);

        // Giảng viên hỗ trợ/trưởng nhóm chỉ thấy chủ đề của nhóm mình; giảng viên phụ trách chính thấy cả lớp.
        if (!acc.IsMain)
        {
            var mine = acc.GroupRoles.Keys.ToList();
            query = query.Where(t => mine.Contains(t.LecturerGroupId));
        }
        if (q.GroupId is { } gid) query = query.Where(t => t.LecturerGroupId == gid);
        if (q.Status is { } st) query = query.Where(t => t.Status == st);
        if (q.Difficulty is { } d) query = query.Where(t => t.Difficulty == d);
        if (q.SafeKeyword is { } k)
            query = query.Where(t => t.Title.Contains(k) || (t.Technologies != null && t.Technologies.Contains(k))
                                     || (t.Field != null && t.Field.Contains(k)));

        var total = await query.CountAsync(ct);
        var items = await Project(query.OrderByDescending(t => t.UpdatedAt).ThenByDescending(t => t.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)).ToListAsync(ct);
        return new PagedResult<TopicDto>(items.Select(i => i.ToDto(acc)).ToList(), total, q.SafePage, q.SafePageSize);
    }

    public async Task<TopicDto> GetAsync(int topicId, CancellationToken ct = default)
    {
        var acc = await access.ForTopicAsync(topicId, ct);
        var row = await Project(db.Topics.AsNoTracking().Where(t => t.Id == topicId)).SingleAsync(ct);
        // Giảng viên chỉ xem chủ đề của nhóm mình (trừ giảng viên phụ trách chính).
        if (!acc.IsMain && !acc.IsMemberOf(row.LecturerGroupId))
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề hoặc bạn không thuộc nhóm giảng viên của chủ đề này.");
        return row.ToDto(acc);
    }

    public async Task<TopicDto> CreateAsync(int groupId, TopicUpsertRequest r, CancellationToken ct = default)
    {
        var acc = await access.ForGroupAsync(groupId, ct);
        acc.RequireEditTopics(groupId);
        acc.RequireNotClosed("tạo chủ đề");

        var group = await db.LecturerGroups.AsNoTracking().SingleAsync(g => g.Id == groupId, ct);
        if (!group.IsActive)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm giảng viên đang bị tắt nên không thể tạo chủ đề mới.");

        var validated = await TopicConfigurationRules.ValidateAsync(db, groupId, r, ct: ct);
        await EnsureTitleFreeAsync(groupId, validated.Title, null, ct);

        var topic = new Topic
        {
            ClassId = group.ClassId, LecturerGroupId = groupId, Source = TopicSource.Lecturer,
            Status = TopicStatus.Draft, CreatedById = user.UserId
        };
        Apply(topic, r, validated);
        db.Topics.Add(topic);
        await db.SaveChangesAsync(ct);
        return await GetAsync(topic.Id, ct);
    }

    public async Task<TopicDto> UpdateAsync(int topicId, TopicUpsertRequest r, CancellationToken ct = default)
    {
        var topic = await db.Topics.SingleOrDefaultAsync(t => t.Id == topicId, ct)
                    ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề.");
        var acc = await access.ForTopicAsync(topicId, ct);
        acc.RequireEditTopics(topic.LecturerGroupId);
        acc.RequireNotClosed("sửa chủ đề");

        var validated = await TopicConfigurationRules.ValidateAsync(db, topic.LecturerGroupId, r, topicId, ct);
        await EnsureTitleFreeAsync(topic.LecturerGroupId, validated.Title, topicId, ct);
        Apply(topic, r, validated);

        // Chủ đề đã có nhóm thực hiện: vẫn được sửa, nhưng phải báo cho các thành viên nhóm.
        var members = await ActiveStudentIdsAsync(topicId, ct);
        foreach (var studentId in members)
            Notify(studentId, "TOPIC_UPDATED", "Chủ đề của nhóm bạn đã được cập nhật",
                $"Giảng viên vừa cập nhật nội dung chủ đề \"{validated.Title}\". Vui lòng xem lại chi tiết.");

        await db.SaveChangesAsync(ct);
        return await GetAsync(topicId, ct);
    }

    public async Task<HideTopicResult> SetStatusAsync(int topicId, TopicStatus status, CancellationToken ct = default)
    {
        if (status == TopicStatus.Draft)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Chỉ có thể công bố hoặc ẩn chủ đề.",
                new Dictionary<string, string[]> { ["status"] = ["Trạng thái không hợp lệ."] });

        var topic = await db.Topics.SingleOrDefaultAsync(t => t.Id == topicId, ct)
                    ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề.");
        var acc = await access.ForTopicAsync(topicId, ct);
        acc.RequireEditTopics(topic.LecturerGroupId);
        acc.RequireNotClosed("thay đổi trạng thái chủ đề");

        var rejected = 0;
        if (topic.Status != status)
        {
            if (status == TopicStatus.Published)
            {
                // Legacy vẫn đọc được nhưng phải hoàn thiện cấu hình trước khi công bố lại.
                await TopicConfigurationRules.ValidateAsync(
                    db, topic.LecturerGroupId, TopicConfigurationRules.From(topic), topic.Id, ct);
                var active = await db.LecturerGroups.AsNoTracking().AnyAsync(g => g.Id == topic.LecturerGroupId && g.IsActive, ct);
                if (!active)
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm giảng viên đang bị tắt nên không thể công bố chủ đề.");
            }
            else
            {
                // Không ẩn chủ đề đang có nhóm thực hiện: phải gỡ nhóm khỏi chủ đề trước (cần lý do và lưu lịch sử).
                if (await db.TopicAssignments.AnyAsync(a => a.TopicId == topicId && a.UnassignedAt == null, ct))
                    throw AppException.Conflict(ErrorCodes.InUse, "Chủ đề đang có nhóm sinh viên thực hiện nên không thể ẩn. Hãy gỡ nhóm khỏi chủ đề trước.");
                rejected = await RejectPendingAsync(topic, ct);
            }
            topic.Status = status;
            await db.SaveChangesAsync(ct);
        }
        return new HideTopicResult(await GetAsync(topicId, ct), rejected);
    }

    public async Task DeleteAsync(int topicId, CancellationToken ct = default)
    {
        var topic = await db.Topics.SingleOrDefaultAsync(t => t.Id == topicId, ct)
                    ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề.");
        var acc = await access.ForTopicAsync(topicId, ct);
        acc.RequireEditTopics(topic.LecturerGroupId);
        acc.RequireNotClosed("xóa chủ đề");

        // Chủ đề đã có yêu cầu hoặc lịch sử thực hiện thì không xóa cứng; chỉ được ẩn.
        if (await db.TopicRequests.AnyAsync(r => r.TopicId == topicId, ct)
            || await db.TopicAssignments.AnyAsync(a => a.TopicId == topicId, ct))
            throw AppException.Conflict(ErrorCodes.InUse, "Chủ đề đã có yêu cầu hoặc lịch sử thực hiện nên không thể xóa. Bạn có thể ẩn chủ đề.");

        db.Topics.Remove(topic);
        await db.SaveChangesAsync(ct);
    }

    // ---------- Hỗ trợ ----------
    /// <summary>Từ chối mọi yêu cầu đăng ký đang chờ của chủ đề bị ẩn và báo cho các nhóm sinh viên. Gọi SaveChanges ở nơi gọi.</summary>
    private async Task<int> RejectPendingAsync(Topic topic, CancellationToken ct)
    {
        var pending = await db.TopicRequests.Where(r => r.TopicId == topic.Id && r.Status == RequestStatus.Pending).ToListAsync(ct);
        if (pending.Count == 0) return 0;

        var now = Now;
        foreach (var req in pending)
        {
            req.Status = RequestStatus.Rejected;
            req.ClosedReason = RequestClosedReason.TopicHidden;
            req.ClosedAt = now;
            req.ReviewNote = "Chủ đề đã bị giảng viên ẩn.";
        }

        var groupIds = pending.Where(r => r.StudentGroupId.HasValue)
            .Select(r => r.StudentGroupId!.Value).Distinct().ToList();
        var students = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => groupIds.Contains(m.GroupId) && m.LeftAt == null).Select(m => m.StudentId).Distinct().ToListAsync(ct);
        students.AddRange(pending.Where(r => !r.StudentGroupId.HasValue).Select(r => r.SubmittedById));
        foreach (var studentId in students.Distinct())
            Notify(studentId, "REQUEST_REJECTED_TOPIC_HIDDEN", "Yêu cầu đăng ký chủ đề bị từ chối",
                $"Chủ đề \"{topic.Title}\" đã bị giảng viên ẩn nên yêu cầu đăng ký của nhóm bạn bị từ chối. Bạn có thể chọn chủ đề khác.");
        return pending.Count;
    }

    private Task<List<int>> ActiveStudentIdsAsync(int topicId, CancellationToken ct) =>
        db.TopicAssignments.AsNoTracking().Where(a => a.TopicId == topicId && a.UnassignedAt == null)
            .SelectMany(a => a.StudentGroup.Members.Where(m => m.LeftAt == null).Select(m => m.StudentId))
            .ToListAsync(ct);

    private async Task EnsureTitleFreeAsync(int groupId, string title, int? exceptTopicId, CancellationToken ct)
    {
        // So sánh theo collation của cột (không phân biệt hoa thường, phân biệt dấu) giống ràng buộc unique.
        if (await db.Topics.AnyAsync(t => t.LecturerGroupId == groupId && t.Title == title && t.Id != exceptTopicId, ct))
            throw new AppException(409, ErrorCodes.Duplicate, "Tên chủ đề đã tồn tại trong nhóm giảng viên này.",
                new Dictionary<string, string[]> { ["title"] = ["Tên chủ đề đã tồn tại trong nhóm giảng viên này."] });
    }

    private static void Apply(Topic t, TopicUpsertRequest r, TopicConfigurationRules.Validated validated)
    {
        t.Code = validated.Code;
        t.Title = validated.Title;
        t.Description = validated.Description;
        t.Objective = validated.Objective;
        t.Requirements = Clean(r.Requirements);
        t.ExpectedOutput = Clean(r.ExpectedOutput);
        t.Technologies = Clean(r.Technologies);
        t.Field = Clean(r.Field);
        t.Difficulty = r.Difficulty;
        t.SupervisorLecturerId = validated.SupervisorLecturerId;
        t.MaxMember = validated.MaxMember;
        t.RegistrationStart = validated.RegistrationStart;
        t.RegistrationEnd = validated.RegistrationEnd;
        t.RegistrationStatus = validated.RegistrationStatus;
    }

    private void Notify(int userId, string type, string title, string content) =>
        db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Content = content, CreatedAt = Now });

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private IQueryable<TopicRow> Project(IQueryable<Topic> q) => q.Select(t => new TopicRow(
        t.Id, t.ClassId, t.LecturerGroupId, t.LecturerGroup.Name, t.Code, t.Title, t.Description, t.Objective,
        t.Requirements, t.ExpectedOutput, t.Technologies, t.Field, t.Difficulty, t.Source, t.Status,
        t.SupervisorLecturerId,
        db.Users.Where(u => u.Id == t.SupervisorLecturerId).Select(u => u.FullName).FirstOrDefault(),
        t.MaxMember, t.RegistrationStart, t.RegistrationEnd, t.RegistrationStatus,
        db.Users.Where(u => u.Id == t.CreatedById).Select(u => u.FullName).FirstOrDefault() ?? "",
        t.CreatedAt, t.UpdatedAt,
        db.TopicRequests.Count(r => r.TopicId == t.Id && r.Status == RequestStatus.Pending),
        db.TopicAssignments.Where(a => a.TopicId == t.Id && a.UnassignedAt == null).Select(a => (int?)a.StudentGroupId).FirstOrDefault(),
        db.TopicAssignments.Where(a => a.TopicId == t.Id && a.UnassignedAt == null).Select(a => a.StudentGroup.Name).FirstOrDefault()));

    private sealed record TopicRow(
        int Id, int ClassId, int LecturerGroupId, string GroupName, string? Code, string Title, string Description, string? Objective,
        string? Requirements, string? ExpectedOutput, string? Technologies, string? Field,
        TopicDifficulty Difficulty, TopicSource Source, TopicStatus Status,
        int? SupervisorLecturerId, string? SupervisorLecturerName, int? MaxMember,
        DateTime? RegistrationStart, DateTime? RegistrationEnd, TopicRegistrationStatus? RegistrationStatus,
        string CreatedByName, DateTime CreatedAt, DateTime UpdatedAt, int Pending, int? ActiveGroupId, string? ActiveGroupName)
    {
        public TopicDto ToDto(ClassAccess acc) => new(
            Id, ClassId, LecturerGroupId, GroupName, Code, Title, Description, Objective,
            Requirements, ExpectedOutput, Technologies, Field, Difficulty, Source, Status,
            SupervisorLecturerId, SupervisorLecturerName, MaxMember,
            RegistrationStart, RegistrationEnd, RegistrationStatus,
            CreatedByName, CreatedAt, UpdatedAt, Pending, ActiveGroupId, ActiveGroupName)
        {
            CanEdit = !acc.IsClosed && acc.CanEditTopics(LecturerGroupId),
            RequiresCompletion = string.IsNullOrWhiteSpace(Code) || string.IsNullOrWhiteSpace(Objective)
                                 || SupervisorLecturerId is null || MaxMember is null || RegistrationStatus is null
        };
    }
}
