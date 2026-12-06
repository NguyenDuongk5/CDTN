import { ref } from 'vue'
import { defineStore } from 'pinia'
import { notificationApi } from '@/api/notifications'
import { toApiError } from '@/api/errors'

export const useNotificationStore = defineStore('notifications', () => {
  const unreadCount = ref(0)
  const loading = ref(false)
  const error = ref<string | null>(null)
  let ownerUserId: number | null = null
  let sequence = 0

  function reset(): void {
    sequence += 1
    ownerUserId = null
    unreadCount.value = 0
    loading.value = false
    error.value = null
  }

  async function loadUnreadCount(userId: number): Promise<void> {
    const request = ++sequence
    ownerUserId = userId
    loading.value = true
    error.value = null
    try {
      const count = await notificationApi.unreadCount()
      if (request === sequence && ownerUserId === userId) unreadCount.value = count
    } catch (cause) {
      if (request === sequence && ownerUserId === userId) error.value = toApiError(cause).message
    } finally {
      if (request === sequence && ownerUserId === userId) loading.value = false
    }
  }

  return { unreadCount, loading, error, reset, loadUnreadCount }
})
