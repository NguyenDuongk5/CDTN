import { describe, expect, it } from 'vitest'
import type { RouteMeta } from 'vue-router'
import { isSafeRedirect, postLoginTarget, resolveNavigation, type AuthSnapshot, type GuardTarget } from './guard'

const guest: AuthSnapshot = { isAuthenticated: false, role: null, mustChangePassword: false }
const admin: AuthSnapshot = { isAuthenticated: true, role: 'ADMIN', mustChangePassword: false }
const student: AuthSnapshot = { isAuthenticated: true, role: 'STUDENT', mustChangePassword: false }
const newLecturer: AuthSnapshot = { isAuthenticated: true, role: 'LECTURER', mustChangePassword: true }

function target(name: string, fullPath: string, meta: RouteMeta = {}): GuardTarget {
  return { name, fullPath, meta }
}

const login = target('login', '/login', { guestOnly: true })
const home = target('home', '/')
const adminDash = target('admin-dashboard', '/admin/dashboard', { roles: ['ADMIN'] })
const profile = target('profile', '/profile')
const changePwd = target('change-password', '/change-password')
const forbidden = target('forbidden', '/403', { public: true })

describe('resolveNavigation', () => {
  it('chuyển khách về đăng nhập kèm redirect', () => {
    expect(resolveNavigation(adminDash, guest)).toEqual({ name: 'login', query: { redirect: '/admin/dashboard' } })
    expect(resolveNavigation(home, guest)).toEqual({ name: 'login', query: {} })
  })

  it('cho khách vào trang đăng nhập và trang công khai', () => {
    expect(resolveNavigation(login, guest)).toBe(true)
    expect(resolveNavigation(forbidden, guest)).toBe(true)
  })

  it('người đã đăng nhập vào /login thì về trang chủ theo vai trò', () => {
    expect(resolveNavigation(login, admin)).toBe('/admin/dashboard')
    expect(resolveNavigation(home, student)).toBe('/student/dashboard')
  })

  it('chặn truy cập trang của vai trò khác', () => {
    expect(resolveNavigation(adminDash, student)).toEqual({ name: 'forbidden' })
    expect(resolveNavigation(adminDash, admin)).toBe(true)
    expect(resolveNavigation(profile, student)).toBe(true)
  })

  it('bắt buộc đổi mật khẩu trước khi vào bất kỳ trang nghiệp vụ nào', () => {
    expect(resolveNavigation(profile, newLecturer)).toEqual({ name: 'change-password' })
    expect(resolveNavigation(home, newLecturer)).toEqual({ name: 'change-password' })
    expect(resolveNavigation(login, newLecturer)).toEqual({ name: 'change-password' })
    expect(resolveNavigation(changePwd, newLecturer)).toBe(true)
  })
})

describe('isSafeRedirect', () => {
  it.each(['/profile', '/admin/dashboard?x=1'])('chấp nhận đường dẫn nội bộ %s', (v) => {
    expect(isSafeRedirect(v)).toBe(true)
  })

  it.each(['https://evil.example', '//evil.example', '/\\evil.example', 'profile', '', null, 123, ['/a']])(
    'từ chối %s',
    (v) => {
      expect(isSafeRedirect(v)).toBe(false)
    },
  )
})

describe('postLoginTarget', () => {
  const routes: Record<string, GuardTarget> = {
    '/admin/dashboard': adminDash,
    '/profile': profile,
    '/': home,
  }
  const resolve = (p: string) => routes[p.split('?')[0]!] ?? target('not-found', p, { public: true })

  it('dùng redirect hợp lệ mà người dùng có quyền', () => {
    expect(postLoginTarget('/profile', student, resolve)).toBe('/profile')
  })

  it('bỏ qua redirect của vai trò khác, trang không tồn tại hoặc ra ngoài', () => {
    expect(postLoginTarget('/admin/dashboard', student, resolve)).toBe('/student/dashboard')
    expect(postLoginTarget('/khong-co', student, resolve)).toBe('/student/dashboard')
    expect(postLoginTarget('//evil.example', admin, resolve)).toBe('/admin/dashboard')
    expect(postLoginTarget(undefined, admin, resolve)).toBe('/admin/dashboard')
  })

  it('luôn tới đổi mật khẩu nếu bắt buộc', () => {
    expect(postLoginTarget('/profile', newLecturer, resolve)).toEqual({ name: 'change-password' })
  })
})
