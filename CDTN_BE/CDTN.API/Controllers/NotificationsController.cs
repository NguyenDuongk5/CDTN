using CDTN.BLL.Common;
using CDTN.BLL.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.API.Controllers;

[ApiController]
[Route("api/notifications")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController(INotificationService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<NotificationDto>>>> List(
        [FromQuery] NotificationListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<NotificationDto>>.Ok(await notifications.ListAsync(query, ct)));

    [HttpGet("unread-count")]
    public async Task<ActionResult<ApiResponse<NotificationUnreadCountDto>>> GetUnreadCount(CancellationToken ct) =>
        Ok(ApiResponse<NotificationUnreadCountDto>.Ok(await notifications.GetUnreadCountAsync(ct)));

    [HttpPost("{notificationId:int}/read")]
    public async Task<ActionResult<ApiResponse<NotificationDto>>> MarkRead(
        int notificationId, CancellationToken ct) =>
        Ok(ApiResponse<NotificationDto>.Ok(
            await notifications.MarkReadAsync(notificationId, ct), "Đã đánh dấu thông báo là đã đọc."));
}
