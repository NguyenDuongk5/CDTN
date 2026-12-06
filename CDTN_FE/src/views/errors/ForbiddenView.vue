<script setup lang="ts">
import { computed } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { homePathFor } from '@/utils/roles'

const auth = useAuthStore()
const home = computed(() => (auth.isAuthenticated ? homePathFor(auth.role) : '/login'))
</script>

<template>
  <main class="error-page">
    <el-result icon="warning" title="403 - Không có quyền truy cập" sub-title="Tài khoản của bạn không được phép xem trang này.">
      <template #extra>
        <RouterLink :to="home">
          <el-button type="primary">{{ auth.isAuthenticated ? 'Về trang tổng quan' : 'Đăng nhập' }}</el-button>
        </RouterLink>
      </template>
    </el-result>
  </main>
</template>

<style scoped>
.error-page {
  min-height: 100%;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 24px;
}
</style>
