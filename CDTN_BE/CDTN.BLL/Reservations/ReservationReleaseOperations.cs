using System.Text.Json;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Reservations;

internal static class ReservationReleaseOperations
{
    public static async Task ApplyAsync(AppDbContext db, Topic topic, StudentGroup group,
        TopicAssignment assignment, DateTime now, int? actorUserId, string reason, bool expired,
        CancellationToken ct)
    {
        assignment.UnassignedById = actorUserId;
        assignment.UnassignedAt = now;
        assignment.UnassignReason = reason;
        group.Status = StudentGroupStatus.Disbanded;
        group.DisbandedAt = now;
        var memberships = await db.StudentGroupMembers.Where(m => m.GroupId == group.Id && m.LeftAt == null)
            .OrderBy(m => m.Id).ToListAsync(ct);
        foreach (var m in memberships) { m.LeftAt = now; m.LeaveReason = MemberLeaveReason.Disbanded; }
        var invitations = await db.StudentGroupInvitations.Where(i => i.GroupId == group.Id && i.Status == InvitationStatus.Pending)
            .OrderBy(i => i.Id).ToListAsync(ct);
        foreach (var i in invitations) { i.Status = InvitationStatus.Cancelled; i.RespondedAt = now; }
        var groupRequests = await db.TopicRequests.Where(r => r.StudentGroupId == group.Id && r.Status == RequestStatus.Pending)
            .OrderBy(r => r.Id).ToListAsync(ct);
        foreach (var r in groupRequests)
        {
            r.Status = RequestStatus.Cancelled; r.ClosedReason = RequestClosedReason.GroupDisbanded; r.ClosedAt = now;
            r.ReviewNote = expired ? "Nhóm đã bị giải tán do thời hạn giữ chỗ đã hết." : "Nhóm đã bị giải tán khi giải phóng chỗ.";
        }
        var hidden = 0;
        if (topic.Source == TopicSource.Proposal)
        {
            topic.Status = TopicStatus.Hidden;
            topic.RegistrationStatus = TopicRegistrationStatus.Locked;
            var pending = await db.TopicRequests.Where(r => r.TopicId == topic.Id && r.Status == RequestStatus.Pending
                    && (r.StudentGroupId == null || r.StudentGroupId != group.Id)).OrderBy(r => r.Id).ToListAsync(ct);
            foreach (var r in pending)
            {
                r.Status = RequestStatus.Rejected; r.ClosedReason = RequestClosedReason.TopicHidden; r.ClosedAt = now;
                r.ReviewNote = expired ? "Chủ đề đề xuất đã bị ẩn do lượt giữ chỗ hết hạn." : "Chủ đề đề xuất đã bị ẩn sau khi giải phóng chỗ.";
            }
            hidden = pending.Count;
            var recipients = pending.Where(r => !r.StudentGroupId.HasValue).Select(r => r.SubmittedById).ToList();
            var pendingGroupIds = pending.Where(r => r.StudentGroupId.HasValue)
                .Select(r => r.StudentGroupId!.Value).Distinct().ToList();
            if (pendingGroupIds.Count > 0)
                recipients.AddRange(await db.StudentGroupMembers
                    .Where(m => pendingGroupIds.Contains(m.GroupId) && m.LeftAt == null)
                    .Select(m => m.StudentId).Distinct().ToListAsync(ct));
            foreach (var studentId in recipients.Distinct())
                db.Notifications.Add(new Notification { UserId = studentId,
                    Type = "REQUEST_REJECTED_TOPIC_HIDDEN", Title = "Yêu cầu đăng ký chủ đề bị từ chối",
                    Content = $"Chủ đề \"{topic.Title}\" đã bị ẩn sau khi chỗ giữ được giải phóng.", CreatedAt = now });
        }
        var type = expired ? "TOPIC_RESERVATION_EXPIRED" : "TOPIC_RESERVATION_RELEASED";
        foreach (var studentId in memberships.Select(m => m.StudentId).Distinct())
            db.Notifications.Add(new Notification { UserId = studentId, Type = type,
                Title = expired ? "Thời hạn giữ chỗ đã hết" : "Chủ đề giữ chỗ đã được giải phóng",
                Content = $"Lượt giữ chủ đề \"{topic.Title}\" đã kết thúc. Lý do: {reason}", CreatedAt = now });
        db.AuditLogs.Add(new AuditLog { ActorUserId = actorUserId, Action = type,
            EntityType = "TopicAssignment", EntityId = assignment.Id.ToString(), CreatedAt = now,
            Details = JsonSerializer.Serialize(new { assignmentId = assignment.Id, topicId = topic.Id, groupId = group.Id,
                endedMemberships = memberships.Count, cancelledInvitations = invitations.Count,
                cancelledGroupRequests = groupRequests.Count, rejectedTopicRequests = hidden }) });
    }
}
