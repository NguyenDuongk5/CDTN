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
  <div>
    <div class="page-header">
      <h1>Thông báo</h1>
      <p>Theo dõi các cập nhật liên quan đến lớp, nhóm và chủ đề của bạn.</p>
    </div>

    <section class="app-card">
      <div class="toolbar">
        <el-segmented v-model="query.filter" :options="[
          { label: 'Tất cả', value: 'ALL' },
          { label: 'Chưa đọc', value: 'UNREAD' },
          { label: 'Đã đọc', value: 'READ' },
        ]" />
        <div class="toolbar__actions"><el-button :disabled="notifications.unreadCount === 0" :loading="busyId === -1" @click="markAllRead">Đánh dấu tất cả đã đọc</el-button><el-button :loading="loading" @click="refresh">Tải lại</el-button></div>
      </div>

      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="load-error">
        <el-button size="small" @click="refresh">Thử lại</el-button>
      </el-alert>

      <div v-loading="loading" class="notification-list">
        <EmptyState v-if="!loading && !loadError && rows.length === 0" :icon="Bell" :title="emptyTitle" />
        <article v-for="row in rows" :key="row.id" class="notification-item" :class="{ 'is-unread': !row.isRead }">
          <div class="notification-item__marker" aria-hidden="true" />
          <div class="notification-item__body">
            <div class="notification-item__heading">
              <h2>{{ row.title }}</h2>
              <el-tag :type="row.isRead ? 'info' : 'primary'" effect="light" size="small">
                {{ row.isRead ? 'Đã đọc' : 'Chưa đọc' }}
              </el-tag>
            </div>
            <p>{{ row.content }}</p>
            <div class="notification-item__meta">
              <span>{{ formatDateTime(row.createdAt) }}</span>
              <span class="notification-type">{{ row.type }}</span>
            </div>
            <div class="notification-item__actions">
              <el-button v-if="!row.isRead" size="small" :loading="busyId === row.id" :disabled="busyId !== null" @click="markRead(row)">
                Đánh dấu đã đọc
              </el-button>
              <el-button v-if="row.link" size="small" type="primary" plain :icon="LinkIcon" @click="openRelated(row)">
                Mở nội dung liên quan
              </el-button>
            </div>
          </div>
        </article>
      </div>

      <el-pagination v-if="total > 0" v-model:current-page="query.page" v-model:page-size="query.pageSize"
        class="pager" background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="total"
        @current-change="load" @size-change="() => { query.page = 1; load() }" />
    </section>
  </div>
</template>

<style scoped>
.toolbar { display: flex; justify-content: space-between; align-items: center; gap: 12px; margin-bottom: 18px; }.toolbar__actions { display: flex; flex-wrap: wrap; gap: 8px; }
.load-error { margin-bottom: 16px; }
.notification-list { min-height: 160px; }
.notification-item { position: relative; display: flex; gap: 14px; padding: 18px 16px; border-bottom: 1px solid var(--app-border); background: var(--app-surface); }
.notification-item:first-child { border-radius: 10px 10px 0 0; }
.notification-item.is-unread { background: var(--app-accent-soft); }
.notification-item__marker { width: 8px; height: 8px; margin-top: 8px; border-radius: 50%; background: transparent; flex: 0 0 auto; }
.notification-item.is-unread .notification-item__marker { background: var(--app-blue); box-shadow: 0 0 0 4px rgba(109, 141, 180, 0.16); }
.notification-item__body { min-width: 0; flex: 1; }
.notification-item__heading { display: flex; align-items: flex-start; justify-content: space-between; gap: 12px; }
.notification-item h2 { margin: 0; color: var(--app-primary); font-size: 16px; line-height: 1.5; }
.notification-item p { margin: 7px 0 9px; line-height: 1.6; white-space: pre-wrap; }
.notification-item__meta { display: flex; flex-wrap: wrap; gap: 8px 16px; color: var(--app-text-muted); font-size: 12px; }
.notification-type { color: var(--app-primary-hover); font-weight: 600; }
.notification-item__actions { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 13px; }
.pager { justify-content: flex-end; margin-top: 18px; flex-wrap: wrap; }
@media (max-width: 600px) { .toolbar { align-items: stretch; flex-direction: column; }.toolbar__actions { justify-content: space-between; } .notification-item { padding-inline: 8px; } }
</style>
