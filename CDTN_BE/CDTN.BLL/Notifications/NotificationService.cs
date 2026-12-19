using CDTN.BLL.Common;
using CDTN.DAL;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Notifications;

public interface INotificationService
{
    Task<PagedResult<NotificationDto>> ListAsync(NotificationListQuery query, CancellationToken ct = default);
    Task<NotificationUnreadCountDto> GetUnreadCountAsync(CancellationToken ct = default);
    Task<NotificationDto> MarkReadAsync(int notificationId, CancellationToken ct = default);
    Task<int> MarkAllReadAsync(CancellationToken ct = default);
}

public sealed class NotificationService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock)
    : INotificationService
{
    public async Task<PagedResult<NotificationDto>> ListAsync(
        NotificationListQuery query, CancellationToken ct = default)
    {
        var owned = db.Notifications.AsNoTracking()
            .Where(notification => notification.UserId == currentUser.UserId);

        if (query.IsRead is not null)
            owned = owned.Where(notification => notification.IsRead == query.IsRead.Value);

        var total = await owned.CountAsync(ct);
        var items = await owned
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.Id)
            .Skip((query.SafePage - 1) * query.SafePageSize)
            .Take(query.SafePageSize)
            .Select(notification => new NotificationDto(
                notification.Id,
                notification.Type,
                notification.Title,
                notification.Content,
                notification.Link,
                notification.IsRead,
                notification.ReadAt,
                notification.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<NotificationDto>(items, total, query.SafePage, query.SafePageSize);
    }

    public async Task<NotificationUnreadCountDto> GetUnreadCountAsync(CancellationToken ct = default) =>
        new(await db.Notifications.AsNoTracking().CountAsync(
            notification => notification.UserId == currentUser.UserId && !notification.IsRead, ct));

    public async Task<NotificationDto> MarkReadAsync(int notificationId, CancellationToken ct = default)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(
            item => item.Id == notificationId && item.UserId == currentUser.UserId, ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy thông báo.");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            // MySQL stores DateTime with microsecond precision. Reload so the first response
            // and later idempotent responses expose the exact same persisted timestamp.
            await db.Entry(notification).ReloadAsync(ct);
        }

        return new NotificationDto(
            notification.Id,
            notification.Type,
            notification.Title,
            notification.Content,
            notification.Link,
            notification.IsRead,
            notification.ReadAt,
            notification.CreatedAt);
    }

    public async Task<int> MarkAllReadAsync(CancellationToken ct = default)
    {
        var items = await db.Notifications.Where(notification => notification.UserId == currentUser.UserId && !notification.IsRead).ToListAsync(ct);
        if (items.Count == 0) return 0;
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var item in items)
        {
            item.IsRead = true;
            item.ReadAt = now;
        }
        await db.SaveChangesAsync(ct);
        return items.Count;
    }
}
