export function validateReservationReleaseReason(value: string): string | null {
  const reason = value.trim()
  if (!reason) return 'Vui lòng nhập lý do giải phóng chỗ đã giữ.'
  if (reason.length > 1000) return 'Lý do không được vượt quá 1000 ký tự.'
  return null
}

export function reservationReleaseErrorMessage(code: string, fallback: string): string {
  if (code === 'INVALID_STATE') return 'Trạng thái nhóm hoặc assignment đã thay đổi. Dữ liệu đã được tải lại.'
  return fallback
}

export function hasReservationRelease(releasedAt: string | null | undefined): boolean {
  return Boolean(releasedAt)
}

export function reservationReleaseLabel(type: 'MANUAL' | 'EXPIRED' | null | undefined): string {
  return type === 'EXPIRED' ? 'Đã giải phóng chỗ do hết hạn' : 'Đã giải phóng chỗ'
}
