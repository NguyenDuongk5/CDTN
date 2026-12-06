import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AxiosAdapter, AxiosResponse, InternalAxiosRequestConfig } from 'axios'
import { apiClient, authClient, getAccessToken, refreshSession, setAccessToken, setAuthHandlers } from './http'
import type { ApiError } from './errors'
import type { AuthResponse } from './types'

// Adapter giả thay cho mạng: chỉ kiểm thử logic interceptor, không phải dữ liệu nghiệp vụ.
function reply(config: InternalAxiosRequestConfig, status: number, data: unknown): Promise<AxiosResponse> {
  const response = { status, statusText: '', headers: {}, config, data }
  if (status >= 400) {
    const err = Object.assign(new Error(`HTTP ${status}`), {
      isAxiosError: true,
      config,
      response,
      code: 'ERR_BAD_REQUEST',
      toJSON: () => ({}),
    })
    return Promise.reject(err)
  }
  return Promise.resolve(response)
}

function session(token: string): AuthResponse {
  return {
    accessToken: token,
    accessTokenExpiresAt: '2026-10-22T00:15:00Z',
    user: {
      id: 1, username: 'u', fullName: 'U', email: null, phone: null, role: 'STUDENT', mustChangePassword: false,
      facultyId: null, facultyCode: null, facultyName: null,
    },
  }
}

const unauthenticated = { success: false, code: 'UNAUTHENTICATED', message: 'Phiên hết hạn.' }

let refreshCalls = 0
let refreshMode: 'ok' | 'expired' | 'network' = 'ok'
let validToken = 'new-token'
const sentHeaders: { url?: string; auth?: string; csrf?: string; withCredentials?: boolean }[] = []

const authAdapter: AxiosAdapter = async (config) => {
  sentHeaders.push({
    url: config.url,
    csrf: config.headers.get('X-Requested-With') as string,
    withCredentials: config.withCredentials,
  })
  if (config.url === '/auth/refresh') {
    refreshCalls++
    await new Promise((r) => setTimeout(r, 5))
    if (refreshMode === 'network') {
      return Promise.reject(Object.assign(new Error('Network Error'), { isAxiosError: true, code: 'ERR_NETWORK', config, toJSON: () => ({}) }))
    }
    if (refreshMode === 'expired') return reply(config, 401, { ...unauthenticated, code: 'INVALID_REFRESH_TOKEN' })
    return reply(config, 200, { success: true, data: session(validToken), message: null })
  }
  return reply(config, 404, null)
}

const apiAdapter: AxiosAdapter = async (config) => {
  const auth = config.headers.get('Authorization') as string | undefined
  sentHeaders.push({ url: config.url, auth })
  if (config.url === '/locked') return reply(config, 403, { success: false, code: 'PASSWORD_CHANGE_REQUIRED', message: 'Đổi mật khẩu.' })
  if (auth === `Bearer ${validToken}`) return reply(config, 200, { success: true, data: config.url, message: null })
  return reply(config, 401, unauthenticated)
}

const onSessionExpired = vi.fn()
const onSessionRefreshed = vi.fn()
const onPasswordChangeRequired = vi.fn()

beforeEach(() => {
  refreshCalls = 0
  refreshMode = 'ok'
  validToken = 'new-token'
  sentHeaders.length = 0
  authClient.defaults.adapter = authAdapter
  apiClient.defaults.adapter = apiAdapter
  setAccessToken('expired-token')
  onSessionExpired.mockReset()
  onSessionRefreshed.mockReset()
  onPasswordChangeRequired.mockReset()
  setAuthHandlers({ onSessionExpired, onSessionRefreshed, onPasswordChangeRequired })
})

afterEach(() => setAccessToken(null))

describe('apiClient', () => {
  it('gắn access token trong bộ nhớ vào header Authorization', async () => {
    setAccessToken('new-token')
    const res = await apiClient.get('/a')
    expect(res.data.data).toBe('/a')
    expect(sentHeaders[0]?.auth).toBe('Bearer new-token')
  })

  it('nhiều request 401 đồng thời chỉ gọi refresh MỘT lần rồi gửi lại tất cả', async () => {
    const results = await Promise.all([apiClient.get('/a'), apiClient.get('/b'), apiClient.get('/c')])

    expect(refreshCalls).toBe(1)
    expect(results.map((r) => r.data.data)).toEqual(['/a', '/b', '/c'])
    expect(getAccessToken()).toBe('new-token')
    expect(onSessionRefreshed).toHaveBeenCalledTimes(1)
  })

  it('refresh thất bại: báo hết phiên đúng một lần và không lặp refresh', async () => {
    refreshMode = 'expired'

    const results = await Promise.allSettled([apiClient.get('/a'), apiClient.get('/b')])

    expect(refreshCalls).toBe(1)
    expect(results.every((r) => r.status === 'rejected')).toBe(true)
    const reason = (results[0] as PromiseRejectedResult).reason as ApiError
    expect(reason.status).toBe(401)
    expect(reason.handled).toBe(true)
    expect(onSessionExpired).toHaveBeenCalledTimes(1)
    expect(getAccessToken()).toBeNull()
  })

  it('request vẫn 401 sau khi refresh thành công thì không refresh lần thứ hai', async () => {
    validToken = 'token-backend-still-rejects'
    // Refresh trả token mới nhưng API vẫn từ chối => chỉ thử lại một lần rồi dừng.
    apiClient.defaults.adapter = async (config) => reply(config, 401, unauthenticated)

    await expect(apiClient.get('/a')).rejects.toMatchObject({ status: 401 })
    expect(refreshCalls).toBe(1)
  })

  it('lỗi mạng khi refresh không xóa phiên và không báo hết phiên', async () => {
    refreshMode = 'network'
    await expect(apiClient.get('/a')).rejects.toMatchObject({ status: null })
    expect(onSessionExpired).not.toHaveBeenCalled()
    expect(getAccessToken()).toBe('expired-token')
  })

  it('PASSWORD_CHANGE_REQUIRED gọi handler và đánh dấu đã xử lý', async () => {
    setAccessToken('new-token')
    await expect(apiClient.get('/locked')).rejects.toMatchObject({ code: 'PASSWORD_CHANGE_REQUIRED', handled: true })
    expect(onPasswordChangeRequired).toHaveBeenCalledTimes(1)
    expect(refreshCalls).toBe(0)
  })
})

describe('refreshSession', () => {
  it('gửi header CSRF và cookie (withCredentials) theo yêu cầu Backend', async () => {
    await refreshSession()
    const call = sentHeaders.find((h) => h.url === '/auth/refresh')
    expect(call?.csrf).toBe('XMLHttpRequest')
    expect(call?.withCredentials).toBe(true)
  })

  it('không lưu token vào localStorage/sessionStorage', async () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem')
    await refreshSession()
    expect(setItem).not.toHaveBeenCalled()
    expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain('new-token')
  })
})
