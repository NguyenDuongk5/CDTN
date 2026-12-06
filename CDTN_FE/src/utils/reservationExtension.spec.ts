import { describe, expect, it } from 'vitest'
import type { StudentGroupDto } from '@/api/types'
import {
  canExtendReservation, extensionDeadlineToIso, extensionErrorMessage, maximumReservationDeadline,
  validateExtensionDeadline, validateExtensionReason,
} from './reservationExtension'

function group(canUnassign = true, deadline: string | null = '2026-11-14T08:00:00Z'): StudentGroupDto {
  return {
    id: 1, classId: 1, name: 'G', status: 'ACTIVE', pendingRequestCount: 0, createdAt: '2026-11-01T00:00:00Z',
    members: [], canUpdateProgress: false, canAddProgressUpdate: false, allowedProgressTransitions: [], canUnassign,
    topic: { assignmentId: 1, topicId: 1, topicTitle: 'T', lecturerGroupId: 1, lecturerGroupName: 'LG',
      progressStatus: 'NOT_STARTED', assignedAt: '2026-11-01T08:00:00Z', reservationExpiresAt: deadline, isReservationExpired: false },
  }
}

describe('reservation extension contract', () => {
  it('shows only with the verified capability intersection and a deadline', () => {
    expect(canExtendReservation(group())).toBe(true)
    expect(canExtendReservation(group(false))).toBe(false)
    expect(canExtendReservation(group(true, null))).toBe(false)
  })

  it('validates trimmed reason', () => {
    expect(validateExtensionReason('   ')).toBeTruthy()
    expect(validateExtensionReason('x'.repeat(1001))).toBeTruthy()
    expect(validateExtensionReason('  hợp lệ  ')).toBeNull()
  })

  it('requires a later deadline within AssignedAt + 2160 hours', () => {
    const current = '2026-11-14T08:00:00Z'
    const assigned = '2026-11-01T08:00:00Z'
    expect(validateExtensionDeadline(new Date(current), current, assigned)).toBeTruthy()
    expect(validateExtensionDeadline(new Date('2027-03-01T00:00:00Z'), current, assigned)).toContain('2160')
    expect(validateExtensionDeadline(new Date('2026-11-15T08:00:00Z'), current, assigned)).toBeNull()
    expect(maximumReservationDeadline(assigned)?.toISOString()).toBe('2027-01-30T08:00:00.000Z')
  })

  it('preserves the selected instant while converting local Date to ISO UTC', () => {
    const selected = new Date('2026-11-15T08:00:00+07:00')
    expect(extensionDeadlineToIso(selected)).toBe('2026-11-15T01:00:00.000Z')
  })

  it('maps deadline and state conflicts to actionable refresh messages', () => {
    expect(extensionErrorMessage('RESERVATION_EXPIRED', 'fallback')).toContain('đã hết')
    expect(extensionErrorMessage('INVALID_STATE', 'fallback')).toContain('đã thay đổi')
  })
})
