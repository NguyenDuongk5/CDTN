using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Reservations;

public interface IReservationExpirationProcessor
{
    Task<int> ProcessReminderBatchAsync(int batchSize = 50, CancellationToken ct = default);
    Task<int> ProcessDueBatchAsync(int batchSize = 50, CancellationToken ct = default);
}

public sealed class ReservationExpirationProcessor(AppDbContext db, TimeProvider clock) : IReservationExpirationProcessor
{
    public static DateTime ReminderStartsAt(DateTime assignedAt, DateTime expiresAt)
    {
        var duration = expiresAt - assignedAt;
        var lead = duration < TimeSpan.FromHours(24) ? TimeSpan.FromTicks(duration.Ticks / 2) : TimeSpan.FromHours(24);
        return expiresAt - lead;
    }

    public async Task<int> ProcessReminderBatchAsync(int batchSize = 50, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var candidates = await db.TopicAssignments.AsNoTracking()
            .Where(a => a.ReservationExpiresAt != null && a.ReservationExpiresAt > now
                && a.ReservationExpiresAt <= now.AddHours(24) && a.UnassignedAt == null
                && a.ProgressStatus == ProgressStatus.NotStarted
                && a.ReservationRemindedForExpiresAt != a.ReservationExpiresAt
                && a.StudentGroup.Status == StudentGroupStatus.Active && a.StudentGroup.Class.Status == ClassStatus.Open)
            .OrderBy(a => a.ReservationExpiresAt).ThenBy(a => a.Id)
            .Select(a => new { a.Id, a.AssignedAt, ExpiresAt = a.ReservationExpiresAt!.Value }).ToListAsync(ct);
        var ids = candidates.Where(a => now >= ReminderStartsAt(a.AssignedAt, a.ExpiresAt)).Select(a => a.Id)
            .Take(Math.Clamp(batchSize, 1, 500)).ToList();
        var count = 0;
        foreach (var id in ids) { db.ChangeTracker.Clear(); if (await ProcessReminderAsync(id, ct)) count++; }
        return count;
    }

    public async Task<int> ProcessDueBatchAsync(int batchSize = 50, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = await db.TopicAssignments.AsNoTracking()
            .Where(a => a.ReservationExpiresAt != null && a.ReservationExpiresAt <= now && a.UnassignedAt == null
                && a.ProgressStatus == ProgressStatus.NotStarted)
            .OrderBy(a => a.ReservationExpiresAt).ThenBy(a => a.Id).Select(a => a.Id)
            .Take(Math.Clamp(batchSize, 1, 500)).ToListAsync(ct);
        var count = 0;
        foreach (var id in ids) { db.ChangeTracker.Clear(); if (await ProcessOneAsync(id, ct)) count++; }
        return count;
    }

    private async Task<bool> ProcessOneAsync(int id, CancellationToken ct)
    {
        var seed = await db.TopicAssignments.AsNoTracking().Where(a => a.Id == id)
            .Select(a => new { a.ClassId, a.TopicId, a.StudentGroupId }).SingleOrDefaultAsync(ct);
        if (seed is null) return false;
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={seed.ClassId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicClasses.SingleAsync(c => c.Id == seed.ClassId, ct);
        var topic = db.Database.IsRelational()
            ? await db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id`={seed.TopicId} FOR UPDATE").SingleAsync(ct)
            : await db.Topics.SingleAsync(t => t.Id == seed.TopicId, ct);
        var group = db.Database.IsRelational()
            ? await db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id`={seed.StudentGroupId} FOR UPDATE").SingleAsync(ct)
            : await db.StudentGroups.SingleAsync(g => g.Id == seed.StudentGroupId, ct);
        var assignment = db.Database.IsRelational()
            ? await db.TopicAssignments.FromSqlInterpolated($"SELECT * FROM `topic_assignments` WHERE `id`={id} FOR UPDATE").SingleAsync(ct)
            : await db.TopicAssignments.SingleAsync(a => a.Id == id, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        // Deadline lĂ  quy táº¯c cá»§a assignment Ä‘Ă£ chá»‘t. Viá»‡c lá»›p Ä‘Ă³ng khĂ´ng Ä‘Æ°á»£c
        // biáº¿n má»™t reservation háº¿t háº¡n thĂ nh slot bá»‹ giá»¯ vÄ©nh viá»…n.
        if (!ClassStatusRules.CanExpireReservation(cls.Status) || group.Status != StudentGroupStatus.Active || assignment.UnassignedAt is not null
            || assignment.ProgressStatus != ProgressStatus.NotStarted || assignment.ReservationExpiresAt is not { } expiresAt || now < expiresAt)
        { if (tx is not null) await tx.RollbackAsync(ct); return false; }
        await ReservationReleaseOperations.ApplyAsync(db, topic, group, assignment, now, null,
            "Thời hạn giữ chỗ đã hết.", true, ct);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }

    private async Task<bool> ProcessReminderAsync(int id, CancellationToken ct)
    {
        var seed = await db.TopicAssignments.AsNoTracking().Where(a => a.Id == id)
            .Select(a => new { a.ClassId, a.TopicId, a.StudentGroupId }).SingleOrDefaultAsync(ct);
        if (seed is null) return false;
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cls = db.Database.IsRelational()
            ? await db.TopicClasses.FromSqlInterpolated($"SELECT * FROM `topic_classes` WHERE `id`={seed.ClassId} FOR UPDATE").SingleAsync(ct)
            : await db.TopicClasses.SingleAsync(c => c.Id == seed.ClassId, ct);
        var topic = db.Database.IsRelational()
            ? await db.Topics.FromSqlInterpolated($"SELECT * FROM `topics` WHERE `id`={seed.TopicId} FOR UPDATE").SingleAsync(ct)
            : await db.Topics.SingleAsync(t => t.Id == seed.TopicId, ct);
        var group = db.Database.IsRelational()
            ? await db.StudentGroups.FromSqlInterpolated($"SELECT * FROM `student_groups` WHERE `id`={seed.StudentGroupId} FOR UPDATE").SingleAsync(ct)
            : await db.StudentGroups.SingleAsync(g => g.Id == seed.StudentGroupId, ct);
        var assignment = db.Database.IsRelational()
            ? await db.TopicAssignments.FromSqlInterpolated($"SELECT * FROM `topic_assignments` WHERE `id`={id} FOR UPDATE").SingleAsync(ct)
            : await db.TopicAssignments.SingleAsync(a => a.Id == id, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (!ClassStatusRules.CanSendReservationReminder(cls.Status) || group.Status != StudentGroupStatus.Active || assignment.UnassignedAt is not null
            || assignment.ProgressStatus != ProgressStatus.NotStarted || assignment.ReservationExpiresAt is not { } expiresAt
            || now >= expiresAt || now < ReminderStartsAt(assignment.AssignedAt, expiresAt)
            || assignment.ReservationRemindedForExpiresAt == expiresAt)
        { if (tx is not null) await tx.RollbackAsync(ct); return false; }

        var memberIds = await db.StudentGroupMembers.AsNoTracking()
            .Where(m => m.GroupId == group.Id && m.LeftAt == null).Select(m => m.StudentId).Distinct().ToListAsync(ct);
        foreach (var memberId in memberIds)
            db.Notifications.Add(new DAL.Entities.Notification
            {
                UserId = memberId,
                Type = "TOPIC_RESERVATION_EXPIRING",
                Title = "Lượt giữ chỗ sắp hết hạn",
                Content = $"Lượt giữ chỗ chủ đề '{topic.Title}' sẽ hết hạn lúc {expiresAt:O}. Hãy bắt đầu thực hiện trước thời hạn.",
                CreatedAt = now
            });
        assignment.ReservationRemindedForExpiresAt = expiresAt;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }
}
