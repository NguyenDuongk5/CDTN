import axios, { type AxiosInstance, type InternalAxiosRequestConfig } from 'axios'
import { ApiError, toApiError } from './errors'
import { ErrorCodes, type ApiResponse, type AuthResponse } from './types'

/**
 * Hai axios instance:
 * - authClient: login / refresh / logout. Không gắn access token, KHÔNG tự refresh (tránh vòng lặp).
 * - apiClient: mọi API nghiệp vụ. Gắn access token, gặp 401 thì refresh một lần rồi gửi lại.
 *
 * Bảo mật:
 * - Access token chỉ nằm trong biến của module này (bộ nhớ). Không ghi localStorage/sessionStorage.
 * - Refresh token nằm trong cookie HttpOnly do Backend đặt; JavaScript không đọc được.
 * - withCredentials + header X-Requested-With theo yêu cầu CSRF của Backend (RequireCsrfHeaderAttribute).
 */

export const CSRF_HEADER = 'X-Requested-With'
export const CSRF_VALUE = 'XMLHttpRequest'

function createClient(): AxiosInstance {
  return axios.create({
    baseURL: import.meta.env.VITE_API_BASE_URL || '/api',
    withCredentials: true,
    timeout: 20_000,
    headers: { [CSRF_HEADER]: CSRF_VALUE, Accept: 'application/json' },
  })
}

export const authClient = createClient()
export const apiClient = createClient()

// ---- Access token trong bộ nhớ ----
let accessToken: string | null = null

export function getAccessToken(): string | null {
  return accessToken
}

export function setAccessToken(token: string | null): void {
  accessToken = token
}

// ---- Liên kết với store/router (đăng ký ở main.ts để tránh import vòng) ----
export interface AuthHandlers {
  /** Refresh thành công: cập nhật thông tin người dùng. */
  onSessionRefreshed?: (session: AuthResponse) => void
  /** Refresh thất bại do hết phiên/bị khóa: xóa phiên, chuyển về đăng nhập. Gọi tối đa 1 lần cho mỗi lần refresh. */
  onSessionExpired?: (error: ApiError) => void
  /** Backend báo PASSWORD_CHANGE_REQUIRED: chuyển tới trang đổi mật khẩu. */
  onPasswordChangeRequired?: () => void
}

let handlers: AuthHandlers = {}

export function setAuthHandlers(next: AuthHandlers): void {
  handlers = next
}

export function unwrap<T>(body: ApiResponse<T> | undefined): T {
  if (!body || body.data === null || body.data === undefined)
    throw new ApiError(200, ErrorCodes.INVALID_RESPONSE, 'Phản hồi từ máy chủ không hợp lệ.')
  return body.data
}

function isAuthFailure(error: ApiError): boolean {
  return error.status === 401 || error.status === 403
}

// ---- Refresh token: một promise dùng chung ----
const REFRESH_LOCK_NAME = 'cdtn-auth-refresh'
let refreshPromise: Promise<AuthResponse> | null = null

/**
 * Backend xoay vòng refresh token và coi việc dùng lại token cũ là bị đánh cắp (thu hồi mọi phiên).
 * Vì vậy chỉ được có MỘT request refresh tại một thời điểm:
 * - Trong một tab: các lời gọi đồng thời dùng chung một promise.
 * - Giữa nhiều tab: Web Locks API xếp hàng các lần refresh, tab sau gửi cookie mới nhất.
 */
export function refreshSession(): Promise<AuthResponse> {
  if (!refreshPromise) {
    const current: Promise<AuthResponse> = runExclusive(async () => {
      const res = await authClient.post<ApiResponse<AuthResponse>>('/auth/refresh')
      return unwrap(res.data)
    })
      .then(
        (session) => {
          accessToken = session.accessToken
          handlers.onSessionRefreshed?.(session)
          return session
        },
        (error: unknown) => {
          const apiError = toApiError(error)
          if (isAuthFailure(apiError)) accessToken = null
          throw apiError
        },
      )
      .finally(() => {
        if (refreshPromise === current) refreshPromise = null
      })
    refreshPromise = current
  }
  return refreshPromise
}

async function runExclusive<T>(task: () => Promise<T>): Promise<T> {
  const locks = globalThis.navigator?.locks
  // locks.request trả về promise của giá trị callback; await để lấy T.
  return locks ? await locks.request(REFRESH_LOCK_NAME, () => task()) : await task()
}

// ---- Interceptors ----
type AuthAwareConfig = InternalAxiosRequestConfig & {
  _authRetried?: boolean
  _sentToken?: string | null
}

authClient.interceptors.response.use(undefined, (error: unknown) => Promise.reject(toApiError(error)))

apiClient.interceptors.request.use((config) => {
  const c = config as AuthAwareConfig
  c._sentToken = accessToken
  if (accessToken) c.headers.set('Authorization', `Bearer ${accessToken}`)
  else c.headers.delete('Authorization')
  return c
})

const expiredNotified = new WeakSet<Promise<AuthResponse>>()

apiClient.interceptors.response.use(undefined, async (error: unknown) => {
  const apiError = toApiError(error)
  const config = axios.isAxiosError(error) ? (error.config as AuthAwareConfig | undefined) : undefined

  if (apiError.status === 401 && config && !config._authRetried) {
    // Chỉ thử lại đúng một lần cho mỗi request => không thể lặp vô hạn.
    config._authRetried = true

    // Request khác đã refresh xong trong lúc request này chạy: gửi lại ngay với token mới.
    if (accessToken && config._sentToken !== accessToken) return apiClient(config)

    const pending = refreshSession()
    try {
      await pending
    } catch (refreshError) {
      const e = toApiError(refreshError)
      if (isAuthFailure(e)) {
        e.handled = true
        if (!expiredNotified.has(pending)) {
          expiredNotified.add(pending)
          handlers.onSessionExpired?.(e)
        }
      }
      // Lỗi mạng khi refresh: giữ phiên, chỉ báo lỗi cho lời gọi hiện tại.
      throw e
    }
    return apiClient(config)
  }

  if (apiError.status === 403 && apiError.code === ErrorCodes.PASSWORD_CHANGE_REQUIRED) {
    apiError.handled = true
    handlers.onPasswordChangeRequired?.()
  }

  throw apiError
})
