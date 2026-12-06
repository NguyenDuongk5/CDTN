using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Teaching;

/// <summary>
/// Quyền của giảng viên hiện tại trong MỘT lớp. Mọi nghiệp vụ giảng viên đều hỏi ở đây thay vì tự suy ra quyền,
/// để quy tắc phân quyền chỉ nằm một chỗ.
/// </summary>
public sealed record ClassAccess(
    int ClassId,
    string ClassName,
    ClassStatus Status,
    bool IsMain,
    ApprovalPolicy Policy,
    IReadOnlyDictionary<int, LecturerGroupRole> GroupRoles)
{
    public bool IsClosed => Status == ClassStatus.Closed;

    /// <summary>Tạo/sửa nhóm giảng viên, phân công thành viên: chỉ giảng viên phụ trách chính khi lớp chưa đóng.</summary>
    public bool CanManageGroups => CanManageGroupsFor(IsMain, Status);

    /// <summary>Nguồn chính sách duy nhất dùng cho cả kiểm tra mutation và capability trả về DTO.</summary>
    public static bool CanManageGroupsFor(bool isMain, ClassStatus status) =>
        isMain && status != ClassStatus.Closed;

    public bool IsMemberOf(int groupId) => GroupRoles.ContainsKey(groupId);

    /// <summary>Tạo/sửa/ẩn chủ đề và cập nhật tiến độ: giảng viên phụ trách chính hoặc mọi thành viên của nhóm.</summary>
    public bool CanEditTopics(int groupId) => IsMain || IsMemberOf(groupId);

    public bool CanUpdateProgress(int groupId) => IsMain || IsMemberOf(groupId);

    /// <summary>Duyệt/từ chối yêu cầu và gỡ chủ đề: theo approval_policy của lớp. Giảng viên phụ trách chính luôn có quyền.</summary>
    public bool CanReview(int groupId) => IsMain || Policy switch
    {
        ApprovalPolicy.MainLecturerOnly => false,
        ApprovalPolicy.AnyGroupMember => IsMemberOf(groupId),
        _ => GroupRoles.TryGetValue(groupId, out var role) && role == LecturerGroupRole.Leader
    };

    public void RequireManageGroups()
    {
        if (CanManageGroups) return;
        if (IsMain && IsClosed)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Lớp đã đóng nên không thể quản lý nhóm giảng viên.");
        throw AppException.Forbidden(ErrorCodes.Forbidden,
            "Chỉ giảng viên phụ trách chính của lớp mới được thực hiện thao tác này.");
    }

    public void RequireEditTopics(int groupId)
    {
        if (!CanEditTopics(groupId))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Bạn không thuộc nhóm giảng viên này nên không thể quản lý chủ đề của nhóm.");
    }

    public void RequireReview(int groupId)
    {
        if (!CanReview(groupId))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Bạn không có quyền xét duyệt theo quy định của lớp này.");
    }

    public void RequireUpdateProgress(int groupId)
    {
        if (!CanUpdateProgress(groupId))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Bạn không thuộc nhóm giảng viên phụ trách chủ đề này.");
    }

    /// <summary>Lớp đã đóng chỉ còn xem và cập nhật tiến độ.</summary>
    public void RequireNotClosed(string action = "thực hiện thao tác này")
    {
        if (IsClosed) throw AppException.Conflict(ErrorCodes.InvalidState, $"Lớp đã đóng nên không thể {action}.");
    }
}

public interface ILecturerAccess
{
    Task<ClassAccess> ForClassAsync(int classId, CancellationToken ct = default);
    Task<ClassAccess> ForGroupAsync(int groupId, CancellationToken ct = default);
    Task<ClassAccess> ForTopicAsync(int topicId, CancellationToken ct = default);
}

public sealed class LecturerAccess : ILecturerAccess
{
    private readonly AppDbContext db;
    private readonly ICurrentUser user;
    private readonly IClassViewAccess classView;

    public LecturerAccess(AppDbContext db, ICurrentUser user, IClassViewAccess classView)
    {
        this.db = db;
        this.user = user;
        this.classView = classView;
    }

    public LecturerAccess(AppDbContext db, ICurrentUser user)
        : this(db, user, new ClassViewAccess(db, user)) { }

    private const string NotFoundMessage = "Không tìm thấy dữ liệu hoặc bạn không được phân công trong lớp này.";

    /// <summary>Không thuộc lớp thì trả 404 (không phải 403) để không lộ việc lớp/nhóm/chủ đề có tồn tại hay không.</summary>
    public async Task<ClassAccess> ForClassAsync(int classId, CancellationToken ct = default)
    {
        var me = user.UserId;
        var visible = await classView.VisibleClassesAsync(ct: ct);
        var c = await visible.Where(x => x.Id == classId)
            .Select(x => new { x.Name, x.Status, x.MainLecturerId, x.ApprovalPolicy })
            .SingleOrDefaultAsync(ct);
        if (c is null) throw AppException.NotFound(ErrorCodes.NotFound, NotFoundMessage);

        var roles = await db.LecturerGroupMembers.AsNoTracking()
            .Where(m => m.LecturerId == me && m.Group.ClassId == classId && m.Group.IsActive)
            .Select(m => new { m.GroupId, m.Role })
            .ToListAsync(ct);

        var isMain = c.MainLecturerId == me;
        if (!isMain && roles.Count == 0) throw AppException.NotFound(ErrorCodes.NotFound, NotFoundMessage);

        return new ClassAccess(classId, c.Name, c.Status, isMain, c.ApprovalPolicy,
            roles.ToDictionary(r => r.GroupId, r => r.Role));
    }

    public async Task<ClassAccess> ForGroupAsync(int groupId, CancellationToken ct = default)
    {
        var classId = await db.LecturerGroups.AsNoTracking().Where(g => g.Id == groupId)
            .Select(g => (int?)g.ClassId).SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, NotFoundMessage);
        return await ForClassAsync(classId, ct);
    }

    public async Task<ClassAccess> ForTopicAsync(int topicId, CancellationToken ct = default)
    {
        var classId = await db.Topics.AsNoTracking().Where(t => t.Id == topicId)
            .Select(t => (int?)t.ClassId).SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, NotFoundMessage);
        return await ForClassAsync(classId, ct);
    }
}
