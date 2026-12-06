import type { RouteLocationRaw, RouteMeta, RouteRecordNameGeneric } from 'vue-router'
import type { UserRole } from '@/api/types'
import { homePathFor } from '@/utils/roles'

export interface AuthSnapshot {
  isAuthenticated: boolean
  role: UserRole | null
  mustChangePassword: boolean
}

/** Phần tối thiểu của một route cần cho guard (khớp cả route đã chuẩn hóa lẫn router.resolve()). */
export interface GuardTarget {
  name?: RouteRecordNameGeneric | null
  fullPath: string
  meta: RouteMeta
}

/**
 * Quy tắc điều hướng (hàm thuần để dễ kiểm thử). Đây chỉ là trải nghiệm người dùng;
 * quyền thật sự luôn được Backend kiểm tra ở từng API.
 */
export function resolveNavigation(to: GuardTarget, auth: AuthSnapshot): true | RouteLocationRaw {
  if (to.meta.public) return true

  if (to.meta.guestOnly) {
    if (!auth.isAuthenticated) return true
    return auth.mustChangePassword ? { name: 'change-password' } : homePathFor(auth.role)
  }

  if (!auth.isAuthenticated) return { name: 'login', query: to.fullPath === '/' ? {} : { redirect: to.fullPath } }

  if (auth.mustChangePassword && to.name !== 'change-password') return { name: 'change-password' }

  if (to.name === 'home') return homePathFor(auth.role)

  const roles = to.meta.roles
  if (roles && (!auth.role || !roles.includes(auth.role))) return { name: 'forbidden' }

  return true
}

/** Chỉ chấp nhận đường dẫn nội bộ, chống chuyển hướng ra trang ngoài (open redirect). */
export function isSafeRedirect(value: unknown): value is string {
  return typeof value === 'string' && value.startsWith('/') && !value.startsWith('//') && !value.startsWith('/\\')
}

/** Trang đích sau khi đăng nhập: ưu tiên ?redirect nếu hợp lệ và người dùng có quyền, ngược lại về trang chủ theo vai trò. */
export function postLoginTarget(
  redirect: unknown,
  auth: AuthSnapshot,
  resolve: (path: string) => GuardTarget,
): RouteLocationRaw {
  if (auth.mustChangePassword) return { name: 'change-password' }
  if (isSafeRedirect(redirect)) {
    const target = resolve(redirect)
    if (target.name !== 'not-found' && target.name !== 'home' && resolveNavigation(target, auth) === true)
      return redirect
  }
  return homePathFor(auth.role)
}
