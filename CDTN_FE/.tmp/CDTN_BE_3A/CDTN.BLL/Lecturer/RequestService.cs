using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Teaching;

public interface IRequestService
{
    Task<PagedResult<RequestDto>> ListAsync(int classId, RequestListQuery q, CancellationToken ct = default);
    Task<RequestDto> GetAsync(int requestId, CancellationToken ct = default);
    Task<ApproveResult> ApproveAsync(int requestId, ApproveRequestBody body, CancellationToken ct = default);
    Task<RequestDto> RejectAsync(int requestId, RejectRequestBody body, CancellationToken ct = default);
}

/// <summary>
/// Xét duyệt yêu cầu đăng ký chủ đề có sẵn (REGISTER) và đề xuất chủ đề mới (PROPOSAL).
/// Đề xuất chỉ trở thành chủ đề chính thức khi được duyệt, trong CÙNG MỘT transaction với việc phân công cho nhóm đề xuất.
/// </summary>
public sealed class RequestService(AppDbContext db, ICurrentUser user, ILecturerAccess access, TimeProvider clock) : IRequestService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Xem ----------
    public async Task<PagedResult<RequestDto>> ListAsync(int classId, RequestListQuery q, CancellationToken ct = default)
    {
        var acc = await access.ForClassAsync(classId, ct);
        var query = db.TopicRequests.AsNoTracking().Where(r => r.ClassId == classId);

        // Giảng viên phụ trách chính thấy cả lớp; giảng viên khác chỉ thấy yêu cầu gửi tới nhóm của mình.
        if (!acc.IsMain)
        {
            var mine = acc.GroupRoles.Keys.ToList();
            query = query.Where(r => mine.Contains(r.LecturerGroupId));
        }
        if (q.GroupId is { } gid) query = query.Where(r => r.LecturerGroupId == gid);
        if (q.Type is { } type) query = query.Where(r => r.Type == type);
        if (q.Status is { } status) query = query.Where(r => r.Status == status);
        if (q.SafeKeyword is { } k)
            query = query.Where(r => r.StudentGroup.Name.Contains(k) || (r.ProposedTitle != null && r.ProposedTitle.Contains(k))
                                     || (r.Topic != null && r.Topic.Title.Contains(k)));

        var total = await query.CountAsync(ct);
        var rows = await Project(query
                .OrderBy(r => r.Status == RequestStatus.Pending ? 0 : 1) // yêu cầu đang chờ lên đầu
                .ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
                .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize))
            .ToListAsync(ct);
        return new PagedResult<RequestDto>(await WithMembersAsync(rows, acc, ct), total, q.SafePage, q.SafePageSize);
    }

    public async Task<RequestDto> GetAsync(int requestId, CancellationToken ct = default)
    {
        var classId = await db.TopicRequests.AsNoTracking().Where(r => r.Id == requestId)
            .Select(r => (int?)r.ClassId).SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy yêu cầu.");
        var acc = await access.ForClassAsync(classId, ct);

        var row = await Project(db.TopicRequests.AsNoTracking().Where(r => r.Id == requestId)).SingleAsync(ct);
        if (!acc.IsMain && !acc.IsMemberOf(row.LecturerGroupId))
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy yêu cầu hoặc bạn không thuộc nhóm giảng viên nhận yêu cầu này.");
        return (await WithMembersAsync([row], acc, ct))[0];
    }

    // ---------- Duyệt ----------
    public async Task<ApproveResult> ApproveAsync(int requestId, ApproveRequestBody body, CancellationToken ct = default)
    {
        var req = await db.TopicRequests.SingleOrDefaultAsync(r => r.Id == requestId, ct)
                  ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy yêu cầu.");
        var acc = await access.ForGroupAsync(req.LecturerGroupId, ct);
        acc.RequireReview(req.LecturerGroupId);
        acc.RequireNotClosed("duyệt yêu cầu");
        EnsurePending(req);

        var cls = await db.TopicClasses.AsNoTracking().SingleAsync(c => c.Id == req.ClassId, ct);
        if (!await db.LecturerGroups.AsNoTracking().AnyAsync(g => g.Id == req.LecturerGroupId && g.IsActive, ct))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm giảng viên đang bị tắt nên không thể duyệt yêu cầu.");

        var group = await db.StudentGroups.AsNoTracking().SingleAsync(g => g.Id == req.StudentGroupId, ct);
        if (group.Status != StudentGroupStatus.Active)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm sinh viên đã giải tán nên không thể duyệt yêu cầu.");

        var memberIds = await ActiveMemberIdsAsync(group.Id, ct);
        if (memberIds.Count < cls.MinGroupSize || memberIds.Count > cls.MaxGroupSize)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                $"Nhóm có {memberIds.Count} thành viên, không nằm trong giới hạn {cls.MinGroupSize}–{cls.MaxGroupSize} của lớp.");

        if (await db.TopicAssignments.AnyAsync(a => a.StudentGroupId == group.Id && a.UnassignedAt == null, ct))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm sinh viên này đã có chủ đề đang thực hiện.");

        var now = Now;
        var autoRejected = 0;
        Topic topic;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (req.Type == RequestType.Register)
            {
                topic = await db.Topics.SingleOrDefaultAsync(t => t.Id == req.TopicId, ct)
                        ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề được đăng ký.");
                if (topic.Status != TopicStatus.Published)
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Chủ đề hiện không được công bố nên không thể duyệt đăng ký.");
                if (await db.TopicAssignments.AnyAsync(a => a.TopicId == topic.Id && a.UnassignedAt == null, ct))
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Chủ đề đã được giao cho một nhóm khác.");
            }
            else
            {
                topic = await CreateTopicFromProposalAsync(req, body.Topic, ct);
                req.TopicId = topic.Id;
            }

            req.Status = RequestStatus.Approved;
            req.ClosedReason = RequestClosedReason.Reviewed;
            req.ReviewedById = user.UserId;
            req.ReviewNote = Clean(body.ReviewNote);
            req.ClosedAt = now;

            db.TopicAssignments.Add(new TopicAssignment
            {
                ClassId = req.ClassId, TopicId = topic.Id, StudentGroupId = group.Id, RequestId = req.Id,
                AssignedById = user.UserId, AssignedAt = now, ProgressStatus = ProgressStatus.NotStarted
            });

            foreach (var studentId in memberIds)
                Notify(studentId, "REQUEST_APPROVED", "Yêu cầu của nhóm bạn đã được duyệt",
                    $"Nhóm \"{group.Name}\" được giao chủ đề \"{topic.Title}\". Hãy bắt đầu thực hiện và theo dõi tiến độ.");

            // Mỗi chủ đề chỉ có một nhóm: từ chối các yêu cầu đang chờ khác của cùng chủ đề và báo cho từng nhóm.
            var others = await db.TopicRequests
                .Where(r => r.TopicId == topic.Id && r.Id != req.Id && r.Status == RequestStatus.Pending).ToListAsync(ct);
            foreach (var other in others)
            {
                other.Status = RequestStatus.Rejected;
                other.ClosedReason = RequestClosedReason.TopicTaken;
                other.ClosedAt = now;
                other.ReviewNote = "Chủ đề đã được giao cho nhóm khác.";
            }
            autoRejected = others.Count;
            await NotifyGroupsAsync(others.Select(o => o.StudentGroupId).Distinct().ToList(), "REQUEST_REJECTED_TOPIC_TAKEN",
                "Yêu cầu đăng ký chủ đề bị từ chối",
                $"Chủ đề \"{topic.Title}\" đã được giao cho nhóm khác nên yêu cầu của nhóm bạn bị từ chối. Bạn có thể chọn chủ đề khác.", ct);

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorTranslator.Translate(ex)?.Code == ErrorCodes.Duplicate)
        {
            // Hai giảng viên duyệt cùng lúc: ràng buộc unique ở DB chặn người đến sau, toàn bộ thay đổi được hoàn tác.
            throw AppException.Conflict(ErrorCodes.ConcurrencyConflict,
                "Yêu cầu hoặc chủ đề vừa được xử lý bởi người khác. Vui lòng tải lại danh sách.");
        }

        return new ApproveResult(await GetAsync(requestId, ct), topic.Id, autoRejected);
    }

    // ---------- Từ chối ----------
    public async Task<RequestDto> RejectAsync(int requestId, RejectRequestBody body, CancellationToken ct = default)
    {
        var req = await db.TopicRequests.SingleOrDefaultAsync(r => r.Id == requestId, ct)
                  ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy yêu cầu.");
        var acc = await access.ForGroupAsync(req.LecturerGroupId, ct);
        acc.RequireReview(req.LecturerGroupId);
        acc.RequireNotClosed("từ chối yêu cầu");
        EnsurePending(req);

        var note = body.ReviewNote.Trim();
        if (note.Length == 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Vui lòng nhập lý do từ chối.",
                new Dictionary<string, string[]> { ["reviewNote"] = ["Vui lòng nhập lý do từ chối."] });

        req.Status = RequestStatus.Rejected;
        req.ClosedReason = RequestClosedReason.Reviewed;
        req.ReviewedById = user.UserId;
        req.ReviewNote = note;
        req.ClosedAt = Now;

        var what = req.Type == RequestType.Proposal ? $"đề xuất chủ đề \"{req.ProposedTitle}\"" : "đăng ký chủ đề";
        await NotifyGroupsAsync([req.StudentGroupId], "REQUEST_REJECTED", "Yêu cầu của nhóm bạn bị từ chối",
            $"Yêu cầu {what} đã bị từ chối. Lý do: {note}", ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(requestId, ct);
    }

    // ---------- Hỗ trợ ----------
    private async Task<Topic> CreateTopicFromProposalAsync(TopicRequest req, TopicUpsertRequest? edit, CancellationToken ct)
    {
        var title = (edit?.Title ?? req.ProposedTitle ?? "").Trim();
        if (title.Length == 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Đề xuất chưa có tên chủ đề.",
                new Dictionary<string, string[]> { ["title"] = ["Vui lòng nhập tên chủ đề."] });

        if (await db.Topics.AnyAsync(t => t.LecturerGroupId == req.LecturerGroupId && t.Title == title, ct))
            throw new AppException(409, ErrorCodes.Duplicate, "Đã có chủ đề cùng tên trong nhóm giảng viên. Hãy sửa tên trước khi duyệt.",
                new Dictionary<string, string[]> { ["title"] = ["Đã có chủ đề cùng tên trong nhóm giảng viên."] });

        var topic = new Topic
        {
            ClassId = req.ClassId, LecturerGroupId = req.LecturerGroupId, Title = title,
            Description = (edit?.Description ?? req.ProposedDescription ?? "").Trim(),
            Requirements = Clean(edit?.Requirements), ExpectedOutput = Clean(edit?.ExpectedOutput),
            Technologies = Clean(edit is null ? req.ProposedTechnologies : edit.Technologies),
            Field = Clean(edit is null ? req.ProposedField : edit.Field),
            Difficulty = edit?.Difficulty ?? req.ProposedDifficulty ?? TopicDifficulty.Medium,
            Source = TopicSource.Proposal,
            Status = TopicStatus.Published,
            CreatedById = user.UserId
        };
        if (topic.Description.Length == 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Đề xuất chưa có mô tả.",
                new Dictionary<string, string[]> { ["description"] = ["Vui lòng nhập mô tả chủ đề."] });

        db.Topics.Add(topic);
        await db.SaveChangesAsync(ct); // cần Id của chủ đề; vẫn nằm trong transaction của người gọi
        return topic;
    }

    private static void EnsurePending(TopicRequest req)
    {
        if (req.Status != RequestStatus.Pending)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Yêu cầu này đã được xử lý hoặc đã bị hủy.");
    }

    private Task<List<int>> ActiveMemberIdsAsync(int groupId, CancellationToken ct) =>
        db.StudentGroupMembers.AsNoTracking().Where(m => m.GroupId == groupId && m.LeftAt == null)
            .Select(m => m.StudentId).ToListAsync(ct);

    private async Task NotifyGroupsAsync(List<int> groupIds, string type, string title, string content, CancellationToken ct)
    {
        if (groupIds.Count == 0) return;
        var students = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => groupIds.Contains(m.GroupId) && m.LeftAt == null).Select(m => m.StudentId).Distinct().ToListAsync(ct);
        foreach (var studentId in students) Notify(studentId, type, title, content);
    }

    private void Notify(int userId, string type, string title, string content) =>
        db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Content = content, CreatedAt = Now });

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private async Task<List<RequestDto>> WithMembersAsync(List<RequestRow> rows, ClassAccess acc, CancellationToken ct)
    {
        var groupIds = rows.Select(r => r.StudentGroupId).Distinct().ToList();
        var members = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => groupIds.Contains(m.GroupId) && m.LeftAt == null)
            .OrderBy(m => m.JoinedAt)
            .Select(m => new
            {
                m.GroupId,
                Dto = new StudentMemberDto(m.StudentId, m.ClassStudent.Student.User.FullName,
                    m.ClassStudent.Student.StudentCode, m.Group.LeaderStudentId == m.StudentId)
            }).ToListAsync(ct);
        var byGroup = members.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.Select(x => x.Dto).ToList());

        return rows.Select(r => r.ToDto() with
        {
            Members = byGroup.GetValueOrDefault(r.StudentGroupId) ?? [],
            CanReview = r.Status == RequestStatus.Pending && !acc.IsClosed && acc.CanReview(r.LecturerGroupId)
        }).ToList();
    }

    private IQueryable<RequestRow> Project(IQueryable<TopicRequest> q) => q.Select(r => new RequestRow(
        r.Id, r.ClassId, r.Type, r.Status, r.ClosedReason, r.StudentGroupId, r.StudentGroup.Name,
        r.LecturerGroupId, r.LecturerGroup.Name, r.TopicId, r.Topic == null ? null : r.Topic.Title,
        r.ProposedTitle, r.ProposedDescription, r.ProposedTechnologies, r.ProposedField, r.ProposedDifficulty,
        r.StudentNote,
        db.Users.Where(u => u.Id == r.SubmittedById).Select(u => u.FullName).FirstOrDefault() ?? "",
        db.Users.Where(u => u.Id == r.ReviewedById).Select(u => u.FullName).FirstOrDefault(),
        r.ReviewNote, r.CreatedAt, r.ClosedAt));

    private sealed record RequestRow(
        int Id, int ClassId, RequestType Type, RequestStatus Status, RequestClosedReason? ClosedReason,
        int StudentGroupId, string StudentGroupName, int LecturerGroupId, string LecturerGroupName,
        int? TopicId, string? TopicTitle, string? ProposedTitle, string? ProposedDescription, string? ProposedTechnologies,
        string? ProposedField, TopicDifficulty? ProposedDifficulty, string? StudentNote, string SubmittedByName,
        string? ReviewedByName, string? ReviewNote, DateTime CreatedAt, DateTime? ClosedAt)
    {
        public RequestDto ToDto() => new(Id, ClassId, Type, Status, ClosedReason, StudentGroupId, StudentGroupName,
            LecturerGroupId, LecturerGroupName, TopicId, TopicTitle, ProposedTitle, ProposedDescription, ProposedTechnologies,
            ProposedField, ProposedDifficulty, StudentNote, SubmittedByName, ReviewedByName, ReviewNote, CreatedAt, ClosedAt);
    }
}
