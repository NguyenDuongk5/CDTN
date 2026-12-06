import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import { defineComponent } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { resolveNavigation } from './guard'

const DashboardView = () => import('@/views/DashboardView.vue')

// Route "/" không hiển thị gì: guard luôn chuyển tới trang chủ theo vai trò.
const RedirectOnly = defineComponent({ name: 'RedirectOnly', render: () => null })

export const routes: RouteRecordRaw[] = [
  {
    path: '/login',
    component: () => import('@/layouts/AuthLayout.vue'),
    meta: { guestOnly: true },
    children: [{ path: '', name: 'login', component: () => import('@/views/auth/LoginView.vue'), meta: { title: 'Đăng nhập' } }],
  },
  {
    path: '/',
    component: () => import('@/layouts/MainLayout.vue'),
    children: [
      { path: '', name: 'home', component: RedirectOnly },
      {
        path: 'notifications',
        name: 'notifications',
        component: () => import('@/views/NotificationsView.vue'),
        meta: { title: 'Thông báo' },
      },
      {
        path: 'admin/dashboard',
        name: 'admin-dashboard',
        component: DashboardView,
        meta: { title: 'Tổng quan', roles: ['ADMIN'] },
      },
      {
        path: 'admin/faculties',
        name: 'admin-faculties',
        component: () => import('@/views/admin/FacultiesView.vue'),
        meta: { title: 'Quản lý khoa', roles: ['ADMIN'] },
      },
      {
        path: 'admin/classes',
        name: 'admin-classes',
        component: () => import('@/views/admin/ClassesView.vue'),
        meta: { title: 'Lớp chuyên đề', roles: ['ADMIN'] },
      },
      {
        path: 'admin/classes/:id(\\d+)',
        name: 'admin-class-detail',
        component: () => import('@/views/admin/ClassDetailView.vue'),
        props: true,
        meta: { title: 'Chi tiết lớp', roles: ['ADMIN'] },
      },
      {
        path: 'admin/lecturers',
        name: 'admin-lecturers',
        component: () => import('@/views/admin/AccountsView.vue'),
        props: { kind: 'lecturer' },
        meta: { title: 'Tài khoản giảng viên', roles: ['ADMIN'] },
      },
      {
        path: 'admin/students',
        name: 'admin-students',
        component: () => import('@/views/admin/AccountsView.vue'),
        props: { kind: 'student' },
        meta: { title: 'Tài khoản sinh viên', roles: ['ADMIN'] },
      },
      {
        path: 'lecturer/classes',
        name: 'lecturer-classes',
        component: () => import('@/views/lecturer/LecturerClassesView.vue'),
        meta: { title: 'Lớp của tôi', roles: ['LECTURER'] },
      },
      {
        path: 'lecturer/classes/:id(\\d+)',
        name: 'lecturer-class-detail',
        component: () => import('@/views/lecturer/LecturerClassDetailView.vue'),
        props: true,
        meta: { title: 'Chi tiết lớp', roles: ['LECTURER'] },
      },
      {
        path: 'lecturer/dashboard',
        name: 'lecturer-dashboard',
        component: DashboardView,
        meta: { title: 'Tổng quan', roles: ['LECTURER'] },
      },
      {
        path: 'student/dashboard',
        name: 'student-dashboard',
        component: DashboardView,
        meta: { title: 'Tổng quan', roles: ['STUDENT'] },
      },
      {
        path: 'student/classes',
        name: 'student-classes',
        component: () => import('@/views/student/StudentClassesView.vue'),
        meta: { title: 'Lớp của tôi', roles: ['STUDENT'] },
      },
      {
        path: 'student/classes/:id(\\d+)',
        name: 'student-class-detail',
        component: () => import('@/views/student/StudentClassDetailView.vue'),
        props: true,
        meta: { title: 'Chi tiết lớp', roles: ['STUDENT'] },
      },
      {
        path: 'student/classes/:classId(\\d+)/lecturer-groups/:groupId(\\d+)',
        name: 'student-group-topics',
        component: () => import('@/views/student/StudentGroupTopicsView.vue'),
        props: true,
        meta: { title: 'Chủ đề của nhóm giảng viên', roles: ['STUDENT'] },
      },
      {
        path: 'student/classes/:classId(\\d+)/lecturer-groups/:groupId(\\d+)/topics/:topicId(\\d+)',
        name: 'student-topic-detail',
        component: () => import('@/views/student/StudentTopicDetailView.vue'),
        props: true,
        meta: { title: 'Chi tiết chủ đề', roles: ['STUDENT'] },
      },
      {
        path: 'student/classes/:classId(\\d+)/requests',
        name: 'student-requests',
        component: () => import('@/views/student/StudentRequestsView.vue'),
        props: true,
        meta: { title: 'Yêu cầu của tôi', roles: ['STUDENT'] },
      },
      {
        path: 'student/classes/:classId(\\d+)/requests/:requestId(\\d+)',
        name: 'student-request-detail',
        component: () => import('@/views/student/StudentRequestDetailView.vue'),
        props: true,
        meta: { title: 'Chi tiết yêu cầu', roles: ['STUDENT'] },
      },
      {
        path: 'student/classes/:classId(\\d+)/my-group',
        name: 'student-my-group',
        component: () => import('@/views/student/StudentMyGroupView.vue'),
        props: true,
        meta: { title: 'Nhóm của tôi', roles: ['STUDENT'] },
      },
      {
        path: 'student/invitations',
        name: 'student-invitations',
        component: () => import('@/views/student/StudentInvitationsView.vue'),
        meta: { title: 'Lời mời của tôi', roles: ['STUDENT'] },
      },
      {
        path: 'profile',
        name: 'profile',
        component: () => import('@/views/ProfileView.vue'),
        meta: { title: 'Hồ sơ cá nhân' },
      },
      {
        path: 'change-password',
        name: 'change-password',
        component: () => import('@/views/auth/ChangePasswordView.vue'),
        meta: { title: 'Đổi mật khẩu' },
      },
    ],
  },
  {
    path: '/403',
    name: 'forbidden',
    component: () => import('@/views/errors/ForbiddenView.vue'),
    meta: { public: true, title: 'Không có quyền truy cập' },
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('@/views/errors/NotFoundView.vue'),
    meta: { public: true, title: 'Không tìm thấy trang' },
  },
]

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
  scrollBehavior: (_to, _from, saved) => saved ?? { top: 0 },
})

router.beforeEach(async (to) => {
  const auth = useAuthStore()
  await auth.initialize()
  return resolveNavigation(to, auth.snapshot())
})

const APP_NAME = 'Quản lý chuyên đề tốt nghiệp'
router.afterEach((to) => {
  document.title = to.meta.title ? `${to.meta.title} | ${APP_NAME}` : APP_NAME
})

export default router
