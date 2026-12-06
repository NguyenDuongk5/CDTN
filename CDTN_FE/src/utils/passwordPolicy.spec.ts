import { describe, expect, it } from 'vitest'
import { validatePassword } from './passwordPolicy'

// Cùng bộ dữ liệu với CDTN.Tests/PasswordTests.cs để bảo đảm frontend và Backend đánh giá giống nhau.
describe('validatePassword', () => {
  it.each(['abc12345', 'MatKhau2026', 'Mậtkhẩu99'])('chấp nhận %s', (pwd) => {
    expect(validatePassword(pwd, 'sv001')).toEqual([])
  })

  it.each([null, '', 'abc123', 'abcdefghij', '1234567890', 'abcd 12345'])('từ chối %s', (pwd) => {
    expect(validatePassword(pwd)).not.toEqual([])
  })

  it('từ chối mật khẩu trùng tên đăng nhập (không phân biệt hoa thường)', () => {
    expect(validatePassword('SV2026abc', 'sv2026ABC')).toContain('Mật khẩu không được trùng tên đăng nhập.')
  })

  it('từ chối mật khẩu quá 72 byte', () => {
    expect(validatePassword('a'.repeat(70) + '123')).toContain('Mật khẩu quá dài (tối đa 72 byte).')
  })
})
