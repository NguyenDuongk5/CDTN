using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.Students;

internal sealed record StudentGroupMembershipEvaluation(bool Allowed, string? ErrorCode, string? Message)
{
    public static readonly StudentGroupMembershipEvaluation Success = new(true, null, null);
}

internal static class StudentGroupMembershipRules
{
    public static StudentGroupMembershipEvaluation Evaluate(
        ClassStatus classStatus, StudentGroupStatus groupStatus, ProgressStatus progressStatus,
        DateTime? unassignedAt, DateTime? reservationExpiresAt, DateTime now)
    {
        if (!ClassStatusRules.CanChangeGroupMembership(classStatus))
            return Invalid("Lớp chuyên đề không ở trạng thái mở.");
        if (groupStatus != StudentGroupStatus.Active || unassignedAt is not null)
            return Invalid("Nhóm hoặc assignment không còn hiệu lực.");
        if (progressStatus != ProgressStatus.NotStarted)
            return Invalid("Chỉ có thể thay đổi thành viên trước khi bắt đầu thực hiện.");
        if (reservationExpiresAt is { } expiresAt && now >= expiresAt)
            return new(false, ErrorCodes.ReservationExpired,
                "Thời hạn giữ chỗ của nhóm đã hết. Vui lòng chờ hệ thống giải phóng chỗ.");
        return StudentGroupMembershipEvaluation.Success;
    }

    private static StudentGroupMembershipEvaluation Invalid(string message) =>
        new(false, ErrorCodes.InvalidState, message);
}
