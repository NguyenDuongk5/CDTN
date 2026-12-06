import { describe, expect, it } from 'vitest'
import { hasReservationRelease, reservationReleaseErrorMessage, reservationReleaseLabel, validateReservationReleaseReason } from './reservationRelease'

describe('reservation release helpers', () => {
  it('validates the trimmed reason and its backend length limit', () => {
    expect(validateReservationReleaseReason('   ')).toBeTruthy()
    expect(validateReservationReleaseReason(' hợp lệ ')).toBeNull()
    expect(validateReservationReleaseReason('x'.repeat(1000))).toBeNull()
    expect(validateReservationReleaseReason('x'.repeat(1001))).toContain('1000')
  })

  it('maps a concurrent state change without hiding other backend messages', () => {
    expect(reservationReleaseErrorMessage('INVALID_STATE', 'fallback')).toContain('đã thay đổi')
    expect(reservationReleaseErrorMessage('FORBIDDEN', 'fallback')).toBe('fallback')
  })

  it('distinguishes a 5H2 release from legacy unassignment data', () => {
    expect(hasReservationRelease('2026-11-12T10:00:00Z')).toBe(true)
    expect(hasReservationRelease(null)).toBe(false)
    expect(hasReservationRelease(undefined)).toBe(false)
  })

  it('distinguishes manual and expired releases', () => {
    expect(reservationReleaseLabel('EXPIRED')).toContain('do hết hạn')
    expect(reservationReleaseLabel('MANUAL')).toBe('Đã giải phóng chỗ')
    expect(reservationReleaseLabel(null)).toBe('Đã giải phóng chỗ')
  })
})
