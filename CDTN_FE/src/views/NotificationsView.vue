<script setup lang="ts">
import { computed, onBeforeUnmount, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { Bell, Link as LinkIcon } from '@element-plus/icons-vue'
import { ElMessage } from 'element-plus'
import { notificationApi } from '@/api/notifications'
import { toApiError } from '@/api/errors'
import type { NotificationDto } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { useNotificationStore } from '@/stores/notifications'
import { formatDateTime } from '@/utils/labels'
import { resolveInternalNotificationLink } from '@/utils/notificationLinks'
import EmptyState from '@/components/EmptyState.vue'

type ReadFilter = 'ALL' | 'UNREAD' | 'READ'

const auth = useAuthStore()
const notifications = useNotificationStore()
const router = useRouter()
const rows = ref<NotificationDto[]>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const busyId = ref<number | null>(null)
const query = reactive({ page: 1, pageSize: 10, filter: 'ALL' as ReadFilter })
let sequence = 0

const emptyTitle = computed(() => query.filter === 'ALL'
  ? 'Bạn chưa có thông báo nào'
  : 'Không có thông báo phù hợp với bộ lọc')

function filterValue(): boolean | undefined {
  return query.filter === 'ALL' ? undefined : query.filter === 'READ'
}

async function markAllRead(): Promise<void> {
  if (busyId.value !== null || notifications.unreadCount === 0) return
  busyId.value = -1
  try {
    await notificationApi.markAllRead()
    await refresh()
    ElMessage.success('Đã đánh dấu tất cả thông báo là đã đọc.')
  } catch (cause) { ElMessage.error(toApiError(cause).message) }
  finally { busyId.value = null }
}

async function load(): Promise<void> {
  const request = ++sequence
  const userId = auth.user?.id
  rows.value = []
  loading.value = true
  loadError.value = null
  try {
    const result = await notificationApi.list({ page: query.page, pageSize: query.pageSize, isRead: filterValue() })
    if (request !== sequence || auth.user?.id !== userId) return
    rows.value = result.items
    total.value = result.total
  } catch (cause) {
    if (request === sequence && auth.user?.id === userId) loadError.value = toApiError(cause).message
  } finally {
    if (request === sequence && auth.user?.id === userId) loading.value = false
  }
}

async function refresh(): Promise<void> {
  await Promise.all([load(), auth.user ? notifications.loadUnreadCount(auth.user.id) : Promise.resolve()])
}

async function markRead(row: NotificationDto): Promise<void> {
  if (busyId.value !== null) return
  busyId.value = row.id
  try {
    await notificationApi.markRead(row.id)
    if (query.filter === 'UNREAD' && rows.value.length === 1 && query.page > 1) query.page -= 1
    await refresh()
    ElMessage.success('Đã đánh dấu thông báo là đã đọc.')
  } catch (cause) {
    ElMessage.error(toApiError(cause).message)
  } finally {
    busyId.value = null
  }
}

async function openRelated(row: NotificationDto): Promise<void> {
  const target = resolveInternalNotificationLink(row.link, router)
  if (!target) {
    ElMessage.warning('Liên kết của thông báo không hợp lệ hoặc không còn được hỗ trợ.')
    return
  }
  await router.push(target)
}

watch(() => query.filter, () => { query.page = 1; void load() })
watch(() => auth.user?.id, (next, previous) => {
  if (next !== previous) { rows.value = []; total.value = 0; query.page = 1; sequence += 1 }
})
onBeforeUnmount(() => { sequence += 1 })
void refresh()
</script>


<template>
  <div class="notifications-page">

    <!-- Header -->
    <div class="page-header">
      <h1>Thông báo</h1>
      <p>Theo dõi các cập nhật liên quan đến lớp, nhóm và chủ đề của bạn.</p>
    </div>

    <!-- Hero -->
    <section class="notification-hero">
      <div class="hero-content">
        <div class="hero-label">
          <el-icon><Bell /></el-icon>
          TRUNG TÂM THÔNG BÁO
        </div>

        <h2>Cập nhật mới nhất dành cho bạn</h2>
        <p>
          Theo dõi thông tin về báo cáo chuyên đề, tiến độ thực hiện
          và các hoạt động trong hệ thống CDTN.
        </p>
      </div>

      <div class="hero-counter">
        <div class="counter-icon">
          <el-icon><Bell /></el-icon>
        </div>
        <div>
          <strong>{{ notifications.unreadCount }}</strong>
          <span>Thông báo chưa đọc</span>
        </div>
      </div>
    </section>

    <!-- Main notification card -->
    <section class="notification-panel">

      <div class="panel-heading">
        <div>
          <h2>Hộp thư thông báo</h2>
          <p>Các thông tin mới nhất từ hệ thống.</p>
        </div>

        <el-button
          :loading="loading"
          :icon="Bell"
          @click="refresh"
        >
          Làm mới
        </el-button>
      </div>

      <!-- Toolbar -->
      <div class="notification-toolbar">
        <el-segmented
          v-model="query.filter"
          :options="[
            { label: 'Tất cả', value: 'ALL' },
            { label: 'Chưa đọc', value: 'UNREAD' },
            { label: 'Đã đọc', value: 'READ' },
          ]"
        />

        <el-button
          type="primary"
          plain
          :disabled="notifications.unreadCount === 0 || busyId !== null"
          :loading="busyId === -1"
          @click="markAllRead"
        >
          Đánh dấu tất cả đã đọc
        </el-button>
      </div>

      <!-- Error -->
      <el-alert
        v-if="loadError"
        type="error"
        show-icon
        :closable="false"
        :title="loadError"
        class="load-error"
      >
        <el-button size="small" @click="refresh">
          Thử lại
        </el-button>
      </el-alert>

      <!-- List -->
      <div v-loading="loading" class="notification-list">

        <EmptyState
          v-if="!loading && !loadError && rows.length === 0"
          :icon="Bell"
          :title="emptyTitle"
          description="Những cập nhật mới sẽ được hiển thị tại đây."
        />

        <article
          v-for="row in rows"
          :key="row.id"
          class="notification-item"
          :class="{ 'is-unread': !row.isRead }"
        >
          <div class="notification-icon" :class="{ 'is-unread': !row.isRead }">
            <el-icon><Bell /></el-icon>
          </div>

          <div class="notification-body">

            <div class="notification-heading">
              <div class="notification-title">
                <h3>{{ row.title }}</h3>

                <span
                  v-if="!row.isRead"
                  class="unread-dot"
                  aria-label="Thông báo chưa đọc"
                />
              </div>

              <el-tag
                :type="row.isRead ? 'info' : 'primary'"
                effect="light"
                round
                size="small"
              >
                {{ row.isRead ? 'Đã đọc' : 'Chưa đọc' }}
              </el-tag>
            </div>

            <p class="notification-content">
              {{ row.content }}
            </p>

            <div class="notification-meta">
              <span class="meta-date">
                {{ formatDateTime(row.createdAt) }}
              </span>

              <span class="meta-type">
                {{ row.type }}
              </span>
            </div>

            <div class="notification-actions">

              <el-button
                v-if="!row.isRead"
                size="small"
                :loading="busyId === row.id"
                :disabled="busyId !== null"
                @click="markRead(row)"
              >
                Đánh dấu đã đọc
              </el-button>

              <el-button
                v-if="row.link"
                size="small"
                type="primary"
                plain
                :icon="LinkIcon"
                @click="openRelated(row)"
              >
                Mở nội dung liên quan
              </el-button>

            </div>
          </div>
        </article>
      </div>

      <!-- Pagination -->
      <div v-if="total > 0" class="pagination-area">
        <el-pagination
          v-model:current-page="query.page"
          v-model:page-size="query.pageSize"
          background
          layout="total, sizes, prev, pager, next"
          :page-sizes="[10, 20, 50]"
          :total="total"
          @current-change="load"
          @size-change="() => { query.page = 1; load() }"
        />
      </div>

    </section>
  </div>
</template>


<style scoped>
.notifications-page {
  width: 100%;
  max-width: 1500px;
  margin: 0 auto;
}

/* Hero */
.notification-hero {
  position: relative;
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 24px;
  min-height: 175px;
  padding: 30px 36px;
  margin-bottom: 24px;
  overflow: hidden;
  border-radius: 18px;
  color: white;
  background: linear-gradient(115deg, #172b55, #244c91 55%, #356ae6);
  box-shadow: 0 12px 30px rgba(35, 73, 145, 0.12);
}

.notification-hero::before,
.notification-hero::after {
  content: '';
  position: absolute;
  border: 1px solid rgba(255,255,255,.12);
  border-radius: 50%;
  pointer-events: none;
}

.notification-hero::before {
  width: 280px;
  height: 280px;
  top: -190px;
  right: 18%;
}

.notification-hero::after {
  width: 220px;
  height: 220px;
  bottom: -170px;
  right: 8%;
}

.hero-content {
  position: relative;
  z-index: 1;
  max-width: 650px;
}

.hero-label {
  display: flex;
  align-items: center;
  gap: 9px;
  color: #cbdcff;
  font-size: 11px;
  font-weight: 750;
  letter-spacing: 1.4px;
}

.hero-content h2 {
  margin: 15px 0 8px;
  color: white;
  font-size: 25px;
  font-weight: 750;
}

.hero-content p {
  margin: 0;
  color: #d4e1ff;
  font-size: 13px;
  line-height: 1.7;
}

.hero-counter {
  position: relative;
  z-index: 1;
  display: flex;
  align-items: center;
  gap: 14px;
  min-width: 205px;
  padding: 17px 20px;
  border: 1px solid rgba(255,255,255,.2);
  border-radius: 14px;
  background: rgba(255,255,255,.12);
  backdrop-filter: blur(8px);
}

.counter-icon {
  display: grid;
  place-items: center;
  width: 43px;
  height: 43px;
  border-radius: 12px;
  background: rgba(255,255,255,.17);
  font-size: 21px;
}

.hero-counter strong {
  display: block;
  color: white;
  font-size: 27px;
  line-height: 1.2;
}

.hero-counter span {
  display: block;
  margin-top: 4px;
  color: #d4e1ff;
  font-size: 11px;
}

/* Panel */
.notification-panel {
  padding: 26px;
  border: 1px solid var(--app-border);
  border-radius: 16px;
  background: var(--app-surface);
  box-shadow: var(--app-shadow);
}

.panel-heading {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 15px;
  padding-bottom: 20px;
  border-bottom: 1px solid var(--app-border);
}

.panel-heading h2 {
  margin: 0;
  color: var(--app-text);
  font-size: 18px;
  font-weight: 750;
}

.panel-heading p {
  margin: 6px 0 0;
  color: var(--app-text-muted);
  font-size: 12px;
}

/* Toolbar */
.notification-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 14px;
  padding: 20px 0;
}

.load-error {
  margin-bottom: 16px;
}

/* List */
.notification-list {
  min-height: 180px;
  display: grid;
  gap: 12px;
}

.notification-item {
  display: flex;
  align-items: flex-start;
  gap: 16px;
  padding: 20px;
  border: 1px solid var(--app-border);
  border-radius: 13px;
  background: white;
  transition: border-color .2s ease, box-shadow .2s ease, transform .2s ease;
}

.notification-item:hover {
  border-color: #cbd9f5;
  box-shadow: 0 5px 18px rgba(35,73,145,.07);
  transform: translateY(-1px);
}

.notification-item.is-unread {
  border-color: #d6e3ff;
  background: linear-gradient(110deg, #f3f7ff, #ffffff);
}

.notification-icon {
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 44px;
  height: 44px;
  border-radius: 12px;
  color: #75839a;
  background: #f1f4f8;
  font-size: 20px;
}

.notification-icon.is-unread {
  color: #356ae6;
  background: #e5edff;
}

.notification-body {
  min-width: 0;
  flex: 1;
}

.notification-heading {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
}

.notification-title {
  display: flex;
  align-items: center;
  gap: 9px;
  min-width: 0;
}

.notification-title h3 {
  margin: 0;
  color: var(--app-text);
  font-size: 15px;
  font-weight: 700;
  line-height: 1.5;
  overflow-wrap: anywhere;
}

.unread-dot {
  flex-shrink: 0;
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #356ae6;
  box-shadow: 0 0 0 4px rgba(53,106,230,.12);
}

.notification-content {
  margin: 9px 0 12px;
  color: #59677c;
  font-size: 13px;
  line-height: 1.7;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

.notification-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px 16px;
  color: var(--app-text-muted);
  font-size: 11px;
}

.meta-date {
  display: flex;
  align-items: center;
  gap: 5px;
}

.meta-type {
  padding: 4px 9px;
  border-radius: 6px;
  color: #46649c;
  background: #eef3fc;
  font-weight: 600;
}

.notification-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 15px;
}

/* Pagination */
.pagination-area {
  display: flex;
  justify-content: flex-end;
  padding-top: 22px;
  margin-top: 20px;
  border-top: 1px solid var(--app-border);
}

@media (max-width: 850px) {
  .notification-hero {
    align-items: flex-start;
    flex-direction: column;
  }

  .hero-counter {
    min-width: 190px;
  }
}

@media (max-width: 600px) {
  .notification-panel {
    padding: 16px;
  }

  .notification-hero {
    padding: 24px 20px;
    border-radius: 14px;
  }

  .hero-content h2 {
    font-size: 21px;
  }

  .panel-heading {
    align-items: flex-start;
    flex-direction: column;
  }

  .notification-toolbar {
    align-items: stretch;
    flex-direction: column;
  }

  .notification-toolbar :deep(.el-segmented) {
    width: 100%;
  }

  .notification-toolbar :deep(.el-segmented__item) {
    flex: 1;
  }

  .notification-toolbar .el-button {
    width: 100%;
    margin-left: 0;
  }

  .notification-item {
    gap: 11px;
    padding: 14px 11px;
  }

  .notification-icon {
    width: 36px;
    height: 36px;
    font-size: 17px;
  }

  .notification-heading {
    align-items: flex-start;
    flex-direction: column;
  }

  .notification-title h3 {
    font-size: 14px;
  }

  .notification-actions {
    flex-direction: column;
    align-items: stretch;
  }

  .notification-actions .el-button {
    margin-left: 0;
  }

  .pagination-area {
    justify-content: center;
    overflow-x: auto;
  }
}
</style>
