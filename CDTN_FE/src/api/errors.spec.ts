import { describe, expect, it } from 'vitest'
import { AxiosError, AxiosHeaders, type AxiosResponse } from 'axios'
import { ApiError, toApiError } from './errors'
import { ErrorCodes } from './types'

function axiosErrorWith(status: number, data: unknown): AxiosError {
  const config = { headers: new AxiosHeaders() }
  const response = { status, data, statusText: '', headers: {}, config } as AxiosResponse
  return new AxiosError('fail', 'ERR_BAD_RESPONSE', config, null, response)
}

describe('toApiError', () => {
  it('đọc ErrorResponse của Backend', () => {
    const e = toApiError(
      axiosErrorWith(400, {
        success: false,
        code: 'WEAK_PASSWORD',
        message: 'Mật khẩu mới chưa đạt yêu cầu.',
        errors: { newPassword: ['Mật khẩu phải có ít nhất một chữ số.'] },
        traceId: 'abc',
      }),
    )
    expect(e).toBeInstanceOf(ApiError)
    expect(e.status).toBe(400)
    expect(e.code).toBe(ErrorCodes.WEAK_PASSWORD)
    expect(e.fieldError('newPassword')).toBe('Mật khẩu phải có ít nhất một chữ số.')
    expect(e.traceId).toBe('abc')
  })

  it('dùng thông báo dự phòng khi phản hồi không phải JSON của Backend (vd: proxy 502)', () => {
    const e = toApiError(axiosErrorWith(502, '<html>Bad Gateway</html>'))
    expect(e.code).toBe(ErrorCodes.SERVER_UNAVAILABLE)
    expect(e.message).toMatch(/Máy chủ/)
  })

  it('nhận diện lỗi mạng', () => {
    const e = toApiError(new AxiosError('Network Error', 'ERR_NETWORK'))
    expect(e.status).toBeNull()
    expect(e.isNetworkError).toBe(true)
  })

  it('giữ nguyên ApiError đã chuẩn hóa', () => {
    const original = new ApiError(401, ErrorCodes.UNAUTHENTICATED, 'x')
    expect(toApiError(original)).toBe(original)
  })
})
