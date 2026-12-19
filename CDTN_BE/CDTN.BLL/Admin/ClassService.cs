using System.Linq.Expressions;
using System.Text.Json;
using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Admin;

public interface IClassService
{
    Task<PagedResult<ClassDto>> ListAsync(ClassListQuery q, CancellationToken ct = default);
    Task<ClassDto> GetAsync(int id, CancellationToken ct = default);
    Task<ClassDto> CreateAsync(CreateClassRequest r, CancellationToken ct = default);
    Task<ClassDto> UpdateAsync(int id, UpdateClassRequest r, CancellationToken ct = default);
    Task<ClassDto> SetMainLecturerAsync(int id, int lecturerId, CancellationToken ct = default);
    Task<ClassDto> OpenAsync(int id, CancellationToken ct = default);
    Task<ChangeClassStatusResult> LockAsync(int id, CancellationToken ct = default);
    Task<ChangeClassStatusResult> UnlockAsync(int id, CancellationToken ct = default);
    Task<CloseClassResult> CloseAsync(int id, CancellationToken ct = default);

    Task<PagedResult<ClassStudentDto>> ListStudentsAsync(int classId, ClassStudentListQuery q, CancellationToken ct = default);
    Task<AddStudentsResult> AddStudentsAsync(int classId, IReadOnlyCollection<int> studentIds, CancellationToken ct = default);
    Task RemoveStudentAsync(int classId, int studentId, CancellationToken ct = default);
}

/// <summary>Nghiệp vụ Admin về Lớp chuyên đề. Mọi quy tắc đều kiểm tra ở đây, không phụ thuộc giao diện.</summary>
public sealed class ClassService : IClassService
{
    private readonly AppDbContext db;
    private readonly ICurrentUser currentUser;
    private readonly TimeProvider clock;
    private readonly IClassViewAccess classView;

    public ClassService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock, IClassViewAccess classView)
    {
        this.db = db; this.currentUser = currentUser; this.clock = clock; this.classView = classView;
    }

    public ClassService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock)
        : this(db, currentUser, clock, new ClassViewAccess(db, currentUser)) { }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static readonly Expression<Func<TopicClass, ClassDto>> ToDto = c => new ClassDto(
        c.Id, c.Code, c.Name, c.Semester, c.AcademicYear, c.Description,
        c.FacultyId, c.Faculty == null ? null : c.Faculty.Code, c.Faculty == null ? null : c.Faculty.Name, c.Status,
        c.MainLecturerId, c.MainLecturer == null ? null : c.MainLecturer.User.FullName,
        c.RegistrationStart, c.RegistrationEnd, c.ReservationDurationHours, c.MinGroupSize, c.MaxGroupSize, c.AllowProposal, c.ApprovalPolicy,
        c.Students.Count(s => s.RemovedAt == null), c.ClosedAt, c.CreatedAt);

    public async Task<PagedResult<ClassDto>> ListAsync(ClassListQuery q, CancellationToken ct = default)
    {
        var query = await classView.VisibleClassesAsync(ct: ct);
        if (q.Status is { } status) query = query.Where(c => c.Status == status);
        if (q.SafeKeyword is { } k)
            query = query.Where(c => c.Code.Contains(k) || c.Name.Contains(k) || c.Semester.Contains(k) || c.AcademicYear.Contains(k));

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip((q.SafePage - 1) * q.SafePageSize).Take(q.SafePageSize)
            .Select(ToDto).ToListAsync(ct);
        return new PagedResult<ClassDto>(items, total, q.SafePage, q.SafePageSize);
    }

    public async Task<ClassDto> GetAsync(int id, CancellationToken ct = default)
    {
        var query = await classView.VisibleClassesAsync(ct: ct);
        return await query.Where(c => c.Id == id).Select(ToDto).SingleOrDefaultAsync(ct) ?? throw ClassNotFound();
    }

    public async Task<ClassDto> CreateAsync(CreateClassRequest r, CancellationToken ct = default)
    {
        var code = r.Code.Trim();
        if (await db.TopicClasses.AnyAsync(c => c.Code == code, ct))
            throw Duplicate("code", "Mã lớp đã tồn tại.");
        await EnsureFacultyAsync(r.FacultyId, ct);
        if (r.MainLecturerId is { } lecturerId) await EnsureAssignableLecturerAsync(lecturerId, ct);

        var entity = new TopicClass { Status = ClassStatus.Draft, MainLecturerId = r.MainLecturerId, CreatedById = currentUser.UserId };
        Apply(entity, r, code);
        db.TopicClasses.Add(entity);
        await db.SaveChangesAsync(ct);

        if (r.MainLecturerId is not null)
        {
            Audit("CLASS_MAIN_LECTURER_ASSIGNED", entity.Id, new { from = (int?)null, to = r.MainLecturerId });
            await db.SaveChangesAsync(ct);
        }
        return await GetAsync(entity.Id, ct);
    }

    public async Task<ClassDto> UpdateAsync(int id, UpdateClassRequest r, CancellationToken ct = default)
    {
        var entity = await FindAsync(id, ct);
        EnsureNotClosed(entity, "Lớp đã đóng nên không thể chỉnh sửa.");

        var code = r.Code.Trim();
        if (await db.TopicClasses.AnyAsync(c => c.Code == code && c.Id != id, ct))
            throw Duplicate("code", "Mã lớp đã tồn tại.");
        await EnsureFacultyAsync(r.FacultyId, ct);

        // Không cho giảm số thành viên tối đa nếu đang có nhóm sinh viên vượt giới hạn mới.
        if (r.MaxGroupSize < entity.MaxGroupSize)
        {
            var sizes = await db.StudentGroupMembers
                .Where(m => m.ClassId == id && m.LeftAt == null && m.Group.Status == StudentGroupStatus.Active)
                .GroupBy(m => m.GroupId).Select(g => g.Count()).ToListAsync(ct);
            var largest = sizes.Count == 0 ? 0 : sizes.Max();
            if (largest > r.MaxGroupSize)
                throw new AppException(409, ErrorCodes.InUse,
                    $"Không thể giảm số thành viên tối đa xuống {r.MaxGroupSize} vì đang có nhóm sinh viên {largest} thành viên.",
                    new Dictionary<string, string[]> { ["maxGroupSize"] = [$"Hiện có nhóm {largest} thành viên."] });
        }

        // Lớp đang mở phải luôn có đủ thông tin để sinh viên đăng ký.
        if (entity.Status == ClassStatus.Open && (r.RegistrationStart is null || r.RegistrationEnd is null))
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Lớp đang mở phải có thời hạn đăng ký.",
                new Dictionary<string, string[]> { ["registrationEnd"] = ["Lớp đang mở phải có thời hạn đăng ký."] });

        Apply(entity, r, code);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ClassDto> SetMainLecturerAsync(int id, int lecturerId, CancellationToken ct = default)
    {
        var entity = await FindAsync(id, ct);
        EnsureNotClosed(entity, "Lớp đã đóng nên không thể đổi giảng viên phụ trách chính.");
        if (entity.MainLecturerId == lecturerId) return await GetAsync(id, ct);

        await EnsureAssignableLecturerAsync(lecturerId, ct);
        var previous = entity.MainLecturerId;
        entity.MainLecturerId = lecturerId;
        Audit("CLASS_MAIN_LECTURER_CHANGED", id, new { from = previous, to = lecturerId });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ClassDto> OpenAsync(int id, CancellationToken ct = default)
    {
        var entity = await FindAsync(id, ct);
        if (entity.Status != ClassStatus.Draft)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Chỉ có thể mở lớp đang ở trạng thái nháp.");

        var missing = new Dictionary<string, string[]>();
        if (entity.MainLecturerId is null) missing["mainLecturerId"] = ["Cần phân công giảng viên phụ trách chính."];
        if (entity.RegistrationStart is null || entity.RegistrationEnd is null)
            missing["registrationEnd"] = ["Cần thiết lập thời hạn đăng ký."];
        if (missing.Count > 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                "Chưa đủ điều kiện mở lớp: cần có giảng viên phụ trách chính và thời hạn đăng ký.", missing);

        // Giảng viên phụ trách chính phải còn hoạt động tại thời điểm mở lớp.
        await EnsureAssignableLecturerAsync(entity.MainLecturerId!.Value, ct);

        entity.Status = ClassStatus.Open;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public Task<ChangeClassStatusResult> LockAsync(int id, CancellationToken ct = default) =>
        ChangeStatusAsync(id, ClassStatus.Open, ClassStatus.Locked, "khóa", ct);

    public Task<ChangeClassStatusResult> UnlockAsync(int id, CancellationToken ct = default) =>
        ChangeStatusAsync(id, ClassStatus.Locked, ClassStatus.Open, "mở khóa", ct);

    private async Task<ChangeClassStatusResult> ChangeStatusAsync(
        int id, ClassStatus source, ClassStatus target, string action, CancellationToken ct)
    {
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var entity = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={id} FOR UPDATE")
                .SingleOrDefaultAsync(ct)
            : await db.TopicClasses.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null) throw ClassNotFound();
        if (entity.Status == target)
        {
            if (tx is not null) await tx.CommitAsync(ct);
            return new(await GetAsync(id, ct), false);
        }
        if (entity.Status != source)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                $"Không thể {action} lớp đang ở trạng thái {entity.Status}.");

        if (target == ClassStatus.Open)
        {
            var missing = new Dictionary<string, string[]>();
            if (entity.MainLecturerId is null)
                missing["mainLecturerId"] = ["Cần phân công giảng viên phụ trách chính."];
            if (entity.RegistrationStart is null || entity.RegistrationEnd is null)
                missing["registrationEnd"] = ["Cần thiết lập thời hạn đăng ký."];
            if (missing.Count > 0)
                throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                    "Chưa đủ điều kiện mở khóa lớp.", missing);
            await EnsureAssignableLecturerAsync(entity.MainLecturerId!.Value, ct);
        }

        entity.Status = target;
        Audit(target == ClassStatus.Locked ? "CLASS_LOCKED" : "CLASS_UNLOCKED", id,
            new { from = source, to = target });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new(await GetAsync(id, ct), true);
    }

    public async Task<CloseClassResult> CloseAsync(int id, CancellationToken ct = default)
    {
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var entity = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={id} FOR UPDATE")
                .SingleOrDefaultAsync(ct)
            : await db.TopicClasses.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
            throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề.");
        if (entity.Status is not (ClassStatus.Open or ClassStatus.Locked))
            throw AppException.Conflict(ErrorCodes.InvalidState, "Chỉ có thể đóng lớp đang mở hoặc đã khóa.");

        var now = Now;
        entity.Status = ClassStatus.Closed;
        entity.ClosedAt = now;

        // Hủy các yêu cầu/lời mời còn chờ, giữ nguyên lịch sử (không xóa dòng nào). Tất cả nằm trong một lần SaveChanges.
        var pending = await db.TopicRequests.Where(r => r.ClassId == id && r.Status == RequestStatus.Pending).ToListAsync(ct);
        foreach (var req in pending)
        {
            req.Status = RequestStatus.Cancelled;
            req.ClosedReason = RequestClosedReason.ClassClosed;
            req.ClosedAt = now;
        }

        var invitations = await db.StudentGroupInvitations
            .Where(i => i.ClassId == id && i.Status == InvitationStatus.Pending).ToListAsync(ct);
        foreach (var inv in invitations)
        {
            inv.Status = InvitationStatus.Cancelled;
            inv.RespondedAt = now;
        }

        var groupIds = pending.Where(r => r.StudentGroupId.HasValue)
            .Select(r => r.StudentGroupId!.Value).Distinct().ToList();
        var recipients = groupIds.Count == 0
            ? new List<int>()
            : await db.StudentGroupMembers.Where(m => groupIds.Contains(m.GroupId) && m.LeftAt == null)
                .Select(m => m.StudentId).Distinct().ToListAsync(ct);
        recipients.AddRange(pending.Where(r => !r.StudentGroupId.HasValue).Select(r => r.SubmittedById));
        foreach (var userId in recipients.Distinct())
            db.Notifications.Add(new Notification
            {
                UserId = userId,
                Type = "REQUEST_CANCELLED_CLASS_CLOSED",
                Title = "Lớp chuyên đề đã đóng",
                Content = $"Lớp {entity.Name} đã đóng. Yêu cầu đăng ký hoặc đề xuất đang chờ của nhóm bạn đã bị hủy.",
                CreatedAt = now
            });

        Audit("CLASS_CLOSED", id, new { cancelledRequests = pending.Count, cancelledInvitations = invitations.Count });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new CloseClassResult(await GetAsync(id, ct), pending.Count, invitations.Count);
    }

    // ---------- Sinh viên trong lớp ----------

    public async Task<PagedResult<ClassStudentDto>> ListStudentsAsync(
        int classId,
        ClassStudentListQuery q,
        CancellationToken ct = default)
    {
        await EnsureClassExistsAsync(classId, ct);

        var query = db.ClassStudents
            .AsNoTracking()
            .Where(cs => cs.ClassId == classId && cs.RemovedAt == null);

        // Giữ nguyên chức năng tìm kiếm hiện tại.
        if (q.SafeKeyword is { } k)
        {
            query = query.Where(cs =>
                cs.Student.StudentCode.Contains(k) ||
                cs.Student.User.FullName.Contains(k) ||
                cs.Student.User.Username.Contains(k));
        }

        // Tổng số sinh viên sau khi lọc.
        var total = await query.CountAsync(ct);

        // Lấy sinh viên và thông tin nhóm tương ứng.
        var rows = await query
            .OrderBy(cs => cs.Student.User.FullName)
            .ThenBy(cs => cs.StudentId)
            .Skip((q.SafePage - 1) * q.SafePageSize)
            .Take(q.SafePageSize)
            .Select(cs => new
            {
                cs.StudentId,
                Username = cs.Student.User.Username,
                FullName = cs.Student.User.FullName,
                cs.Student.StudentCode,
                cs.Student.AdministrativeClass,
                cs.Student.Major,
                cs.Student.Cohort,
                IsActive = cs.Student.User.IsActive,
                cs.AddedAt,

                Group = db.StudentGroupMembers
                    .Where(m =>
                        m.ClassId == classId &&
                        m.StudentId == cs.StudentId &&
                        m.LeftAt == null)
                    .Select(m => new
                    {
                        GroupId = m.GroupId,
                        GroupName = m.Group.Name,
                        GroupStatus = m.Group.Status,
                        LeaderStudentId = m.Group.LeaderStudentId,

                        LeaderName = db.Users
                            .Where(u => u.Id == m.Group.LeaderStudentId)
                            .Select(u => u.FullName)
                            .FirstOrDefault()
                    })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        // Chuyển kết quả sang DTO.
        var items = rows.Select(row =>
            new ClassStudentDto(
                row.StudentId,
                row.Username,
                row.FullName,
                row.StudentCode,
                row.AdministrativeClass,
                row.Major,
                row.Cohort,
                row.IsActive,
                row.AddedAt,

                row.Group != null,
                row.Group?.GroupId,
                row.Group?.GroupName,
                row.Group?.GroupStatus,
                row.Group?.LeaderStudentId,
                row.Group?.LeaderName,

                row.Group?.LeaderStudentId == row.StudentId
            ))
            .ToList();

        return new PagedResult<ClassStudentDto>(
            items,
            total,
            q.SafePage,
            q.SafePageSize);
    }

    public async Task<AddStudentsResult> AddStudentsAsync(int classId, IReadOnlyCollection<int> studentIds, CancellationToken ct = default)
    {
        var entity = await FindAsync(classId, ct);
        EnsureNotClosed(entity, "Lớp đã đóng nên không thể thêm sinh viên.");

        var ids = studentIds.Distinct().ToList();
        var valid = await db.Users.Where(u => ids.Contains(u.Id) && u.Role == UserRole.Student && u.IsActive)
            .Select(u => u.Id).ToListAsync(ct);
        var invalid = ids.Except(valid).ToList();
        if (invalid.Count > 0)
            throw AppException.BadRequest(ErrorCodes.InvalidReference,
                "Có sinh viên không tồn tại hoặc tài khoản đã bị khóa. Vui lòng tải lại danh sách và chọn lại.",
                new Dictionary<string, string[]> { ["studentIds"] = [$"Không hợp lệ: {string.Join(", ", invalid)}"] });

        var existing = await db.ClassStudents.Where(cs => cs.ClassId == classId && ids.Contains(cs.StudentId)).ToListAsync(ct);
        var now = Now;
        int added = 0, restored = 0, already = 0;

        foreach (var id in ids)
        {
            var row = existing.SingleOrDefault(cs => cs.StudentId == id);
            if (row is null)
            {
                db.ClassStudents.Add(new ClassStudent { ClassId = classId, StudentId = id, AddedById = currentUser.UserId, AddedAt = now });
                added++;
            }
            else if (row.RemovedAt is not null)
            {
                // Thêm lại sinh viên từng bị gỡ: giữ nguyên dòng cũ để không mất liên kết lịch sử.
                row.RemovedAt = null;
                row.RemovedById = null;
                row.AddedById = currentUser.UserId;
                row.AddedAt = now;
                restored++;
            }
            else already++;
        }

        await db.SaveChangesAsync(ct);
        return new AddStudentsResult(added, restored, already);
    }

    public async Task RemoveStudentAsync(int classId, int studentId, CancellationToken ct = default)
    {
        var entity = await FindAsync(classId, ct);
        EnsureNotClosed(entity, "Lớp đã đóng nên không thể gỡ sinh viên.");

        var row = await db.ClassStudents.SingleOrDefaultAsync(cs => cs.ClassId == classId && cs.StudentId == studentId && cs.RemovedAt == null, ct)
                  ?? throw AppException.NotFound(ErrorCodes.NotFound, "Sinh viên không thuộc lớp này.");

        if (await db.StudentGroupMembers.AnyAsync(m => m.ClassId == classId && m.StudentId == studentId && m.LeftAt == null, ct))
            throw AppException.Conflict(ErrorCodes.InUse, "Không thể gỡ sinh viên đang thuộc một nhóm thực hiện chuyên đề trong lớp này.");

        row.RemovedAt = Now;
        row.RemovedById = currentUser.UserId;
        Audit("CLASS_STUDENT_REMOVED", classId, new { studentId });
        await db.SaveChangesAsync(ct);
    }

    // ---------- Hỗ trợ ----------
    private async Task<TopicClass> FindAsync(int id, CancellationToken ct) =>
        await db.TopicClasses.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw ClassNotFound();

    private async Task EnsureClassExistsAsync(int id, CancellationToken ct)
    {
        if (!await db.TopicClasses.AnyAsync(c => c.Id == id, ct)) throw ClassNotFound();
    }

    private async Task EnsureAssignableLecturerAsync(int lecturerId, CancellationToken ct)
    {
        var ok = await db.Users.AnyAsync(u => u.Id == lecturerId && u.Role == UserRole.Lecturer && u.IsActive, ct);
        if (!ok)
            throw AppException.BadRequest(ErrorCodes.InvalidReference, "Giảng viên không tồn tại hoặc tài khoản đã bị khóa.",
                new Dictionary<string, string[]> { ["lecturerId"] = ["Giảng viên không hợp lệ."] });
    }

    private static void EnsureNotClosed(TopicClass c, string message)
    {
        if (c.Status == ClassStatus.Closed) throw AppException.Conflict(ErrorCodes.InvalidState, message);
    }

    private static void Apply(TopicClass entity, UpdateClassRequest r, string code)
    {
        entity.Code = code;
        entity.Name = r.Name.Trim();
        entity.Semester = r.Semester.Trim();
        entity.AcademicYear = r.AcademicYear.Trim();
        entity.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        entity.FacultyId = r.FacultyId;
        entity.RegistrationStart = r.RegistrationStart;
        entity.RegistrationEnd = r.RegistrationEnd;
        entity.ReservationDurationHours = r.ReservationDurationHours;
        entity.MinGroupSize = r.MinGroupSize;
        entity.MaxGroupSize = r.MaxGroupSize;
        entity.AllowProposal = r.AllowProposal;
        entity.ApprovalPolicy = r.ApprovalPolicy;
    }

    private async Task EnsureFacultyAsync(int? facultyId, CancellationToken ct)
    {
        if (facultyId is null || !await db.Faculties.AnyAsync(f => f.Id == facultyId.Value, ct))
            throw AppException.BadRequest(ErrorCodes.InvalidReference, "Vui lòng chọn khoa hợp lệ.",
                new Dictionary<string, string[]> { ["facultyId"] = ["Khoa không tồn tại hoặc chưa được chọn."] });
    }

    private void Audit(string action, int classId, object details) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = currentUser.UserId,
            Action = action,
            EntityType = "TopicClass",
            EntityId = classId.ToString(),
            Details = JsonSerializer.Serialize(details),
            CreatedAt = Now
        });

    private static AppException ClassNotFound() => AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề.");

    private static AppException Duplicate(string field, string message) =>
        new(409, ErrorCodes.Duplicate, message, new Dictionary<string, string[]> { [field] = [message] });
}
