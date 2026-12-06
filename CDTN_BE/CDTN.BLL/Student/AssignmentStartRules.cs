using CDTN.DAL.Enums;
using CDTN.BLL.Common;

namespace CDTN.BLL.Students;

internal sealed record AssignmentStartEvaluation(bool CanStart, string? ErrorCode, string? Message)
{
    public static readonly AssignmentStartEvaluation Allowed = new(true, null, null);
}

internal static class AssignmentStartRules
{
    public static AssignmentStartEvaluation Evaluate(
        ClassStatus classStatus, StudentGroupStatus groupStatus, ProgressStatus progressStatus,
        DateTime? unassignedAt, DateTime? reservationExpiresAt, DateTime now,
        int? topicMaxMember, int classMinGroupSize, int classMaxGroupSize,
        int memberCount, int invalidMemberCount)
    {
        if (!ClassStatusRules.CanStartAssignment(classStatus))
            return Invalid("Lớp chuyên đề không ở trạng thái mở.");
        if (groupStatus != StudentGroupStatus.Active || unassignedAt is not null)
            return Invalid("Nhóm hoặc assignment không còn hiệu lực.");
        if (progressStatus != ProgressStatus.NotStarted)
            return Invalid("Assignment đã được bắt đầu hoặc đã chuyển sang trạng thái khác.");
        if (reservationExpiresAt is { } expiresAt && now >= expiresAt)
            return new(false, ErrorCodes.ReservationExpired,
                "Thời hạn giữ chỗ của nhóm đã hết. Vui lòng chờ hệ thống giải phóng chỗ.");
        if (topicMaxMember is null)
            return Invalid("Chủ đề legacy chưa có giới hạn thành viên.");
        if (invalidMemberCount > 0)
            return new(false, ErrorCodes.InvalidMember,
                "Nhóm có thành viên đã bị gỡ khỏi lớp, bị khóa hoặc không còn vai trò sinh viên hợp lệ.");
        if (memberCount < classMinGroupSize)
            return new(false, ErrorCodes.InsufficientMembers,
                $"Nhóm cần ít nhất {classMinGroupSize} thành viên hợp lệ để bắt đầu.");
        var maximum = Math.Min(topicMaxMember.Value, classMaxGroupSize);
        if (memberCount > maximum)
            return new(false, ErrorCodes.GroupFull,
                $"Nhóm có {memberCount} thành viên, vượt giới hạn {maximum}.");
        return AssignmentStartEvaluation.Allowed;
    }

    private static AssignmentStartEvaluation Invalid(string message) =>
        new(false, ErrorCodes.InvalidState, message);
}
