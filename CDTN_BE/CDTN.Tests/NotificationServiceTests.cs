using CDTN.BLL.Common;
using CDTN.BLL.Notifications;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

public sealed class NotificationServiceTests
{
    [Fact]
    public async Task List_filters_owner_status_and_uses_stable_newest_order()
    {
        await using var db = CreateDb();
        db.Notifications.AddRange(
            Notice(1, 7, "A", false, new DateTime(2026, 11, 19, 1, 0, 0, DateTimeKind.Utc)),
            Notice(2, 7, "B", true, new DateTime(2026, 11, 19, 2, 0, 0, DateTimeKind.Utc)),
            Notice(3, 8, "OTHER", false, new DateTime(2026, 11, 19, 3, 0, 0, DateTimeKind.Utc)),
            Notice(4, 7, "C", false, new DateTime(2026, 11, 19, 1, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();

        var service = CreateService(db, 7);
        var page = await service.ListAsync(new NotificationListQuery { IsRead = false, Page = 1, PageSize = 10 });

        Assert.Equal(2, page.Total);
        Assert.Equal([4, 1], page.Items.Select(item => item.Id));
        Assert.All(page.Items, item => Assert.False(item.IsRead));
    }

    [Fact]
    public async Task Unread_count_only_counts_current_user()
    {
        await using var db = CreateDb();
        db.Notifications.AddRange(
            Notice(1, 7, "A", false, DateTime.UtcNow),
            Notice(2, 7, "B", true, DateTime.UtcNow),
            Notice(3, 8, "C", false, DateTime.UtcNow));
        await db.SaveChangesAsync();

        Assert.Equal(1, (await CreateService(db, 7).GetUnreadCountAsync()).Count);
    }

    [Fact]
    public async Task Mark_read_is_idempotent_and_preserves_first_read_time()
    {
        await using var db = CreateDb();
        db.Notifications.Add(Notice(1, 7, "TOPIC_RESERVATION_EXPIRING", false, DateTime.UtcNow));
        await db.SaveChangesAsync();
        var service = CreateService(db, 7);

        var first = await service.MarkReadAsync(1);
        var second = await service.MarkReadAsync(1);

        Assert.True(first.IsRead);
        Assert.Equal(first.ReadAt, second.ReadAt);
        Assert.Single(db.Notifications);
    }

    [Fact]
    public async Task Mark_read_returns_not_found_for_another_users_notification()
    {
        await using var db = CreateDb();
        db.Notifications.Add(Notice(1, 8, "PRIVATE", false, DateTime.UtcNow));
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<AppException>(() => CreateService(db, 7).MarkReadAsync(1));
        Assert.Equal(404, error.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, error.Code);
        Assert.False((await db.Notifications.FindAsync(1))!.IsRead);
    }

    [Fact]
    public async Task Mark_all_read_only_updates_current_users_unread_notifications()
    {
        await using var db = CreateDb();
        db.Notifications.AddRange(
            Notice(1, 7, "A", false, DateTime.UtcNow),
            Notice(2, 7, "B", true, DateTime.UtcNow),
            Notice(3, 8, "C", false, DateTime.UtcNow));
        await db.SaveChangesAsync();

        var count = await CreateService(db, 7).MarkAllReadAsync();

        Assert.Equal(1, count);
        Assert.All(await db.Notifications.Where(n => n.UserId == 7).ToListAsync(), item => Assert.True(item.IsRead));
        Assert.False((await db.Notifications.FindAsync(3))!.IsRead);
    }

    private static NotificationService CreateService(AppDbContext db, int userId) =>
        new(db, new TestCurrentUser(userId), TimeProvider.System);

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"notifications-{Guid.NewGuid()}").Options;
        return new AppDbContext(options);
    }

    private static Notification Notice(int id, int userId, string type, bool isRead, DateTime createdAt) => new()
    {
        Id = id,
        UserId = userId,
        Type = type,
        Title = type,
        Content = $"Nội dung {type}",
        IsRead = isRead,
        ReadAt = isRead ? createdAt.AddMinutes(1) : null,
        CreatedAt = createdAt
    };

    private sealed class TestCurrentUser(int userId) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int UserId => userId;
        public UserRole Role => UserRole.Student;
    }
}
