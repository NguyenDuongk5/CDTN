import type { UserRole } from '@/api/types'

export const ROLE_LABELS: Record<UserRole, string> = {
  ADMIN: 'Quản trị viên',
  LECTURER: 'Giảng viên',
  STUDENT: 'Sinh viên',
}

export const ROLE_TAG_TYPES: Record<UserRole, 'danger' | 'primary' | 'success'> = {
  ADMIN: 'danger',
  LECTURER: 'primary',
  STUDENT: 'success',
}

const ROLE_HOME: Record<UserRole, string> = {
  ADMIN: '/admin/dashboard',
  LECTURER: '/lecturer/dashboard',
  STUDENT: '/student/dashboard',
}

export function homePathFor(role: UserRole | null): string {
  return role ? ROLE_HOME[role] : '/login'
}

export function roleLabel(role: UserRole | null | undefined): string {
  return role ? ROLE_LABELS[role] : ''
}
