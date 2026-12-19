using CDTN.BLL.Common;

namespace CDTN.BLL.Notifications;

public sealed class NotificationListQuery : PageQuery
{
    public bool? IsRead { get; set; }
}

public sealed record NotificationDto(
    int Id,
    string Type,
    string Title,
    string Content,
    string? Link,
    bool IsRead,
    DateTime? ReadAt,
    DateTime CreatedAt);

public sealed record NotificationUnreadCountDto(int Count);
