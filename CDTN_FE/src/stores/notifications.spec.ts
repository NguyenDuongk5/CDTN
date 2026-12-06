import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { notificationApi } from '@/api/notifications'
import { useNotificationStore } from './notifications'

vi.mock('@/api/notifications', () => ({ notificationApi: { unreadCount: vi.fn() } }))

function deferred<T>() {
  let resolve!: (value: T) => void
  const promise = new Promise<T>((done) => { resolve = done })
  return { promise, resolve }
}

describe('notification store', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    vi.clearAllMocks()
  })

  it('loads unread count for the current user', async () => {
    vi.mocked(notificationApi.unreadCount).mockResolvedValue(4)
    const store = useNotificationStore()
    await store.loadUnreadCount(7)
    expect(store.unreadCount).toBe(4)
  })

  it('ignores a response from the previous account', async () => {
    const old = deferred<number>()
    vi.mocked(notificationApi.unreadCount).mockReturnValueOnce(old.promise).mockResolvedValueOnce(2)
    const store = useNotificationStore()
    const previous = store.loadUnreadCount(7)
    await store.loadUnreadCount(8)
    old.resolve(99)
    await previous
    expect(store.unreadCount).toBe(2)
  })

  it('clears all session data on reset', async () => {
    vi.mocked(notificationApi.unreadCount).mockResolvedValue(5)
    const store = useNotificationStore()
    await store.loadUnreadCount(7)
    store.reset()
    expect(store.unreadCount).toBe(0)
    expect(store.error).toBeNull()
  })
})
