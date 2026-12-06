import { describe, expect, it } from 'vitest'
import { startGroupErrorMessage } from './studentGroupStart'

describe('startGroupErrorMessage', () => {
  it.each([
    ['INSUFFICIENT_MEMBERS', 'chưa đủ'],
    ['INVALID_MEMBER', 'không còn hợp lệ'],
    ['GROUP_FULL', 'vượt giới hạn'],
    ['INVALID_STATE', 'trạng thái hiện tại'],
    ['RESERVATION_EXPIRED', 'hết'],
  ])('maps %s to a useful message', (code, fragment) => {
    expect(startGroupErrorMessage(code, 'fallback')).toContain(fragment)
  })

  it('keeps the backend message for unknown errors', () => {
    expect(startGroupErrorMessage('OTHER', 'Backend message')).toBe('Backend message')
  })
})
