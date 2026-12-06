import { markRaw, type Component } from 'vue'
import { Avatar, Key, Message, OfficeBuilding, Odometer, School, User, UserFilled } from '@element-plus/icons-vue'
import type { UserRole } from '@/api/types'
import { homePathFor } from './roles'

export interface MenuItem {
  path: string
  label: string
  icon: Component
}

/**
 * Menu theo vai trò. Chỉ liệt kê các trang đã thực sự có ở giai đoạn này;
 * chức năng nghiệp vụ (lớp, nhóm, chủ đề...) sẽ được thêm khi có API tương ứng.
 * Ẩn menu chỉ để gọn giao diện, KHÔNG phải cơ chế bảo mật.
 */
export function menuFor(role: UserRole | null, mustChangePassword: boolean): MenuItem[] {
  const changePassword: MenuItem = { path: '/change-password', label: 'Đổi mật khẩu', icon: markRaw(Key) }
  if (!role) return []
  if (mustChangePassword) return [changePassword]
  const admin: MenuItem[] =
    role === 'ADMIN'
      ? [
          { path: '/admin/faculties', label: 'Quản lý khoa', icon: markRaw(OfficeBuilding) },
          { path: '/admin/classes', label: 'Lớp chuyên đề', icon: markRaw(School) },
          { path: '/admin/lecturers', label: 'Tài khoản giảng viên', icon: markRaw(UserFilled) },
          { path: '/admin/students', label: 'Tài khoản sinh viên', icon: markRaw(Avatar) },
        ]
      : []
  const lecturer: MenuItem[] =
    role === 'LECTURER' ? [{ path: '/lecturer/classes', label: 'Lớp của tôi', icon: markRaw(School) }] : []
  const student: MenuItem[] =
    role === 'STUDENT' ? [{ path: '/student/classes', label: 'Lớp của tôi', icon: markRaw(School) }] : []
  return [
    { path: homePathFor(role), label: 'Tổng quan', icon: markRaw(Odometer) },
    ...admin,
    ...lecturer,
    ...student,
    ...(role === 'STUDENT' ? [{ path: '/student/invitations', label: 'Lời mời của tôi', icon: markRaw(Message) }] : []),
    { path: '/profile', label: 'Hồ sơ cá nhân', icon: markRaw(User) },
    changePassword,
  ]
}
