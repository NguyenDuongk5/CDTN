import { apiClient, unwrap } from './http'
import type {
  ApiResponse,
  NotificationDto,
  NotificationListQuery,
  NotificationUnreadCountDto,
  PagedResult,
} from './types'

export const notificationApi = {
  list: async (query: NotificationListQuery): Promise<PagedResult<NotificationDto>> =>
    unwrap((await apiClient.get<ApiResponse<PagedResult<NotificationDto>>>('/notifications', { params: query })).data),

  unreadCount: async (): Promise<number> =>
    unwrap((await apiClient.get<ApiResponse<NotificationUnreadCountDto>>('/notifications/unread-count')).data).count,

  markRead: async (notificationId: number): Promise<NotificationDto> =>
    unwrap((await apiClient.post<ApiResponse<NotificationDto>>(`/notifications/${notificationId}/read`)).data),

  markAllRead: async (): Promise<number> =>
    unwrap((await apiClient.post<ApiResponse<{ count: number }>>('/notifications/read-all')).data).count,
}
