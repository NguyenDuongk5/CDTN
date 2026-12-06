import type { StudentGroupDto } from '@/api/types'

export const MAX_TOTAL_RESERVATION_HOURS = 2160

export function canExtendReservation(group: StudentGroupDto | null | undefined): boolean {
  return !!(group?.canUnassign && group.topic?.reservationExpiresAt)
}

export function validateExtensionReason(value: string): string | null {
  const length = value.trim().length
  if (length < 1) return 'Vui lòng nhập lý do gia hạn.'
  if (length > 1000) return 'Lý do gia hạn tối đa 1000 ký tự.'
  return null
}

export function maximumReservationDeadline(assignedAt: string): Date | null {
  const assigned = new Date(assignedAt)
  if (Number.isNaN(assigned.getTime())) return null
  return new Date(assigned.getTime() + MAX_TOTAL_RESERVATION_HOURS * 60 * 60 * 1000)
}

export function validateExtensionDeadline(
  value: Date | null,
  currentExpiresAt: string,
  assignedAt: string,
): string | null {
  if (!value || Number.isNaN(value.getTime())) return 'Vui lòng chọn hạn giữ chỗ mới.'
  const current = new Date(currentExpiresAt)
  if (Number.isNaN(current.getTime())) return 'Hạn giữ chỗ hiện tại không hợp lệ. Vui lòng tải lại dữ liệu.'
  if (value.getTime() <= current.getTime()) return 'Hạn mới phải muộn hơn hạn giữ chỗ hiện tại.'
  const maximum = maximumReservationDeadline(assignedAt)
  if (maximum && value.getTime() > maximum.getTime())
    return `Hạn mới không được vượt quá ${MAX_TOTAL_RESERVATION_HOURS} giờ kể từ lúc duyệt.`
  return null
}

/** Date picker dùng giờ địa phương; toISOString giữ nguyên thời điểm người dùng đã chọn và gửi UTC có hậu tố Z. */
export function extensionDeadlineToIso(value: Date): string {
  return value.toISOString()
}

export function extensionErrorMessage(code: string, fallback: string): string {
  if (code === 'RESERVATION_EXPIRED') return 'Thời hạn giữ chỗ đã hết và không thể gia hạn. Dữ liệu nhóm đang được làm mới.'
  if (code === 'INVALID_STATE') return 'Nhóm hoặc assignment đã thay đổi và hiện không thể gia hạn. Dữ liệu đang được làm mới.'
  return fallback
}
