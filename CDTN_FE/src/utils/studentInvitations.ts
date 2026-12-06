import { ErrorCodes, type InvitationStatus } from '@/api/types'

export const INVITATION_STATUS_LABELS: Record<InvitationStatus, string> = {
  PENDING: 'Chờ phản hồi', ACCEPTED: 'Đã chấp nhận', DECLINED: 'Đã từ chối', CANCELLED: 'Đã hủy',
}
export const INVITATION_STATUS_TAG: Record<InvitationStatus, 'warning' | 'success' | 'danger' | 'info'> = {
  PENDING: 'warning', ACCEPTED: 'success', DECLINED: 'danger', CANCELLED: 'info',
}
export function invitationErrorMessage(code: string, fallback: string): string {
  if (code === ErrorCodes.DUPLICATE) return 'Nhóm đã gửi một lời mời đang chờ cho sinh viên này.'
  if (code === ErrorCodes.GROUP_FULL) return 'Nhóm vừa hết chỗ. Dữ liệu sẽ được tải lại.'
  if (code === ErrorCodes.ALREADY_IN_GROUP) return 'Sinh viên đã thuộc một nhóm hiệu lực trong lớp.'
  if (code === ErrorCodes.INVALID_STATE) return 'Lời mời hoặc trạng thái nhóm vừa thay đổi. Dữ liệu sẽ được tải lại.'
  if (code === ErrorCodes.RESERVATION_EXPIRED) return 'Thời hạn giữ chỗ đã hết. Nhóm đang chờ hệ thống giải phóng.'
  return fallback
}
