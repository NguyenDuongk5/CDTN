<script setup lang="ts">
import { School } from '@element-plus/icons-vue'
</script>

<template>
  <div class="auth-layout">
    <aside class="auth-layout__brand" aria-hidden="true">
      <div class="brand-inner">
        <el-icon :size="48"><School /></el-icon>
        <h2>Hệ thống quản lý chuyên đề tốt nghiệp</h2>
        <p>Đăng ký chủ đề, tổ chức nhóm và theo dõi tiến độ thực hiện chuyên đề tốt nghiệp.</p>
      </div>
    </aside>
    <main class="auth-layout__content">
      <RouterView />
    </main>
  </div>
</template>

<style scoped>
.auth-layout {
  min-height: 100%;
  display: grid;
  grid-template-columns: minmax(0, 5fr) minmax(0, 6fr);
}

.auth-layout__brand {
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 48px;
  color: #fff;
  background:
    radial-gradient(circle at 18% 18%, rgba(157, 162, 204, 0.34), transparent 38%),
    radial-gradient(circle at 80% 85%, rgba(230, 193, 188, 0.2), transparent 34%),
    linear-gradient(145deg, var(--app-primary) 0%, var(--app-primary-hover) 100%);
}

.brand-inner {
  max-width: 380px;
}

.brand-inner h2 {
  margin: 20px 0 12px;
  font-size: 28px;
  line-height: 1.3;
}

.brand-inner p {
  margin: 0;
  opacity: 0.85;
  line-height: 1.7;
}

.auth-layout__content {
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 32px 20px;
  background:
    radial-gradient(circle at 92% 8%, rgba(200, 167, 207, 0.16), transparent 30%),
    var(--app-bg);
}

@media (max-width: 900px) {
  .auth-layout {
    grid-template-columns: 1fr;
  }

  .auth-layout__brand {
    display: none;
  }

  .auth-layout__content {
    background: var(--app-bg);
  }
}
</style>
