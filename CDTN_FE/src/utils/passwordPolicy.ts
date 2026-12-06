// Mô phỏng CDTN.BLL/Auth/PasswordPolicy.cs để báo lỗi sớm trên giao diện.
// Backend vẫn là nơi kiểm tra chính thức.

export const PASSWORD_MIN_LENGTH = 8
export const PASSWORD_MAX_BYTES = 72

export interface PasswordRule {
  key: 'length' | 'letter' | 'digit' | 'noSpace' | 'maxBytes' | 'notUsername'
  label: string
  passed: boolean
}

const utf8 = new TextEncoder()

export function passwordRules(password: string, username?: string | null): PasswordRule[] {
  const rules: PasswordRule[] = [
    { key: 'length', label: `Ít nhất ${PASSWORD_MIN_LENGTH} ký tự`, passed: password.length >= PASSWORD_MIN_LENGTH },
    { key: 'letter', label: 'Có ít nhất một chữ cái', passed: /\p{L}/u.test(password) },
    { key: 'digit', label: 'Có ít nhất một chữ số', passed: /\p{Nd}/u.test(password) },
    { key: 'noSpace', label: 'Không chứa khoảng trắng', passed: password.length > 0 && !/\s/u.test(password) },
    {
      key: 'maxBytes',
      label: `Không quá ${PASSWORD_MAX_BYTES} byte`,
      passed: utf8.encode(password).length <= PASSWORD_MAX_BYTES,
    },
  ]
  if (username?.trim())
    rules.push({
      key: 'notUsername',
      label: 'Không trùng tên đăng nhập',
      passed: password.length > 0 && password.toLowerCase() !== username.trim().toLowerCase(),
    })
  return rules
}

/** Danh sách lỗi (rỗng nếu hợp lệ), cùng nội dung với thông báo của Backend. */
export function validatePassword(password: string | null | undefined, username?: string | null): string[] {
  if (!password) return ['Mật khẩu không được để trống.']

  const messages: Record<PasswordRule['key'], string> = {
    length: `Mật khẩu phải có ít nhất ${PASSWORD_MIN_LENGTH} ký tự.`,
    maxBytes: `Mật khẩu quá dài (tối đa ${PASSWORD_MAX_BYTES} byte).`,
    letter: 'Mật khẩu phải có ít nhất một chữ cái.',
    digit: 'Mật khẩu phải có ít nhất một chữ số.',
    noSpace: 'Mật khẩu không được chứa khoảng trắng.',
    notUsername: 'Mật khẩu không được trùng tên đăng nhập.',
  }
  return passwordRules(password, username)
    .filter((r) => !r.passed)
    .map((r) => messages[r.key])
}
