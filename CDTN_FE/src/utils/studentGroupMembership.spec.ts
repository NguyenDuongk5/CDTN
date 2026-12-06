import { describe, expect, it } from 'vitest'
import { groupMembershipErrorMessage } from './studentGroupMembership'

describe('groupMembershipErrorMessage', () => {
  it.each([
    ['LEADER_TRANSFER_REQUIRED', 'chuyển quyền'],
    ['RESERVATION_EXPIRED', 'hết'],
    ['INVALID_MEMBER', 'không còn hợp lệ'],
    ['INVALID_STATE', 'đã thay đổi'],
    ['CONCURRENCY_CONFLICT', 'thao tác khác'],
  ])('maps %s', (code, expected) => {
    expect(groupMembershipErrorMessage(code, 'fallback')).toContain(expected)
  })

  it('keeps the backend message for unknown errors', () => {
    expect(groupMembershipErrorMessage('OTHER', 'backend')).toBe('backend')
  })
})
