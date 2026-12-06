import { describe, expect, it } from 'vitest'
import type { StudentRequestTrackingDto } from '@/api/types'
import { legacyProposalValue, studentRequestTitle } from './studentRequestTracking'

const base: StudentRequestTrackingDto = {
  id: 1, classId: 2, lecturerGroupId: 3, lecturerGroupName: 'Nhóm GV', type: 'PROPOSAL', status: 'PENDING',
  createdAt: '2026-11-10T00:00:00Z', closedAt: null, closedReason: null, reviewNote: null, studentNote: null,
  topicId: null, topicCode: null, topicTitle: null, proposedTitle: 'Đề xuất ban đầu', proposedDescription: 'Mô tả',
  proposedObjective: null, proposedTechnologies: null, proposedField: null, proposedDifficulty: null,
  studentGroupId: null, studentGroupName: null, activeMemberCount: null, assignmentId: null,
  progressStatus: null, assignedAt: null, isAssignmentActive: false, isAwaitingMembers: false,
  assignmentReleasedAt: null, assignmentReleaseReason: null,
  reservationExpiresAt: null, isReservationExpired: false, assignmentReleaseType: null,
}

describe('student request tracking display', () => {
  it('keeps original proposal title separate from approved official topic', () => {
    const approved = { ...base, status: 'APPROVED' as const, topicId: 9, topicTitle: 'Chủ đề chính thức' }
    expect(studentRequestTitle(approved)).toBe('Đề xuất ban đầu')
    expect(approved.topicTitle).toBe('Chủ đề chính thức')
  })

  it('shows missing legacy proposal objective explicitly and supports requests without groups', () => {
    expect(legacyProposalValue(base.proposedObjective)).toBe('Chưa cập nhật')
    expect(base.studentGroupId).toBeNull()
  })
})
