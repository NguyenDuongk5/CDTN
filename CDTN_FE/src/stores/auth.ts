import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { authApi } from '@/api/auth'
import { ApiError, toApiError } from '@/api/errors'
import { refreshSession, setAccessToken } from '@/api/http'
import type { AuthResponse, ChangePasswordPayload, LoginPayload, UpdateProfilePayload, UserInfo } from '@/api/types'
import type { AuthSnapshot } from '@/router/guard'

/**
 * Cờ "đăng xuất chưa hoàn tất": chỉ đặt khi gọi API logout thất bại (mất mạng), để lần mở trang sau
 * không tự đăng nhập lại bằng cookie cũ. Đây KHÔNG phải token và không chứa thông tin nhạy cảm.
 */
export const PENDING_LOGOUT_KEY = 'cdtn:pending-logout'

export const useAuthStore = defineStore('auth', () => {
  const user = ref<UserInfo | null>(null)
  const initialized = ref(false)
  /** Lỗi khi khôi phục phiên lúc mở trang (vd: Backend chưa chạy). Không phải lỗi "chưa đăng nhập". */
  const bootError = ref<ApiError | null>(null)
  let initPromise: Promise<void> | null = null

  const isAuthenticated = computed(() => user.value !== null)
  const role = computed(() => user.value?.role ?? null)
  const mustChangePassword = computed(() => user.value?.mustChangePassword ?? false)

  function applySession(session: AuthResponse): void {
    setAccessToken(session.accessToken)
    user.value = session.user
  }

  function clearSession(): void {
    setAccessToken(null)
    user.value = null
  }

  function snapshot(): AuthSnapshot {
    return { isAuthenticated: isAuthenticated.value, role: role.value, mustChangePassword: mustChangePassword.value }
  }

  /** Khôi phục phiên khi mở/tải lại trang bằng cookie refresh token. Chỉ chạy một lần. */
  function initialize(): Promise<void> {
    initPromise ??= (async () => {
      try {
        if (localStorage.getItem(PENDING_LOGOUT_KEY)) {
          await retryPendingLogout()
          return
        }
        applySession(await refreshSession())
      } catch (error) {
        const e = toApiError(error)
        clearSession()
        // 401/403 = chưa đăng nhập hoặc phiên hết hạn: trạng thái bình thường, không phải lỗi.
        if (e.status !== 401 && e.status !== 403) bootError.value = e
      } finally {
        initialized.value = true
      }
    })()
    return initPromise
  }

  async function retryPendingLogout(): Promise<void> {
    try {
      await authApi.logout()
      localStorage.removeItem(PENDING_LOGOUT_KEY)
    } catch {
      // Vẫn giữ cờ để thử lại lần sau; người dùng vẫn ở trạng thái đã đăng xuất.
    }
  }

  async function login(payload: LoginPayload): Promise<UserInfo> {
    const session = await authApi.login(payload)
    applySession(session)
    bootError.value = null
    localStorage.removeItem(PENDING_LOGOUT_KEY)
    return session.user
  }

  /** Luôn xóa phiên phía trình duyệt. Trả về false nếu không báo được Backend thu hồi refresh token. */
  async function logout(): Promise<boolean> {
    try {
      await authApi.logout()
      localStorage.removeItem(PENDING_LOGOUT_KEY)
      return true
    } catch {
      localStorage.setItem(PENDING_LOGOUT_KEY, '1')
      return false
    } finally {
      clearSession()
    }
  }

  async function changePassword(payload: ChangePasswordPayload): Promise<{ message: string | null }> {
    const { session, message } = await authApi.changePassword(payload)
    applySession(session)
    return { message }
  }

  async function fetchMe(): Promise<UserInfo> {
    const me = await authApi.me()
    user.value = me
    return me
  }

  async function updateProfile(payload: UpdateProfilePayload): Promise<{ user: UserInfo; message: string | null }> {
    const result = await authApi.updateProfile(payload)
    user.value = result.user
    return result
  }

  function markPasswordChangeRequired(): void {
    if (user.value) user.value = { ...user.value, mustChangePassword: true }
  }

  return {
    user,
    initialized,
    bootError,
    isAuthenticated,
    role,
    mustChangePassword,
    applySession,
    clearSession,
    snapshot,
    initialize,
    login,
    logout,
    changePassword,
    fetchMe,
    updateProfile,
    markPasswordChangeRequired,
  }
})
