import { describe, expect, it } from 'vitest'
import { normalizeReservationDuration, validateReservationDuration } from './reservationDeadline'

describe('reservation deadline helpers', () => {
  it('keeps blank duration as null so saved configuration can be cleared', () => {
    expect(normalizeReservationDuration(null)).toBeNull()
    expect(normalizeReservationDuration(undefined)).toBeNull()
    expect(normalizeReservationDuration(24)).toBe(24)
  })

  it('accepts only whole hours from 1 through 2160', () => {
    expect(validateReservationDuration(null)).toBeNull()
    expect(validateReservationDuration(1)).toBeNull()
    expect(validateReservationDuration(2160)).toBeNull()
    expect(validateReservationDuration(0)).toContain('1')
    expect(validateReservationDuration(2161)).toContain('2160')
    expect(validateReservationDuration(1.5)).toContain('số nguyên')
  })
})
