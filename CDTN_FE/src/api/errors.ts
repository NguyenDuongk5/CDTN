import axios from 'axios'
import { ErrorCodes, type ErrorResponse } from './types'

/** Lỗi API đã chuẩn hóa. Mọi lời gọi API đều reject với ApiError, view không phải đọc AxiosError. */
export class ApiError extends Error {
  /** HTTP status; null khi không nhận được phản hồi (mất mạng, timeout, hủy). */
  readonly status: number | null
  readonly code: string
  /** Lỗi theo trường (tên trường camelCase như Backend trả về). */
  readonly fieldErrors: Record<string, string[]>
  readonly traceId: string | null
  /** Đã được xử lý tập trung (vd: hết phiên => chuyển về đăng nhập), view không cần thông báo lại. */
  handled = false

  constructor(
    status: number | null,
    code: string,
    message: string,
    fieldErrors: Record<string, string[]> = {},
    traceId: string | null = null,
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.fieldErrors = fieldErrors
    this.traceId = traceId
  }

  get isNetworkError(): boolean {
    return this.status === null && this.code !== ErrorCodes.CANCELED
  }

  fieldError(field: string): string | undefined {
    return this.fieldErrors[field]?.join(' ')
  }

  allFieldMessages(): string[] {
    return Object.values(this.fieldErrors).flat()
  }
}

function isErrorResponse(data: unknown): data is ErrorResponse {
  if (typeof data !== 'object' || data === null) return false
  const d = data as Partial<ErrorResponse>
  return typeof d.code === 'string' && typeof d.message === 'string'
}

/** Thông báo khi phản hồi không phải ErrorResponse của Backend (vd: 404 rỗng, proxy 502 khi Backend chưa chạy). */
function fallbackFor(status: number): ApiError {
  if (status === 400) return new ApiError(status, ErrorCodes.VALIDATION_FAILED, 'Dữ liệu gửi lên không hợp lệ.')
  if (status === 401)
    return new ApiError(status, ErrorCodes.UNAUTHENTICATED, 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.')
  if (status === 403) return new ApiError(status, ErrorCodes.FORBIDDEN, 'Bạn không có quyền thực hiện thao tác này.')
  if (status === 404) return new ApiError(status, ErrorCodes.NOT_FOUND, 'Không tìm thấy dữ liệu hoặc chức năng yêu cầu.')
  if (status === 429)
    return new ApiError(status, ErrorCodes.TOO_MANY_REQUESTS, 'Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.')
  if (status >= 500)
    return new ApiError(
      status,
      ErrorCodes.SERVER_UNAVAILABLE,
      'Máy chủ chưa sẵn sàng hoặc đang gặp sự cố. Vui lòng thử lại sau.',
    )
  return new ApiError(status, ErrorCodes.UNKNOWN, 'Đã xảy ra lỗi không xác định. Vui lòng thử lại.')
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error

  if (axios.isAxiosError(error)) {
    if (error.code === 'ERR_CANCELED') return new ApiError(null, ErrorCodes.CANCELED, 'Yêu cầu đã bị hủy.')

    const response = error.response
    if (response) {
      const data: unknown = response.data
      if (isErrorResponse(data))
        return new ApiError(response.status, data.code, data.message, data.errors ?? {}, data.traceId ?? null)
      return fallbackFor(response.status)
    }

    if (error.code === 'ECONNABORTED' || error.code === 'ETIMEDOUT')
      return new ApiError(null, ErrorCodes.TIMEOUT, 'Máy chủ phản hồi quá lâu. Vui lòng thử lại.')

    return new ApiError(
      null,
      ErrorCodes.NETWORK_ERROR,
      'Không thể kết nối tới máy chủ. Vui lòng kiểm tra kết nối mạng hoặc thử lại sau.',
    )
  }

  return new ApiError(null, ErrorCodes.UNKNOWN, 'Đã xảy ra lỗi không xác định. Vui lòng thử lại.')
}
