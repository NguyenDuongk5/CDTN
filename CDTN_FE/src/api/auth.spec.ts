import { beforeEach, describe, expect, it, vi } from 'vitest'
import { authApi } from './auth'
import { apiClient } from './http'

vi.mock('./http', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./http')>()
  return {
    ...actual,
    apiClient: { get: vi.fn(), put: vi.fn() },
    authClient: { post: vi.fn() },
    unwrap: <T>(body: { data: T }) => body.data,
  }
})

const user = {
  id: 7,
  username: 'demo',
  fullName: 'Tên mới',
  email: 'managed@example.test',
  phone: '+84912345678',
  role: 'STUDENT' as const,
  mustChangePassword: false,
  facultyId: 1,
  facultyCode: 'CNTT',
  facultyName: 'Công nghệ thông tin',
}

describe('authApi profile', () => {
  beforeEach(() => vi.clearAllMocks())

  it('sends only the self-service profile fields and returns the saved user', async () => {
    vi.mocked(apiClient.put).mockResolvedValue({ data: { success: true, data: user, message: 'Đã lưu' } })

    const result = await authApi.updateProfile({ fullName: 'Tên mới', phone: '+84912345678' })

    expect(apiClient.put).toHaveBeenCalledWith('/auth/me', { fullName: 'Tên mới', phone: '+84912345678' })
    expect(result).toEqual({ user, message: 'Đã lưu' })
  })
})
