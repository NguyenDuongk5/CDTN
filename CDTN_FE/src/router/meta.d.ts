import 'vue-router'
import type { UserRole } from '@/api/types'

declare module 'vue-router' {
  interface RouteMeta {
    /** Tiêu đề trang (tab trình duyệt và header). */
    title?: string
    /** Chỉ dành cho người chưa đăng nhập (trang đăng nhập). */
    guestOnly?: boolean
    /** Ai cũng xem được (403, 404). */
    public?: boolean
    /** Vai trò được phép; bỏ trống = mọi người đã đăng nhập. */
    roles?: UserRole[]
  }
}

export {}
