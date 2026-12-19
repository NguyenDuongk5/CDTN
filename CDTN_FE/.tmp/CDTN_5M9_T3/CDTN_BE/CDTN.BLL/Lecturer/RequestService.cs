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
            query = query.Where(r => (r.StudentGroup != null && r.StudentGroup.Name.Contains(k))
                                     || (r.ProposedTitle != null && r.ProposedTitle.Contains(k))
                                     || (r.Topic != null && r.Topic.Title.Contains(k))
                                     || db.Users.Any(u => u.Id == r.SubmittedById && u.FullName.Contains(k)));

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
        var seed = await db.TopicRequests.AsNoTracking().Where(r => r.Id == requestId)
            .Select(r => new { r.ClassId, r.LecturerGroupId, r.Type, r.TopicId, r.SubmittedById })
            .SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy yêu cầu.");

        var autoRejected = 0;
        Topic topic;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Đồng bộ với 5E2: class -> lecturer group -> topic -> class student -> request.
            var cls = await LockClassAsync(seed.ClassId, ct);
            var lecturerGroup = await LockLecturerGroupAsync(seed.LecturerGroupId, ct);
            Topic? registeredTopic = null;
            if (seed.Type == RequestType.Register)
            {
                if (seed.TopicId is not int topicId)
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Yêu cầu đăng ký không có chủ đề hợp lệ.");
                registeredTopic = await LockTopicAsync(topicId, ct);
            }
            await LockClassStudentAsync(seed.ClassId, seed.SubmittedById, ct);
            var req = await LockRequestAsync(requestId, ct);
            if (req.ClassId != seed.ClassId || req.LecturerGroupId != seed.LecturerGroupId || req.Type != seed.Type
                || req.TopicId != seed.TopicId || req.SubmittedById != seed.SubmittedById)
                throw AppException.Conflict(ErrorCodes.ConcurrencyConflict, "Yêu cầu vừa được thay đổi. Vui lòng tải lại.");

            var acc = await access.ForGroupAsync(req.LecturerGroupId, ct);
            acc.RequireReview(req.LecturerGroupId);
            acc.RequireNotClosed("duyệt yêu cầu");
            EnsurePending(req);
            EnsureClassRegistrationOpen(cls);
            if (lecturerGroup.ClassId != req.ClassId || !lecturerGroup.IsActive)
                throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm giảng viên đang bị tắt hoặc không thuộc lớp của yêu cầu.");
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == req.SubmittedById
                    && u.Role == UserRole.Student && u.IsActive, ct))
                throw AppException.Conflict(ErrorCodes.InvalidState, "Tài khoản sinh viên gửi yêu cầu không còn hoạt động.");

            var activeMembershipGroupId = await db.StudentGroupMembers.AsNoTracking()
                .Where(m => m.ClassId == req.ClassId && m.StudentId == req.SubmittedById && m.LeftAt == null
                    && m.Group.Status == StudentGroupStatus.Active)
                .Select(m => (int?)m.GroupId).SingleOrDefaultAsync(ct);
            if (activeMembershipGroupId is not null && activeMembershipGroupId != req.StudentGroupId)
                throw AppException.Conflict(ErrorCodes.InvalidState,
                    "Sinh viên gửi yêu cầu đã tham gia một nhóm khác trong lớp. Yêu cầu vẫn ở trạng thái chờ duyệt.");

            StudentGroup? group = null;
            List<int> memberIds;
            if (req.StudentGroupId is int legacyGroupId)
            {
                group = await LockStudentGroupAsync(legacyGroupId, ct);
                if (group.ClassId != req.ClassId || group.Status != StudentGroupStatus.Active)
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm sinh viên không còn hoạt động trong lớp của yêu cầu.");
                memberIds = await ActiveMemberIdsAsync(group.Id, ct);
                if (memberIds.Count == 0)
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm sinh viên không còn thành viên hiệu lực.");
            }
            else
            {
                memberIds = [req.SubmittedById];
            }
            if (memberIds.Count > cls.MaxGroupSize)
                throw AppException.Conflict(ErrorCodes.InvalidState,
                    $"Nhóm có {memberIds.Count} thành viên, vượt giới hạn {cls.MaxGroupSize} của lớp.");
            if (group is not null && await db.TopicAssignments.AnyAsync(a =>
                    a.StudentGroupId == group.Id && a.UnassignedAt == null, ct))
                throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm sinh viên này đã có chủ đề đang thực hiện.");

            if (req.Type == RequestType.Register)
            {
                topic = registeredTopic!;
                if (topic.ClassId != req.ClassId || topic.LecturerGroupId != req.LecturerGroupId)
                    throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy chủ đề trong phạm vi yêu cầu.");
                EnsureRegisterTopicAvailable(cls, topic);
                if (await db.TopicAssignments.AnyAsync(a => a.TopicId == topic.Id && a.UnassignedAt == null, ct))
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Chủ đề đã được giữ chỗ hoặc giao cho một nhóm khác.");
                if (memberIds.Count > topic.MaxMember!.Value)
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Số thành viên hiện tại vượt giới hạn của chủ đề.");
            }
            else
            {
                if (!cls.AllowProposal)
                    throw AppException.Conflict(ErrorCodes.InvalidState, "Lớp chuyên đề hiện không nhận đề xuất chủ đề mới.");
                if (body.Topic is null)
                    throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                        "Đề xuất cần được bổ sung đầy đủ cấu hình chủ đề trước khi duyệt.",
                        new Dictionary<string, string[]> { ["topic"] = ["Vui lòng cung cấp mã, mục tiêu, giảng viên hướng dẫn, giới hạn thành viên và trạng thái đăng ký."] });
                var proposalInput = MergeProposal(req, body.Topic);
                var proposalConfiguration = await TopicConfigurationRules.ValidateAsync(
                    db, req.LecturerGroupId, proposalInput, ct: ct);
                if (memberIds.Count > proposalConfiguration.MaxMember)
                    throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Giới hạn thành viên của chủ đề không hợp lệ.",
                        new Dictionary<string, string[]> { ["topic.maxMember"] = [$"Nhóm hiện có {memberIds.Count} thành viên, vượt giới hạn chủ đề."] });
                await EnsureProposalTitleFreeAsync(req.LecturerGroupId, proposalConfiguration.Title, ct);
                topic = await CreateTopicFromProposalAsync(req, proposalInput, proposalConfiguration, ct);
                req.TopicId = topic.Id;
            }

            var now = Now;
            if (group is null)
            {
                group = new StudentGroup
                {
                    ClassId = req.ClassId, Name = $"Nhóm yêu cầu #{req.Id}",
                    LeaderStudentId = req.SubmittedById, Status = StudentGroupStatus.Active
                };
                db.StudentGroups.Add(group);
                await db.SaveChangesAsync(ct);
                db.StudentGroupMembers.Add(new StudentGroupMember
                {
                    GroupId = group.Id, ClassId = req.ClassId,
                    StudentId = req.SubmittedById, JoinedAt = now
                });
                req.StudentGroupId = group.Id;

                // Người gửi đã thắng một luồng tạo nhóm: hủy các lời mời cạnh tranh trong cùng lớp.
                var competingInvitations = await db.StudentGroupInvitations
                    .Where(i => i.ClassId == req.ClassId && i.InvitedStudentId == req.SubmittedById
                        && i.Status == InvitationStatus.Pending)
                    .ToListAsync(ct);
                foreach (var invitation in competingInvitations)
                {
                    invitation.Status = InvitationStatus.Cancelled;
                    invitation.RespondedAt = now;
                }
            }

            req.Status = RequestStatus.Approved;
            req.ClosedReason = RequestClosedReason.Reviewed;
            req.ReviewedById = user.UserId;
            req.ReviewNote = Clean(body.ReviewNote);
            req.ClosedAt = now;
            if (req.StudentGroupId != group.Id)
                throw AppException.Conflict(ErrorCodes.InvalidState,
                    "Nhóm của yêu cầu không khớp với nhóm được phân công chủ đề.");

            db.TopicAssignments.Add(new TopicAssignment
            {
                ClassId = req.ClassId, TopicId = topic.Id, StudentGroupId = group.Id,
                RequestId = req.Id, AssignedById = user.UserId, AssignedAt = now,
                ReservationExpiresAt = cls.ReservationDurationHours is int hours ? now.AddHours(hours) : null,
                ProgressStatus = ProgressStatus.NotStarted
            });
            foreach (var studentId in memberIds)
                Notify(studentId, "REQUEST_APPROVED", "Yêu cầu của nhóm bạn đã được duyệt",
                    $"Nhóm \"{group.Name}\" được giữ chủ đề \"{topic.Title}\" và đang bổ sung thành viên."
                    + DeadlineNotice(cls.ReservationDurationHours is int noticeHours ? now.AddHours(noticeHours) : null));

            var others = await db.TopicRequests.Where(r => r.TopicId == topic.Id
                && r.Id != req.Id && r.Status == RequestStatus.Pending).ToListAsync(ct);
            foreach (var other in others)
            {
                other.Status = RequestStatus.Rejected;
                other.ClosedReason = RequestClosedReason.TopicTaken;
                other.ClosedAt = now;
                other.ReviewNote = "Chủ đề đã được giữ cho nhóm khác.";
            }
            autoRejected = others.Count;
            await NotifyRequestRecipientsAsync(others, "REQUEST_REJECTED_TOPIC_TAKEN",
                "Yêu cầu đăng ký chủ đề bị từ chối",
                $"Chủ đề \"{topic.Title}\" đã được giữ cho nhóm khác.", ct);

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorTranslator.Translate(ex)?.Code == ErrorCodes.Duplicate)
        {
            throw AppException.Conflict(ErrorCodes.ConcurrencyConflict,
                "Yêu cầu, sinh viên hoặc chủ đề vừa được xử lý bởi người khác. Vui lòng tải lại.");
        }

        return new ApproveResult(await GetAsync(requestId, ct), topic.Id, autoRejected);
    }

    private async Task<ApproveResult> ApproveLegacyAsync(int requestId, ApproveRequestBody body, CancellationToken ct = default)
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

        if (req.StudentGroupId is not int requestGroupId)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Yêu cầu chưa có nhóm sinh viên. Luồng tạo nhóm khi duyệt sẽ được bổ sung ở bước 5E3.");

        var group = await db.StudentGroups.AsNoTracking().SingleAsync(g => g.Id == requestGroupId, ct);
        if (group.Status != StudentGroupStatus.Active)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm sinh viên đã giải tán nên không thể duyệt yêu cầu.");

        var memberIds = await ActiveMemberIdsAsync(group.Id, ct);
        if (memberIds.Count < cls.MinGroupSize || memberIds.Count > cls.MaxGroupSize)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                $"Nhóm có {memberIds.Count} thành viên, không nằm trong giới hạn {cls.MinGroupSize}–{cls.MaxGroupSize} của lớp.");

        if (await db.TopicAssignments.AnyAsync(a => a.StudentGroupId == group.Id && a.UnassignedAt == null, ct))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm sinh viên này đã có chủ đề đang thực hiện.");

        // Proposal là một đường tạo Topic riêng. Phải kiểm tra đầy đủ trước khi mở transaction và trước mọi mutation,
        // tránh trạng thái request APPROVED nhưng Topic/assignment không được tạo hoàn chỉnh.
        TopicUpsertRequest? proposalInput = null;
        TopicConfigurationRules.Validated? proposalConfiguration = null;
        if (req.Type == RequestType.Proposal)
        {
            if (body.Topic is null)
                throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                    "Đề xuất cần được bổ sung đầy đủ cấu hình chủ đề trước khi duyệt.",
                    new Dictionary<string, string[]> { ["topic"] = ["Vui lòng cung cấp mã, mục tiêu, giảng viên hướng dẫn, giới hạn thành viên và trạng thái đăng ký."] });

            proposalInput = MergeProposal(req, body.Topic);
            proposalConfiguration = await TopicConfigurationRules.ValidateAsync(db, req.LecturerGroupId, proposalInput, ct: ct);
            if (memberIds.Count > proposalConfiguration.MaxMember)
                throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Giới hạn thành viên của chủ đề không hợp lệ.",
                    new Dictionary<string, string[]> { ["topic.maxMember"] = [$"Nhóm hiện có {memberIds.Count} thành viên, vượt quá giới hạn của chủ đề."] });
            await EnsureProposalTitleFreeAsync(req.LecturerGroupId, proposalConfiguration.Title, ct);
        }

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
                topic = await CreateTopicFromProposalAsync(req, proposalInput!, proposalConfiguration!, ct);
                req.TopicId = topic.Id;
            }

            req.Status = RequestStatus.Approved;
            req.ClosedReason = RequestClosedReason.Reviewed;
            req.ReviewedById = user.UserId;
            req.ReviewNote = Clean(body.ReviewNote);
            req.ClosedAt = now;

            if (req.StudentGroupId != group.Id)
                throw AppException.Conflict(ErrorCodes.InvalidState,
                    "Nhóm sinh viên của yêu cầu không khớp với nhóm được phân công chủ đề.");

            db.TopicAssignments.Add(new TopicAssignment
            {
                ClassId = req.ClassId, TopicId = topic.Id, StudentGroupId = group.Id, RequestId = req.Id,
                AssignedById = user.UserId, AssignedAt = now,
                ReservationExpiresAt = cls.ReservationDurationHours is int hours ? now.AddHours(hours) : null,
                ProgressStatus = ProgressStatus.NotStarted
            });

            foreach (var studentId in memberIds)
                Notify(studentId, "REQUEST_APPROVED", "Yêu cầu của nhóm bạn đã được duyệt",
                    $"Nhóm \"{group.Name}\" được giao chủ đề \"{topic.Title}\". Hãy bắt đầu thực hiện và theo dõi tiến độ."
                    + DeadlineNotice(cls.ReservationDurationHours is int noticeHours ? now.AddHours(noticeHours) : null));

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
            await NotifyRequestRecipientsAsync(others, "REQUEST_REJECTED_TOPIC_TAKEN",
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
        if (!ClassStatusRules.CanResolvePending(acc.Status))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Trạng thái lớp không cho phép từ chối yêu cầu.");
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
        await NotifyRequestRecipientsAsync([req], "REQUEST_REJECTED", "Yêu cầu của bạn bị từ chối",
            $"Yêu cầu {what} đã bị từ chối. Lý do: {note}", ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(requestId, ct);
    }

    // ---------- Hỗ trợ ----------
    private async Task<Topic> CreateTopicFromProposalAsync(
        TopicRequest req, TopicUpsertRequest input, TopicConfigurationRules.Validated validated, CancellationToken ct)
    {
        var topic = new Topic
        {
            ClassId = req.ClassId, LecturerGroupId = req.LecturerGroupId,
            Code = validated.Code, Title = validated.Title, Description = validated.Description, Objective = validated.Objective,
            Requirements = Clean(input.Requirements), ExpectedOutput = Clean(input.ExpectedOutput),
            Technologies = Clean(input.Technologies), Field = Clean(input.Field), Difficulty = input.Difficulty,
            SupervisorLecturerId = validated.SupervisorLecturerId, MaxMember = validated.MaxMember,
            RegistrationStart = validated.RegistrationStart, RegistrationEnd = validated.RegistrationEnd,
            RegistrationStatus = validated.RegistrationStatus,
            Source = TopicSource.Proposal,
            Status = TopicStatus.Published,
            CreatedById = user.UserId
        };

        db.Topics.Add(topic);
        await db.SaveChangesAsync(ct); // cần Id của chủ đề; vẫn nằm trong transaction của người gọi
        return topic;
    }

    private static TopicUpsertRequest MergeProposal(TopicRequest req, TopicUpsertRequest edit) => new()
    {
        Code = edit.Code,
        Title = string.IsNullOrWhiteSpace(edit.Title) ? req.ProposedTitle ?? "" : edit.Title,
        Description = string.IsNullOrWhiteSpace(edit.Description) ? req.ProposedDescription ?? "" : edit.Description,
        Objective = string.IsNullOrWhiteSpace(edit.Objective) ? req.ProposedObjective : edit.Objective,
        Requirements = edit.Requirements,
        ExpectedOutput = edit.ExpectedOutput,
        Technologies = edit.Technologies ?? req.ProposedTechnologies,
        Field = edit.Field ?? req.ProposedField,
        Difficulty = edit.Difficulty,
        SupervisorLecturerId = edit.SupervisorLecturerId,
        MaxMember = edit.MaxMember,
        RegistrationStart = edit.RegistrationStart,
        RegistrationEnd = edit.RegistrationEnd,
        RegistrationStatus = edit.RegistrationStatus
    };

    private async Task EnsureProposalTitleFreeAsync(int lecturerGroupId, string title, CancellationToken ct)
    {
        if (await db.Topics.AnyAsync(t => t.LecturerGroupId == lecturerGroupId && t.Title == title, ct))
            throw new AppException(409, ErrorCodes.Duplicate,
                "Đã có chủ đề cùng tên trong nhóm giảng viên. Hãy sửa tên trước khi duyệt.",
                new Dictionary<string, string[]> { ["title"] = ["Đã có chủ đề cùng tên trong nhóm giảng viên."] });
    }

    private static void EnsurePending(TopicRequest req)
    {
        if (req.Status != RequestStatus.Pending)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Yêu cầu này đã được xử lý hoặc đã bị hủy.");
    }

    private Task<List<int>> ActiveMemberIdsAsync(int groupId, CancellationToken ct) =>
        db.StudentGroupMembers.AsNoTracking().Where(m => m.GroupId == groupId && m.LeftAt == null)
            .Select(m => m.StudentId).ToListAsync(ct);

    private async Task<TopicClass> LockClassAsync(int classId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id` = {classId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicClasses.SingleAsync(c => c.Id == classId, ct);

    private async Task<LecturerGroup> LockLecturerGroupAsync(int groupId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.LecturerGroups.FromSqlInterpolated($"SELECT * FROM `lecturer_groups` WHERE `id` = {groupId} FOR UPDATE").SingleAsync(ct)
            : await db.LecturerGroups.SingleAsync(g => g.Id == groupId, ct);

    private async Task<Topic> LockTopicAsync(int topicId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id` = {topicId} FOR UPDATE").SingleAsync(ct)
            : await db.Topics.SingleAsync(t => t.Id == topicId, ct);

    private async Task<TopicRequest> LockRequestAsync(int requestId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.TopicRequests.FromSqlInterpolated($"SELECT * FROM `topic_requests` WHERE `id` = {requestId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicRequests.SingleAsync(r => r.Id == requestId, ct);

    private async Task<StudentGroup> LockStudentGroupAsync(int groupId, CancellationToken ct) =>
        db.Database.IsRelational()
            ? await db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id` = {groupId} FOR UPDATE").SingleAsync(ct)
            : await db.StudentGroups.SingleAsync(g => g.Id == groupId, ct);

    private async Task LockClassStudentAsync(int classId, int studentId, CancellationToken ct)
    {
        var relation = db.Database.IsRelational()
            ? await db.ClassStudents.FromSqlInterpolated($"SELECT * FROM `class_students` WHERE `class_id` = {classId} AND `student_id` = {studentId} FOR UPDATE").SingleOrDefaultAsync(ct)
            : await db.ClassStudents.SingleOrDefaultAsync(s => s.ClassId == classId && s.StudentId == studentId, ct);
        if (relation is null || relation.RemovedAt is not null)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Sinh viên gửi yêu cầu không còn được tham gia lớp chuyên đề.");
    }

    private void EnsureClassRegistrationOpen(TopicClass cls)
    {
        if (!ClassStatusRules.CanApproveRequest(cls.Status))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Lớp chuyên đề hiện không mở đăng ký.");
        if (cls.RegistrationStart is null || cls.RegistrationEnd is null
            || Now < AsUtc(cls.RegistrationStart.Value) || Now >= AsUtc(cls.RegistrationEnd.Value))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Hiện không nằm trong thời gian đăng ký của lớp chuyên đề.");
    }

    private void EnsureRegisterTopicAvailable(TopicClass cls, Topic topic)
    {
        if (topic.Status != TopicStatus.Published || TopicConfigurationRules.RequiresCompletion(topic))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Chủ đề chưa được công bố hoặc chưa hoàn thiện thông tin bắt buộc.");
        if (topic.RegistrationStatus != TopicRegistrationStatus.Open)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Đăng ký chủ đề đang bị khóa.");
        var start = Later(cls.RegistrationStart, topic.RegistrationStart);
        var end = Earlier(cls.RegistrationEnd, topic.RegistrationEnd);
        if (start is null || end is null || Now < AsUtc(start.Value) || Now >= AsUtc(end.Value))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Hiện không nằm trong thời gian đăng ký hiệu lực của chủ đề.");
        if (!db.LecturerGroupMembers.AsNoTracking().Any(m => m.GroupId == topic.LecturerGroupId
                && m.LecturerId == topic.SupervisorLecturerId && m.Lecturer.User.IsActive))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Giảng viên hướng dẫn của chủ đề không còn hoạt động trong nhóm giảng viên.");
    }

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
    private static DateTime? Later(DateTime? a, DateTime? b) =>
        a is null ? b : b is null ? a : AsUtc(a.Value) > AsUtc(b.Value) ? a : b;
    private static DateTime? Earlier(DateTime? a, DateTime? b) =>
        a is null ? b : b is null ? a : AsUtc(a.Value) < AsUtc(b.Value) ? a : b;

    private async Task NotifyGroupsAsync(List<int> groupIds, string type, string title, string content, CancellationToken ct)
    {
        if (groupIds.Count == 0) return;
        var students = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => groupIds.Contains(m.GroupId) && m.LeftAt == null).Select(m => m.StudentId).Distinct().ToListAsync(ct);
        foreach (var studentId in students) Notify(studentId, type, title, content);
    }

    private async Task NotifyRequestRecipientsAsync(
        IReadOnlyCollection<TopicRequest> requests, string type, string title, string content, CancellationToken ct)
    {
        var groupIds = requests.Where(r => r.StudentGroupId.HasValue)
            .Select(r => r.StudentGroupId!.Value).Distinct().ToList();
        await NotifyGroupsAsync(groupIds, type, title, content, ct);

        foreach (var studentId in requests.Where(r => !r.StudentGroupId.HasValue)
                     .Select(r => r.SubmittedById).Distinct())
            Notify(studentId, type, title, content);
    }

    private void Notify(int userId, string type, string title, string content) =>
        db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Content = content, CreatedAt = Now });

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    private static string DeadlineNotice(DateTime? expiresAt) => expiresAt is null
        ? string.Empty
        : $" Thời hạn giữ chỗ: {expiresAt.Value:O} (UTC).";

    private async Task<List<RequestDto>> WithMembersAsync(List<RequestRow> rows, ClassAccess acc, CancellationToken ct)
    {
        var groupIds = rows.Where(r => r.StudentGroupId.HasValue)
            .Select(r => r.StudentGroupId!.Value).Distinct().ToList();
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
            Members = r.StudentGroupId is int groupId ? byGroup.GetValueOrDefault(groupId) ?? [] : [],
            CanReview = r.Status == RequestStatus.Pending && acc.CanReview(r.LecturerGroupId)
                && ClassStatusRules.CanApproveRequest(acc.Status),
            CanApprove = r.Status == RequestStatus.Pending && acc.CanReview(r.LecturerGroupId)
                && ClassStatusRules.CanApproveRequest(acc.Status),
            CanReject = r.Status == RequestStatus.Pending && acc.CanReview(r.LecturerGroupId)
                && ClassStatusRules.CanResolvePending(acc.Status)
        }).ToList();
    }

    private IQueryable<RequestRow> Project(IQueryable<TopicRequest> q) => q.Select(r => new RequestRow(
        r.Id, r.ClassId, r.Type, r.Status, r.ClosedReason, r.StudentGroupId,
        r.StudentGroup == null ? null : r.StudentGroup.Name,
        r.LecturerGroupId, r.LecturerGroup.Name, r.TopicId, r.Topic == null ? null : r.Topic.Title,
        r.ProposedTitle, r.ProposedDescription, r.ProposedObjective, r.ProposedTechnologies, r.ProposedField, r.ProposedDifficulty,
        r.StudentNote, r.SubmittedById,
        db.Users.Where(u => u.Id == r.SubmittedById).Select(u => u.FullName).FirstOrDefault() ?? "",
        db.Users.Where(u => u.Id == r.ReviewedById).Select(u => u.FullName).FirstOrDefault(),
        r.ReviewNote, r.CreatedAt, r.ClosedAt));

    private sealed record RequestRow(
        int Id, int ClassId, RequestType Type, RequestStatus Status, RequestClosedReason? ClosedReason,
        int? StudentGroupId, string? StudentGroupName, int LecturerGroupId, string LecturerGroupName,
        int? TopicId, string? TopicTitle, string? ProposedTitle, string? ProposedDescription, string? ProposedObjective, string? ProposedTechnologies,
        string? ProposedField, TopicDifficulty? ProposedDifficulty, string? StudentNote, int SubmittedById, string SubmittedByName,
        string? ReviewedByName, string? ReviewNote, DateTime CreatedAt, DateTime? ClosedAt)
    {
        public RequestDto ToDto() => new(Id, ClassId, Type, Status, ClosedReason, StudentGroupId, StudentGroupName,
            LecturerGroupId, LecturerGroupName, TopicId, TopicTitle, ProposedTitle, ProposedDescription, ProposedObjective, ProposedTechnologies,
            ProposedField, ProposedDifficulty, StudentNote, SubmittedById, SubmittedByName, ReviewedByName, ReviewNote, CreatedAt, ClosedAt);
    }
}
