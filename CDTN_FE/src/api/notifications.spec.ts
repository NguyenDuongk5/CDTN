import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from './http'
import { notificationApi } from './notifications'

vi.mock('./http', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./http')>()
  return {
    ...actual,
    apiClient: { get: vi.fn(), post: vi.fn() },
    unwrap: <T>(body: { data: T }) => body.data,
  }
})

describe('notificationApi', () => {
  beforeEach(() => vi.clearAllMocks())

  it('sends paging and read filter to the list endpoint', async () => {
    vi.mocked(apiClient.get).mockResolvedValue({ data: { data: { items: [], total: 0, page: 2, pageSize: 20 } } })
    await notificationApi.list({ page: 2, pageSize: 20, isRead: false })
    expect(apiClient.get).toHaveBeenCalledWith('/notifications', { params: { page: 2, pageSize: 20, isRead: false } })
  })

  it('uses the unread-count and idempotent read endpoints', async () => {
    vi.mocked(apiClient.get).mockResolvedValue({ data: { data: { count: 3 } } })
    vi.mocked(apiClient.post).mockResolvedValue({ data: { data: { id: 9, isRead: true } } })
    expect(await notificationApi.unreadCount()).toBe(3)
    await notificationApi.markRead(9)
    expect(apiClient.post).toHaveBeenCalledWith('/notifications/9/read')
  })

  it('uses the mark-all-read endpoint', async () => {
    vi.mocked(apiClient.post).mockResolvedValue({ data: { data: { count: 3 } } })
    expect(await notificationApi.markAllRead()).toBe(3)
    expect(apiClient.post).toHaveBeenCalledWith('/notifications/read-all')
  })
})
