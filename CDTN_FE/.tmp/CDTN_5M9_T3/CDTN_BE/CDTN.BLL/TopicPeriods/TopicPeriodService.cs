using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CDTN.BLL.TopicPeriods;

public interface ITopicPeriodService
{
    Task<PagedResult<TopicPeriodDto>> ListAsync(TopicPeriodListQuery query, CancellationToken ct = default);
    Task<TopicPeriodDto> GetAsync(int id, CancellationToken ct = default);
    Task<TopicPeriodDto> CreateAsync(CreateTopicPeriodRequest request, CancellationToken ct = default);
    Task<PeriodMembershipResult> JoinAsync(int periodId, CancellationToken ct = default);
    Task<PeriodMembershipResult> LeaveAsync(int periodId, CancellationToken ct = default);
    Task<PagedResult<PeriodMemberDto>> ListMembersAsync(int periodId, PeriodMemberListQuery query, CancellationToken ct = default);
    Task<TopicPeriodMutationResult> UpdateAsync(int periodId, UpdateTopicPeriodRequest request, CancellationToken ct = default);
    Task<TopicPeriodMutationResult> LockAsync(int periodId, CancellationToken ct = default);
    Task<TopicPeriodMutationResult> OpenAsync(int periodId, CancellationToken ct = default);
    Task<TopicPeriodMutationResult> CloseAsync(int periodId, CancellationToken ct = default);
    Task<TopicPeriodMutationResult> SetAllowProposalAsync(int periodId, bool allowProposal, CancellationToken ct = default);
    Task DeleteAsync(int periodId, CancellationToken ct = default);
}

public sealed class TopicPeriodService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : ITopicPeriodService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<TopicPeriodDto>> ListAsync(TopicPeriodListQuery q, CancellationToken ct = default)
    {
        EnsureViewer();
        var query = db.TopicPeriods.AsNoTracking();
        if (q.SafeKeyword is { } keyword)
            query = query.Where(p => p.Name.Contains(keyword));

        var total = await query.CountAsync(ct);
        var rows = await Project(query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id))
            .Skip((q.SafePage - 1) * q.SafePageSize)
            .Take(q.SafePageSize)
            .ToListAsync(ct);
        return new PagedResult<TopicPeriodDto>(rows.Select(ToDto).ToList(), total, q.SafePage, q.SafePageSize);
    }

    public async Task<TopicPeriodDto> GetAsync(int id, CancellationToken ct = default)
    {
        EnsureViewer();
        var row = await Project(db.TopicPeriods.AsNoTracking().Where(p => p.Id == id)).SingleOrDefaultAsync(ct)
                  ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy đợt đăng ký đề tài.");
        return ToDto(row);
    }

    public async Task<TopicPeriodDto> CreateAsync(CreateTopicPeriodRequest request, CancellationToken ct = default)
    {
        if (!currentUser.IsAuthenticated)
            throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
        if (currentUser.Role != UserRole.Lecturer)
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Chỉ giảng viên được tạo đợt đăng ký đề tài.");

        var lecturer = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == currentUser.UserId, ct);
        if (lecturer is null || lecturer.Role != UserRole.Lecturer || !lecturer.IsActive)
            throw AppException.Forbidden(ErrorCodes.AccountLocked, "Tài khoản giảng viên không tồn tại hoặc đã bị khóa.");

        var errors = Validate(request);
        if (!request.IsPublic && lecturer.FacultyId is null)
            errors["facultyId"] = ["Giảng viên chưa được gán khoa nên không thể tạo đợt theo khoa."];
        if (errors.Count > 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Dữ liệu gửi lên không hợp lệ.", errors);

        var now = Now;
        var period = new TopicPeriod
        {
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            OwnerId = lecturer.Id,
            IsPublic = request.IsPublic,
            FacultyId = request.IsPublic ? null : lecturer.FacultyId,
            MaxMember = request.MaxMember,
            Status = TopicPeriodStatus.Open,
            AllowProposal = request.AllowProposal,
            StartDate = AsUtc(request.StartDate),
            EndDate = AsUtc(request.EndDate)
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.TopicPeriods.Add(period);
        db.PeriodMembers.Add(new PeriodMember
        {
            Period = period,
            UserId = lecturer.Id,
            MemberRole = PeriodMemberRole.Owner,
            Status = PeriodMemberStatus.Joined,
            JoinDate = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(period.Id, ct);
    }

    public async Task<PeriodMembershipResult> JoinAsync(int periodId, CancellationToken ct = default)
    {
        var account = await RequireActiveParticipantAsync(ct);
        var now = Now;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Mọi thao tác thay đổi membership đều khóa hàng đợt trước, theo cùng một thứ tự.
        // Trên MySQL, FOR UPDATE tuần tự hóa việc kiểm tra và chiếm sức chứa của từng đợt.
        var period = await FindPeriodForUpdateAsync(periodId, ct);
        var effectiveStatus = TopicPeriodRules.EffectiveStatus(period.Status, period.EndDate, now);
        if (!TopicPeriodRules.IsRegistrationOpen(effectiveStatus, period.StartDate, period.EndDate, now))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Đợt đăng ký đề tài hiện không mở nhận thành viên.");

        if (!period.IsPublic && account.FacultyId != period.FacultyId)
            throw AppException.Forbidden(ErrorCodes.Forbidden,
                "Bạn không thuộc khoa của đợt đăng ký đề tài này.");

        var membership = await db.PeriodMembers
            .SingleOrDefaultAsync(m => m.PeriodId == periodId && m.UserId == account.Id, ct);
        if (membership?.Status == PeriodMemberStatus.Joined)
        {
            await transaction.CommitAsync(ct);
            return new PeriodMembershipResult(await MemberDtoAsync(membership.Id, ct), false);
        }

        var joinedCount = await db.PeriodMembers
            .CountAsync(m => m.PeriodId == periodId && m.Status == PeriodMemberStatus.Joined, ct);
        if (joinedCount >= period.MaxMember)
            throw new AppException(409, ErrorCodes.InUse, "Đợt đăng ký đề tài đã đủ thành viên.",
                new Dictionary<string, string[]> { ["maxMember"] = ["Đợt đăng ký đề tài đã hết chỗ."] });

        if (membership is null)
        {
            membership = new PeriodMember
            {
                PeriodId = periodId,
                UserId = account.Id,
                MemberRole = account.Role == UserRole.Lecturer ? PeriodMemberRole.Lecturer : PeriodMemberRole.Student,
                Status = PeriodMemberStatus.Joined,
                JoinDate = now
            };
            db.PeriodMembers.Add(membership);
        }
        else
        {
            membership.MemberRole = account.Role == UserRole.Lecturer ? PeriodMemberRole.Lecturer : PeriodMemberRole.Student;
            membership.Status = PeriodMemberStatus.Joined;
            membership.JoinDate = now;
            membership.LeaveDate = null;
        }

        await db.SaveChangesAsync(ct);
        AddMembershipAudit("PERIOD_MEMBER_JOINED", membership, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new PeriodMembershipResult(await MemberDtoAsync(membership.Id, ct), true);
    }

    public async Task<PeriodMembershipResult> LeaveAsync(int periodId, CancellationToken ct = default)
    {
        var account = await RequireActiveParticipantAsync(ct);
        var now = Now;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var period = await FindPeriodForUpdateAsync(periodId, ct);

        if (period.OwnerId == account.Id)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Owner không thể rời đợt đăng ký đề tài mình sở hữu.");

        var membership = await db.PeriodMembers
            .SingleOrDefaultAsync(m => m.PeriodId == periodId && m.UserId == account.Id, ct);
        if (membership is null)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Bạn chưa từng tham gia đợt đăng ký đề tài này.");
        if (membership.Status == PeriodMemberStatus.Left)
        {
            await transaction.CommitAsync(ct);
            return new PeriodMembershipResult(await MemberDtoAsync(membership.Id, ct), false);
        }

        await EnsureFutureLeaveConstraintsAsync(periodId, account.Id, ct);
        membership.Status = PeriodMemberStatus.Left;
        membership.LeaveDate = now;
        await db.SaveChangesAsync(ct);
        AddMembershipAudit("PERIOD_MEMBER_LEFT", membership, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new PeriodMembershipResult(await MemberDtoAsync(membership.Id, ct), true);
    }

    public async Task<PagedResult<PeriodMemberDto>> ListMembersAsync(
        int periodId, PeriodMemberListQuery q, CancellationToken ct = default)
    {
        EnsureViewer();
        var period = await db.TopicPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.Id == periodId, ct)
                     ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy đợt đăng ký đề tài.");
        var isAdmin = currentUser.Role == UserRole.Admin;
        var callerJoined = await db.PeriodMembers.AsNoTracking().AnyAsync(
            m => m.PeriodId == periodId && m.UserId == currentUser.UserId && m.Status == PeriodMemberStatus.Joined, ct);
        if (!isAdmin && !callerJoined)
            throw AppException.Forbidden(ErrorCodes.Forbidden,
                "Chỉ Admin hoặc thành viên đang tham gia đợt được xem danh sách thành viên.");
        if (q.Status == PeriodMemberStatus.Left && !isAdmin && period.OwnerId != currentUser.UserId)
            throw AppException.Forbidden(ErrorCodes.Forbidden,
                "Chỉ Owner hoặc Admin được xem thành viên đã rời đợt.");

        var query = db.PeriodMembers.AsNoTracking()
            .Where(m => m.PeriodId == periodId && m.Status == q.Status);
        if (q.SafeKeyword is { } keyword)
            query = query.Where(m => m.User.FullName.Contains(keyword));
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(m => m.JoinDate).ThenBy(m => m.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(m => new PeriodMemberDto(
                m.UserId, m.User.FullName, m.MemberRole,
                m.User.FacultyId, m.User.Faculty == null ? null : m.User.Faculty.Code,
                m.User.Faculty == null ? null : m.User.Faculty.Name,
                m.Status, m.JoinDate, m.LeaveDate))
            .ToListAsync(ct);
        return new PagedResult<PeriodMemberDto>(items, total, q.SafePage, q.SafePageSize);
    }

    public async Task<TopicPeriodMutationResult> UpdateAsync(
        int periodId, UpdateTopicPeriodRequest request, CancellationToken ct = default)
    {
        var now = Now;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var period = await FindPeriodForUpdateAsync(periodId, ct);
        await EnsureActiveOwnerAsync(period, ct);
        EnsureNotEffectivelyClosed(period, now, "Đợt đăng ký đã đóng nên không thể chỉnh sửa.");

        var start = AsUtc(request.StartDate);
        var end = AsUtc(request.EndDate);
        var errors = ValidateUpdate(request, start, end, now);
        if (now >= period.StartDate && start != period.StartDate)
            errors["startDate"] = ["Không thể đổi thời điểm bắt đầu sau khi đợt đã bắt đầu."];
        var joinedCount = await db.PeriodMembers.CountAsync(
            m => m.PeriodId == periodId && m.Status == PeriodMemberStatus.Joined, ct);
        if (request.MaxMember < joinedCount)
            errors["maxMember"] = [$"Không thể giảm sức chứa thấp hơn {joinedCount} thành viên đang tham gia."];
        if (errors.Count > 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Dữ liệu gửi lên không hợp lệ.", errors);

        var name = request.Name.Trim();
        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        var changed = period.Name != name || period.Description != description ||
                      period.MaxMember != request.MaxMember || period.StartDate != start || period.EndDate != end;
        if (changed)
        {
            var previous = new { period.Name, period.Description, period.MaxMember, period.StartDate, period.EndDate };
            period.Name = name;
            period.Description = description;
            period.MaxMember = request.MaxMember;
            period.StartDate = start;
            period.EndDate = end;
            AddPeriodAudit("TOPIC_PERIOD_UPDATED", period.Id, now, new
            {
                Previous = previous,
                Current = new { period.Name, period.Description, period.MaxMember, period.StartDate, period.EndDate }
            });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new TopicPeriodMutationResult(await GetAsync(periodId, ct), changed);
    }

    public Task<TopicPeriodMutationResult> LockAsync(int periodId, CancellationToken ct = default) =>
        SetStatusAsync(periodId, TopicPeriodStatus.Locked, ct);

    public Task<TopicPeriodMutationResult> OpenAsync(int periodId, CancellationToken ct = default) =>
        SetStatusAsync(periodId, TopicPeriodStatus.Open, ct);

    public Task<TopicPeriodMutationResult> CloseAsync(int periodId, CancellationToken ct = default) =>
        SetStatusAsync(periodId, TopicPeriodStatus.Closed, ct);

    public async Task<TopicPeriodMutationResult> SetAllowProposalAsync(
        int periodId, bool allowProposal, CancellationToken ct = default)
    {
        var now = Now;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var period = await FindPeriodForUpdateAsync(periodId, ct);
        await EnsureActiveOwnerAsync(period, ct);
        EnsureNotEffectivelyClosed(period, now, "Đợt đăng ký đã đóng nên không thể đổi cấu hình đề xuất.");

        var changed = period.AllowProposal != allowProposal;
        if (changed)
        {
            var previous = period.AllowProposal;
            period.AllowProposal = allowProposal;
            AddPeriodAudit("TOPIC_PERIOD_ALLOW_PROPOSAL_CHANGED", period.Id, now,
                new { Previous = previous, Current = allowProposal });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new TopicPeriodMutationResult(await GetAsync(periodId, ct), changed);
    }

    public async Task DeleteAsync(int periodId, CancellationToken ct = default)
    {
        var now = Now;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var period = await FindPeriodForUpdateAsync(periodId, ct);
        await EnsureActiveOwnerAsync(period, ct);

        var members = await db.PeriodMembers.Where(m => m.PeriodId == periodId).ToListAsync(ct);
        if (members.Any(m => m.UserId != period.OwnerId))
            throw AppException.Conflict(ErrorCodes.InUse,
                "Không thể xóa đợt đã từng có thành viên khác tham gia.");
        await EnsureNoTopicsBeforeDeleteAsync(periodId, ct);

        AddPeriodAudit("TOPIC_PERIOD_DELETED", period.Id, now,
            new { period.Name, period.OwnerId, period.Status });
        db.PeriodMembers.RemoveRange(members);
        db.TopicPeriods.Remove(period);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task<TopicPeriodMutationResult> SetStatusAsync(
        int periodId, TopicPeriodStatus target, CancellationToken ct)
    {
        var now = Now;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var period = await FindPeriodForUpdateAsync(periodId, ct);
        await EnsureActiveOwnerAsync(period, ct);
        var effective = TopicPeriodRules.EffectiveStatus(period.Status, period.EndDate, now);

        if (effective == target)
        {
            await transaction.CommitAsync(ct);
            return new TopicPeriodMutationResult(await GetAsync(periodId, ct), false);
        }
        if (effective == TopicPeriodStatus.Closed)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Đợt đăng ký đã đóng và không thể mở lại.");

        var valid = (period.Status, target) switch
        {
            (TopicPeriodStatus.Open, TopicPeriodStatus.Locked) => true,
            (TopicPeriodStatus.Locked, TopicPeriodStatus.Open) => true,
            (TopicPeriodStatus.Open or TopicPeriodStatus.Locked, TopicPeriodStatus.Closed) => true,
            _ => false
        };
        if (!valid)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Chuyển trạng thái đợt đăng ký không hợp lệ.");

        var previous = period.Status;
        period.Status = target;
        var action = target switch
        {
            TopicPeriodStatus.Locked => "TOPIC_PERIOD_LOCKED",
            TopicPeriodStatus.Open => "TOPIC_PERIOD_OPENED",
            _ => "TOPIC_PERIOD_CLOSED"
        };
        AddPeriodAudit(action, period.Id, now, new { Previous = previous, Current = target });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new TopicPeriodMutationResult(await GetAsync(periodId, ct), true);
    }

    private async Task EnsureActiveOwnerAsync(TopicPeriod period, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated)
            throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
        if (currentUser.Role != UserRole.Lecturer || period.OwnerId != currentUser.UserId)
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Chỉ Owner của đợt đăng ký được thực hiện thao tác này.");
        var active = await db.Users.AsNoTracking().AnyAsync(u =>
            u.Id == currentUser.UserId && u.Role == UserRole.Lecturer && u.IsActive, ct);
        if (!active)
            throw AppException.Forbidden(ErrorCodes.AccountLocked, "Tài khoản Owner không tồn tại hoặc đã bị khóa.");
    }

    private static void EnsureNotEffectivelyClosed(TopicPeriod period, DateTime now, string message)
    {
        if (TopicPeriodRules.EffectiveStatus(period.Status, period.EndDate, now) == TopicPeriodStatus.Closed)
            throw AppException.Conflict(ErrorCodes.InvalidState, message);
    }

    private static Dictionary<string, string[]> ValidateUpdate(
        UpdateTopicPeriodRequest request, DateTime start, DateTime end, DateTime now)
    {
        var errors = new Dictionary<string, string[]>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) errors["name"] = ["Vui lòng nhập tên đợt đăng ký đề tài."];
        else if (name.Length > 200) errors["name"] = ["Tên đợt tối đa 200 ký tự."];
        if (request.Description?.Trim().Length > 2000) errors["description"] = ["Mô tả tối đa 2000 ký tự."];
        if (request.MaxMember < 1) errors["maxMember"] = ["Số thành viên tối đa phải từ 1 trở lên."];
        if (start >= end) errors["endDate"] = ["Thời điểm kết thúc phải sau thời điểm bắt đầu."];
        else if (end <= now) errors["endDate"] = ["Thời điểm kết thúc phải ở tương lai."];
        return errors;
    }

    private void AddPeriodAudit(string action, int periodId, DateTime now, object details) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = currentUser.UserId,
            Action = action,
            EntityType = "TopicPeriod",
            EntityId = periodId.ToString(),
            Details = JsonSerializer.Serialize(details),
            CreatedAt = now
        });

    private static Task EnsureNoTopicsBeforeDeleteAsync(int periodId, CancellationToken ct)
    {
        // Điểm tích hợp cho Topic mới. PHẦN 3C chưa có bảng Topic mới và không nối nhầm với TopicClass cũ.
        return Task.CompletedTask;
    }

    private async Task<User> RequireActiveParticipantAsync(CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated)
            throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
        if (currentUser.Role is not (UserRole.Lecturer or UserRole.Student))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Admin không thể tham gia hoặc rời đợt đăng ký đề tài.");
        var account = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == currentUser.UserId, ct);
        if (account is null || !account.IsActive || account.Role != currentUser.Role)
            throw AppException.Forbidden(ErrorCodes.AccountLocked, "Tài khoản không tồn tại hoặc đã bị khóa.");
        return account;
    }

    private async Task<TopicPeriod> FindPeriodForUpdateAsync(int periodId, CancellationToken ct)
    {
        TopicPeriod? period;
        if (db.Database.IsRelational())
            period = await db.TopicPeriods
                .FromSqlInterpolated($"SELECT * FROM `topic_periods` WHERE `id` = {periodId} FOR UPDATE")
                .SingleOrDefaultAsync(ct);
        else
            period = await db.TopicPeriods.SingleOrDefaultAsync(p => p.Id == periodId, ct);
        return period ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy đợt đăng ký đề tài.");
    }

    private async Task<PeriodMemberDto> MemberDtoAsync(int memberId, CancellationToken ct) =>
        await db.PeriodMembers.AsNoTracking().Where(m => m.Id == memberId)
            .Select(m => new PeriodMemberDto(
                m.UserId, m.User.FullName, m.MemberRole,
                m.User.FacultyId, m.User.Faculty == null ? null : m.User.Faculty.Code,
                m.User.Faculty == null ? null : m.User.Faculty.Name,
                m.Status, m.JoinDate, m.LeaveDate))
            .SingleAsync(ct);

    private void AddMembershipAudit(string action, PeriodMember membership, DateTime now) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = currentUser.UserId,
            Action = action,
            EntityType = "PeriodMember",
            EntityId = membership.Id.ToString(),
            Details = JsonSerializer.Serialize(new { membership.PeriodId, membership.UserId, membership.MemberRole }),
            CreatedAt = now
        });

    private static Task EnsureFutureLeaveConstraintsAsync(int periodId, int userId, CancellationToken ct)
    {
        // Điểm mở rộng cho Topic mới: chặn rời khi còn TopicMember Approved hoặc đề xuất Pending.
        // PHẦN 3B chưa có mô hình Topic mới và cố ý không nối vào TopicClass/StudentGroup cũ.
        return Task.CompletedTask;
    }

    private IQueryable<PeriodRow> Project(IQueryable<TopicPeriod> query)
    {
        var userId = currentUser.UserId;
        return query.Select(p => new PeriodRow(
            p.Id, p.Name, p.Description, p.OwnerId, p.Owner.FullName, p.IsPublic,
            p.FacultyId, p.Faculty == null ? null : p.Faculty.Code, p.Faculty == null ? null : p.Faculty.Name,
            p.MaxMember, p.Members.Count(m => m.Status == PeriodMemberStatus.Joined), p.Status,
            p.AllowProposal, p.StartDate, p.EndDate,
            p.Members.Where(m => m.UserId == userId).Select(m => (PeriodMemberStatus?)m.Status).SingleOrDefault(),
            p.OwnerId == userId, p.CreatedAt, p.UpdatedAt));
    }

    private TopicPeriodDto ToDto(PeriodRow p)
    {
        var now = Now;
        var status = TopicPeriodRules.EffectiveStatus(p.Status, p.EndDate, now);
        return new TopicPeriodDto(
            p.Id, p.Name, p.Description, p.OwnerId, p.OwnerName, p.IsPublic,
            p.FacultyId, p.FacultyCode, p.FacultyName, p.MaxMember, p.JoinedMemberCount,
            Math.Max(0, p.MaxMember - p.JoinedMemberCount), status,
            TopicPeriodRules.IsRegistrationOpen(status, p.StartDate, p.EndDate, now),
            p.AllowProposal, p.StartDate, p.EndDate, p.MyMembershipStatus, p.IsOwner, p.CreatedAt, p.UpdatedAt);
    }

    private void EnsureViewer()
    {
        if (!currentUser.IsAuthenticated)
            throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
        if (currentUser.Role is not (UserRole.Admin or UserRole.Lecturer or UserRole.Student))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Bạn không có quyền xem đợt đăng ký đề tài.");
    }

    private Dictionary<string, string[]> Validate(CreateTopicPeriodRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        var name = r.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) errors["name"] = ["Vui lòng nhập tên đợt đăng ký đề tài."];
        else if (name.Length > 200) errors["name"] = ["Tên đợt tối đa 200 ký tự."];
        if (r.Description?.Trim().Length > 2000) errors["description"] = ["Mô tả tối đa 2000 ký tự."];
        if (r.MaxMember < 1) errors["maxMember"] = ["Số thành viên tối đa phải từ 1 trở lên."];

        var start = AsUtc(r.StartDate);
        var end = AsUtc(r.EndDate);
        if (start >= end) errors["endDate"] = ["Thời điểm kết thúc phải sau thời điểm bắt đầu."];
        else if (end <= Now) errors["endDate"] = ["Thời điểm kết thúc phải ở tương lai."];
        return errors;
    }

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private sealed record PeriodRow(
        int Id, string Name, string? Description, int OwnerId, string OwnerName, bool IsPublic,
        int? FacultyId, string? FacultyCode, string? FacultyName, int MaxMember, int JoinedMemberCount,
        TopicPeriodStatus Status, bool AllowProposal, DateTime StartDate, DateTime EndDate,
        PeriodMemberStatus? MyMembershipStatus, bool IsOwner, DateTime CreatedAt, DateTime UpdatedAt);
}
