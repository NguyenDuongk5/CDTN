import { formatDateTime } from './labels'

export const RESERVATION_DURATION_MIN = 1
export const RESERVATION_DURATION_MAX = 2160

export function normalizeReservationDuration(value: number | null | undefined): number | null {
  return value == null ? null : value
}

export function validateReservationDuration(value: number | null | undefined): string | null {
  if (value == null) return null
  if (!Number.isInteger(value)) return 'Thời lượng giữ chỗ phải là số nguyên.'
  if (value < RESERVATION_DURATION_MIN || value > RESERVATION_DURATION_MAX)
    return `Thời lượng giữ chỗ phải từ ${RESERVATION_DURATION_MIN} đến ${RESERVATION_DURATION_MAX} giờ.`
  return null
}

export function currentTimeZoneLabel(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'múi giờ thiết bị'
}

export function formatReservationDeadline(value: string | null | undefined): string {
  if (!value) return 'Không tự động hết hạn'
  return `${formatDateTime(value)} (${currentTimeZoneLabel()})`
}
