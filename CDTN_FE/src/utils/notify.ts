import { ElMessage } from 'element-plus'
import { ApiError, toApiError } from '@/api/errors'
import { ErrorCodes } from '@/api/types'

/** Hiển thị lỗi bằng thông báo nổi, bỏ qua lỗi đã được xử lý tập trung (hết phiên, bắt buộc đổi mật khẩu). */
export function notifyError(error: unknown): ApiError {
  const e = toApiError(error)
  if (!e.handled && e.code !== ErrorCodes.CANCELED) ElMessage.error({ message: e.message, grouping: true })
  return e
}
