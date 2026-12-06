import { describe, expect, it } from 'vitest'
import { invitationErrorMessage } from './studentInvitations'

describe('student invitation errors', () => {
  it.each([
    ['DUPLICATE', 'đang chờ'],
    ['GROUP_FULL', 'hết chỗ'],
    ['ALREADY_IN_GROUP', 'đã thuộc'],
    ['INVALID_STATE', 'vừa thay đổi'],
    ['RESERVATION_EXPIRED', 'hết'],
  ])('maps %s to a useful message', (code, expected) => {
    expect(invitationErrorMessage(code, 'fallback')).toContain(expected)
  })
  it('keeps the backend fallback for unknown codes', () => {
    expect(invitationErrorMessage('OTHER', 'backend message')).toBe('backend message')
  })
})
