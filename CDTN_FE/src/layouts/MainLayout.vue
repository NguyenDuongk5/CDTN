<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { ArrowDown, Bell, Expand, Fold, Key, School, SwitchButton, User } from '@element-plus/icons-vue'
import { useAuthStore } from '@/stores/auth'
import { useNotificationStore } from '@/stores/notifications'
import { useMediaQuery } from '@/composables/useMediaQuery'
import { menuFor } from '@/utils/navigation'
import { roleLabel } from '@/utils/roles'

const auth = useAuthStore()
const notifications = useNotificationStore()
const route = useRoute()
const router = useRouter()

const isMobile = useMediaQuery('(max-width: 991px)')
const collapsed = ref(false)
const drawerOpen = ref(false)
const loggingOut = ref(false)

const menu = computed(() => menuFor(auth.role, auth.mustChangePassword))
const activePath = computed(() => route.path)
const pageTitle = computed(() => route.meta.title ?? '')
const breadcrumbs = computed(() => route.matched
  .map(record => typeof record.meta.title === 'string' ? record.meta.title : '')
  .filter(Boolean))
const initials = computed(() => {
  const parts = (auth.user?.fullName ?? '').trim().split(/\s+/)
  return (parts.at(-1)?.[0] ?? auth.user?.username[0] ?? '?').toUpperCase()
})

watch(
  () => route.fullPath,
  () => (drawerOpen.value = false),
)

watch(() => auth.user?.id, (userId) => {
  notifications.reset()
  if (userId) void notifications.loadUnreadCount(userId)
}, { immediate: true })

function toggleSidebar() {
  if (isMobile.value) drawerOpen.value = !drawerOpen.value
  else collapsed.value = !collapsed.value
}

async function onCommand(command: string) {
  if (command === 'profile') await router.push({ name: 'profile' })
  else if (command === 'change-password') await router.push({ name: 'change-password' })
  else if (command === 'logout') await confirmLogout()
}

async function confirmLogout() {
  try {
    await ElMessageBox.confirm('Bạn có chắc muốn đăng xuất khỏi hệ thống?', 'Đăng xuất', {
      confirmButtonText: 'Đăng xuất',
      cancelButtonText: 'Hủy',
      type: 'warning',
    })
  } catch {
    return
  }

  loggingOut.value = true
  const ok = await auth.logout()
  loggingOut.value = false
  if (ok) ElMessage.success('Đã đăng xuất.')
  else ElMessage.warning('Đã đăng xuất trên trình duyệt này. Không kết nối được máy chủ, hệ thống sẽ thu hồi phiên ở lần truy cập sau.')
  await router.replace({ name: 'login' })
}
</script>

<template>
  <div class="main-layout" :class="{ 'is-collapsed': collapsed && !isMobile }">
    <!-- Sidebar desktop -->
    <aside v-if="!isMobile" class="sidebar" aria-label="Thanh điều hướng">
      <div class="sidebar__brand">
        <el-icon :size="26"><School /></el-icon>
        <span v-show="!collapsed" class="sidebar__brand-text">CĐTN</span>
      </div>
      <el-menu :default-active="activePath" :collapse="collapsed" router class="sidebar__menu">
        <el-menu-item v-for="item in menu" :key="item.path" :index="item.path">
          <el-icon><component :is="item.icon" /></el-icon>
          <template #title>{{ item.label }}</template>
        </el-menu-item>
      </el-menu>
    </aside>

    <!-- Sidebar mobile -->
    <el-drawer
      v-else
      v-model="drawerOpen"
      direction="ltr"
      size="260px"
      :with-header="false"
      class="sidebar-drawer"
    >
      <div class="sidebar__brand">
        <el-icon :size="26"><School /></el-icon>
        <span class="sidebar__brand-text">CĐTN</span>
      </div>
      <el-menu :default-active="activePath" router class="sidebar__menu">
        <el-menu-item v-for="item in menu" :key="item.path" :index="item.path">
          <el-icon><component :is="item.icon" /></el-icon>
          <template #title>{{ item.label }}</template>
        </el-menu-item>
      </el-menu>
    </el-drawer>

    <div class="main">
        <header class="header">
            <div class="header__left">
                <el-button text
                           circle
                           :aria-label="isMobile ? 'Mở menu' : collapsed ? 'Mở rộng menu' : 'Thu gọn menu'"
                           @click="toggleSidebar">
                    <el-icon :size="20"><Expand v-if="isMobile || collapsed" /><Fold v-else /></el-icon>
                </el-button>
                <div class="header__context">
                  <el-breadcrumb v-if="!isMobile && breadcrumbs.length > 1" separator="/" aria-label="Đường dẫn hiện tại">
                    <el-breadcrumb-item v-for="item in breadcrumbs" :key="item">{{ item }}</el-breadcrumb-item>
                  </el-breadcrumb>
                  <span class="header__title">{{ pageTitle }}</span>
                </div>
            </div>

            <div class="header__actions">
                <el-tooltip :content="notifications.error ?? 'Thông báo'" placement="bottom">
                    <el-badge :value="notifications.unreadCount" :max="99" :hidden="notifications.unreadCount === 0" class="notification-badge">
                        <el-button text circle aria-label="Mở thông báo" :loading="notifications.loading" @click="router.push({ name: 'notifications' })">
                            <el-icon :size="20"><Bell /></el-icon>
                        </el-button>
                    </el-badge>
                </el-tooltip>

                <el-dropdown trigger="click" :disabled="loggingOut" @command="onCommand">
                    <button type="button" class="user-chip" aria-label="Tài khoản">
                        <el-avatar :size="34" class="user-chip__avatar">
                            {{ initials }}
                        </el-avatar>

                        <span v-if="!isMobile" class="user-chip__info">
                            <strong>{{ auth.user?.fullName }}</strong>
                            <small>{{ roleLabel(auth.role) }}</small>
                        </span>

                        <el-icon><ArrowDown /></el-icon>
                    </button>

                    <template #dropdown>
                        <el-dropdown-menu>
                            <el-dropdown-item command="profile" :icon="User">
                                Hồ sơ cá nhân
                            </el-dropdown-item>

                            <el-dropdown-item command="change-password" :icon="Key">
                                Đổi mật khẩu
                            </el-dropdown-item>

                            <el-dropdown-item command="logout"
                                              :icon="SwitchButton"
                                              divided>
                                Đăng xuất
                            </el-dropdown-item>
                        </el-dropdown-menu>
                    </template>
                </el-dropdown>
            </div>
        </header>


        <main class="content" v-loading="loggingOut">
            <el-alert v-if="auth.mustChangePassword"
                      type="warning"
                      show-icon
                      :closable="false"
                      class="content__notice"
                      title="Bạn đang dùng mật khẩu tạm do quản trị viên cấp. Vui lòng đổi mật khẩu để sử dụng các chức năng của hệ thống." />
            <RouterView />
        </main>
    </div>
  </div>
</template>

<style scoped>
.main-layout {
  display: flex;
  min-height: 100%;
}

.header__context { min-width: 0; }
.header__context :deep(.el-breadcrumb) { margin-bottom: 3px; font-size: 11px; }

.sidebar {
  position: sticky;
  top: 0;
  height: 100vh;
  width: var(--app-sidebar-width);
  flex-shrink: 0;
  background: var(--app-primary);
  border-right: 1px solid var(--app-primary-dark);
  box-shadow: 4px 0 18px rgba(47, 78, 111, 0.14);
  transition: width 0.2s ease;
  overflow: hidden;
}

@media (max-width: 600px) {
  .header { padding-inline: 12px; }
  .header__actions { gap: 4px; }
}

.is-collapsed .sidebar {
  width: var(--app-sidebar-collapsed);
}

.sidebar__brand {
  height: var(--app-header-height);
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 0 24px;
  color: var(--app-sidebar-text);
  border-bottom: 1px solid rgba(255, 255, 255, 0.14);
}

.sidebar__brand-text {
  font-weight: 800;
  font-size: 18px;
  letter-spacing: 0.5px;
}

.sidebar__menu {
  border-right: none;
  padding: 12px 8px;
  background: transparent;
  --el-menu-bg-color: transparent;
  --el-menu-text-color: var(--app-sidebar-muted);
  --el-menu-hover-bg-color: var(--app-primary-hover);
  --el-menu-active-color: #fff;
}

.sidebar__menu:not(.el-menu--collapse) {
  width: 100%;
}

.sidebar__menu :deep(.el-menu-item) {
  border-radius: 8px;
  height: 44px;
  margin-bottom: 4px;
  color: var(--app-sidebar-muted);
  transition: color 0.18s ease, background-color 0.18s ease;
}

.sidebar__menu :deep(.el-menu-item:hover),
.sidebar__menu :deep(.el-menu-item:focus) {
  color: #fff;
  background: var(--app-primary-hover);
}

.sidebar__menu :deep(.el-menu-item.is-active) {
  color: #fff;
  background: var(--app-primary-hover);
  box-shadow: inset 3px 0 0 var(--app-lavender), 0 4px 12px rgba(20, 40, 61, 0.18);
  font-weight: 600;
}

.sidebar-drawer :deep(.el-drawer__body) {
  padding: 0;
  color: var(--app-sidebar-text);
  background: var(--app-primary);
}

.main {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
}

.header {
  position: sticky;
  top: 0;
  z-index: 10;
  height: var(--app-header-height);
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 0 20px;
  background: rgba(255, 253, 251, 0.96);
  border-bottom: 1px solid var(--app-border);
  box-shadow: 0 3px 14px rgba(47, 78, 111, 0.06);
  backdrop-filter: blur(8px);
}

.header__left {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.header__actions {
  display: flex;
  align-items: center;
  gap: 10px;
}

.notification-badge :deep(.el-badge__content) {
  background: var(--app-orchid);
  border-color: var(--app-surface);
  color: var(--app-primary-dark);
  font-weight: 800;
}

.header__title {
  color: var(--app-primary);
  font-weight: 600;
  font-size: 16px;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.user-chip {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 4px 8px;
  border: none;
  border-radius: 10px;
  background: transparent;
  cursor: pointer;
  color: inherit;
  font: inherit;
}

.user-chip:hover,
.user-chip:focus-visible {
  background: var(--app-accent-soft);
  outline: none;
}

.user-chip__avatar {
  background: var(--app-primary-hover);
  color: #fff;
  font-weight: 600;
}

.user-chip__info {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  line-height: 1.25;
  max-width: 200px;
}

.user-chip__info strong {
  font-size: 14px;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
  max-width: 100%;
}

.user-chip__info small {
  color: var(--app-text-muted);
  font-size: 12px;
}

.content {
  flex: 1;
  padding: 24px;
  max-width: 1280px;
  width: 100%;
  margin: 0 auto;
  background: transparent;
}

.content__notice {
  margin-bottom: 20px;
}

@media (max-width: 767px) {
  .header {
    padding: 0 12px;
  }

  .content {
    padding: 16px 12px;
  }
}
</style>
