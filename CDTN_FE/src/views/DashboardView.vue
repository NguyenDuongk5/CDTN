<script setup lang="ts">
import { computed } from 'vue'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/api/types'
import { ROLE_TAG_TYPES, roleLabel } from '@/utils/roles'
import EmptyState from '@/components/EmptyState.vue'

const auth = useAuthStore()

// Mô tả phạm vi chức năng của từng vai trò (văn bản tĩnh, không phải số liệu).
const ROLE_SCOPE: Record<UserRole, { title: string; description: string }> = {
  ADMIN: {
    title: 'Thống kê toàn hệ thống chưa khả dụng',
    description:
      'Số liệu về lớp chuyên đề, tài khoản, chủ đề, nhóm sinh viên và đề xuất chờ duyệt sẽ hiển thị khi API thống kê được triển khai ở giai đoạn sau.',
  },
  LECTURER: {
    title: 'Chưa có dữ liệu lớp chuyên đề',
    description:
      'Danh sách lớp được phân công, nhóm giảng viên và các yêu cầu cần xét duyệt sẽ hiển thị khi các chức năng này được triển khai.',
  },
  STUDENT: {
    title: 'Chưa có dữ liệu lớp chuyên đề',
    description:
      'Lớp chuyên đề được tham gia, nhóm sinh viên và trạng thái đăng ký chủ đề sẽ hiển thị khi các chức năng này được triển khai.',
  },
}

const scope = computed(() => (auth.role ? ROLE_SCOPE[auth.role] : null))
const greeting = computed(() => {
  const h = new Date().getHours()
  return h < 11 ? 'Chào buổi sáng' : h < 14 ? 'Chào buổi trưa' : h < 18 ? 'Chào buổi chiều' : 'Chào buổi tối'
})
</script>

<template>
  <div>
    <div class="page-header">
      <h1>{{ greeting }}, {{ auth.user?.fullName }}</h1>
      <p>Trang tổng quan dành cho {{ roleLabel(auth.role).toLowerCase() }}.</p>
    </div>

    <section class="app-card" aria-labelledby="account-summary">
      <h2 id="account-summary" class="app-card__title">Tài khoản đang đăng nhập</h2>
      <el-descriptions :column="1" border class="summary">
        <el-descriptions-item label="Họ và tên">{{ auth.user?.fullName }}</el-descriptions-item>
        <el-descriptions-item label="Tên đăng nhập">{{ auth.user?.username }}</el-descriptions-item>
        <el-descriptions-item label="Vai trò">
          <el-tag v-if="auth.role" :type="ROLE_TAG_TYPES[auth.role]" effect="light">{{ roleLabel(auth.role) }}</el-tag>
        </el-descriptions-item>
      </el-descriptions>
    </section>

    <section v-if="scope" class="app-card" aria-label="Dữ liệu nghiệp vụ">
      <EmptyState :title="scope.title" :description="scope.description" />
    </section>
  </div>
</template>

<style scoped>
.summary {
  max-width: 640px;
}

.summary :deep(.el-descriptions__label) {
  width: 160px;
}
</style>
