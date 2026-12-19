<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { Refresh } from '@element-plus/icons-vue'
import { dashboardApi } from '@/api/dashboard'
import { toApiError } from '@/api/errors'
import type { DashboardStatistics } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import EmptyState from '@/components/EmptyState.vue'

const auth = useAuthStore()
const statistics = ref<DashboardStatistics | null>(null)
const selectedClassId = ref<number | null>(null)
const loading = ref(false)
const errorMessage = ref('')
let requestSequence = 0

const canViewStatistics = computed(() => auth.role === 'ADMIN' || auth.role === 'LECTURER')
const greeting = computed(() => {
  const h = new Date().getHours()
  return h < 11 ? 'Chào buổi sáng' : h < 14 ? 'Chào buổi trưa' : h < 18 ? 'Chào buổi chiều' : 'Chào buổi tối'
})
const hasClasses = computed(() => (statistics.value?.classes.length ?? 0) > 0)

const headlineCards = computed(() => {
  const value = statistics.value
  if (!value) return []
  return [
    { label: 'Lớp chuyên đề', value: value.classCounts.total, tone: 'primary' },
    { label: 'Chủ đề', value: value.topicCount, tone: 'accent' },
    { label: 'Yêu cầu chờ duyệt', value: value.pendingRequestCount, tone: 'warning' },
    { label: 'Nhóm sinh viên hoạt động', value: value.activeStudentGroupCount, tone: 'secondary' },
    { label: 'Assignment hiệu lực', value: value.assignmentCounts.total, tone: 'success' },
  ]
})

const classBreakdown = computed(() => {
  const counts = statistics.value?.classCounts
  if (!counts) return []
  return [
    { label: 'Nháp', value: counts.draft, color: '#9DA2CC' },
    { label: 'Đang mở', value: counts.open, color: '#4B6C8F' },
    { label: 'Đã khóa', value: counts.locked, color: '#C8A7CF' },
    { label: 'Đã đóng', value: counts.closed, color: '#7B8490' },
  ]
})

const progressBreakdown = computed(() => {
  const counts = statistics.value?.assignmentCounts
  if (!counts) return []
  return [
    { label: 'Chưa bắt đầu', value: counts.notStarted, color: '#9DA2CC' },
    { label: 'Đang thực hiện', value: counts.inProgress, color: '#4B6C8F' },
    { label: 'Tạm dừng', value: counts.suspended, color: '#E6C1BC' },
    { label: 'Hoàn thành', value: counts.completed, color: '#63A38C' },
  ]
})

function percentage(value: number, total: number): string {
  return total <= 0 ? '0%' : `${Math.max(4, Math.round((value / total) * 100))}%`
}

async function loadStatistics(): Promise<void> {
  if (!canViewStatistics.value) return
  const sequence = ++requestSequence
  loading.value = true
  errorMessage.value = ''
  try {
    const result = await dashboardApi.statistics(selectedClassId.value ?? undefined)
    if (sequence !== requestSequence) return
    statistics.value = result
  } catch (error) {
    if (sequence !== requestSequence) return
    errorMessage.value = toApiError(error).message || 'Không thể tải số liệu thống kê.'
  } finally {
    if (sequence === requestSequence) loading.value = false
  }
}

watch(selectedClassId, () => void loadStatistics())
watch(
  () => auth.user?.id,
  () => {
    requestSequence += 1
    statistics.value = null
    selectedClassId.value = null
    errorMessage.value = ''
    if (canViewStatistics.value) void loadStatistics()
  },
)

onMounted(() => void loadStatistics())
</script>

<template>
  <div>
    <div class="page-header dashboard-header">
      <div>
        <h1>{{ greeting }}, {{ auth.user?.fullName }}</h1>
        <p v-if="canViewStatistics">Số liệu được giới hạn theo phạm vi lớp và phân công hiện tại của bạn.</p>
        <p v-else>Truy cập nhanh các chức năng sinh viên từ menu bên trái.</p>
      </div>
      <el-select
        v-if="canViewStatistics && statistics?.classes.length"
        v-model="selectedClassId"
        clearable
        placeholder="Tất cả lớp được phép xem"
        class="class-filter"
        :disabled="loading"
        aria-label="Lọc thống kê theo lớp"
      >
        <el-option
          v-for="item in statistics.classes"
          :key="item.id"
          :label="`${item.code} — ${item.name}`"
          :value="item.id"
        />
      </el-select>
    </div>

    <section v-if="!canViewStatistics" class="app-card">
      <EmptyState
        title="Khu vực sinh viên"
        description="Bạn có thể xem lớp được cấp quyền, nhóm của mình, yêu cầu, lời mời và thông báo từ menu." 
      />
    </section>

    <section v-else class="dashboard-content" aria-live="polite">
      <div v-if="loading && !statistics" class="app-card skeleton-grid" aria-label="Đang tải thống kê">
        <el-skeleton :rows="6" animated />
      </div>

      <div v-else-if="errorMessage && !statistics" class="app-card error-panel">
        <el-result icon="error" title="Không thể tải dashboard" :sub-title="errorMessage">
          <template #extra>
            <el-button type="primary" :icon="Refresh" :loading="loading" @click="loadStatistics">Thử lại</el-button>
          </template>
        </el-result>
      </div>

      <template v-else-if="statistics">
        <el-alert v-if="errorMessage" type="error" :title="errorMessage" show-icon :closable="false" class="refresh-error">
          <template #default>
            <el-button size="small" :icon="Refresh" :loading="loading" @click="loadStatistics">Thử tải lại</el-button>
          </template>
        </el-alert>

        <EmptyState
          v-if="!hasClasses"
          title="Chưa có dữ liệu trong phạm vi"
          description="Chưa có lớp chuyên đề nào bạn được phép xem để tổng hợp thống kê."
          class="app-card"
        />

        <template v-else>
          <div class="stat-grid" :class="{ 'is-loading': loading }">
            <article v-for="card in headlineCards" :key="card.label" class="stat-card" :data-tone="card.tone">
              <span>{{ card.label }}</span>
              <strong>{{ card.value.toLocaleString('vi-VN') }}</strong>
            </article>
          </div>

          <div class="chart-grid" :class="{ 'is-loading': loading }">
            <section class="app-card chart-card">
              <div class="chart-title">
                <div>
                  <h2>Trạng thái lớp</h2>
                  <p>{{ statistics.classCounts.total }} lớp trong phạm vi đang chọn</p>
                </div>
              </div>
              <div v-if="statistics.classCounts.total" class="bar-list">
                <div v-for="item in classBreakdown" :key="item.label" class="bar-row">
                  <div class="bar-label"><span>{{ item.label }}</span><strong>{{ item.value }}</strong></div>
                  <div class="bar-track"><span :style="{ width: percentage(item.value, statistics.classCounts.total), backgroundColor: item.color }" /></div>
                </div>
              </div>
              <el-empty v-else description="Không có lớp trong bộ lọc" :image-size="72" />
            </section>

            <section class="app-card chart-card">
              <div class="chart-title">
                <div>
                  <h2>Tiến độ thực hiện</h2>
                  <p>{{ statistics.assignmentCounts.total }} assignment còn hiệu lực</p>
                </div>
              </div>
              <div v-if="statistics.assignmentCounts.total" class="bar-list">
                <div v-for="item in progressBreakdown" :key="item.label" class="bar-row">
                  <div class="bar-label"><span>{{ item.label }}</span><strong>{{ item.value }}</strong></div>
                  <div class="bar-track"><span :style="{ width: percentage(item.value, statistics.assignmentCounts.total), backgroundColor: item.color }" /></div>
                </div>
              </div>
              <el-empty v-else description="Chưa có assignment hiệu lực" :image-size="72" />
            </section>
          </div>
        </template>
      </template>
    </section>
  </div>
</template>

<style scoped>
.dashboard-header {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 20px;
}
.class-filter { width: min(360px, 100%); }
.dashboard-content { min-height: 300px; }
.stat-grid {
  display: grid;
  grid-template-columns: repeat(5, minmax(150px, 1fr));
  gap: 16px;
  margin-bottom: 18px;
}
.stat-card {
  position: relative;
  overflow: hidden;
  min-height: 112px;
  padding: 20px;
  border: 1px solid rgba(47, 78, 111, 0.12);
  border-radius: 14px;
  background: rgba(255, 255, 255, 0.94);
  box-shadow: 0 8px 24px rgba(47, 78, 111, 0.08);
}
.stat-card::before {
  content: '';
  position: absolute;
  inset: 0 auto 0 0;
  width: 5px;
  background: var(--tone, #2F4E6F);
}
.stat-card[data-tone='accent'] { --tone: #6D8DB4; }
.stat-card[data-tone='warning'] { --tone: #C8A7CF; }
.stat-card[data-tone='secondary'] { --tone: #9DA2CC; }
.stat-card[data-tone='success'] { --tone: #63A38C; }
.stat-card span { display: block; color: #5A6573; font-size: 14px; line-height: 1.4; }
.stat-card strong { display: block; margin-top: 10px; color: #2F4E6F; font-size: 30px; line-height: 1; }
.chart-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 18px; }
.chart-card h2 { margin: 0; color: #2F4E6F; font-size: 18px; }
.chart-card p { margin: 5px 0 0; color: #707984; font-size: 13px; }
.bar-list { display: grid; gap: 18px; margin-top: 24px; }
.bar-label { display: flex; justify-content: space-between; margin-bottom: 7px; color: #394554; font-size: 14px; }
.bar-track { height: 10px; overflow: hidden; border-radius: 999px; background: #EDF0F3; }
.bar-track span { display: block; height: 100%; border-radius: inherit; transition: width .25s ease; }
.is-loading { opacity: .55; pointer-events: none; }
.refresh-error { margin-bottom: 16px; }
.error-panel, .skeleton-grid { min-height: 280px; }
@media (max-width: 1200px) { .stat-grid { grid-template-columns: repeat(3, minmax(150px, 1fr)); } }
@media (max-width: 760px) {
  .dashboard-header { align-items: stretch; flex-direction: column; }
  .class-filter { width: 100%; }
  .stat-grid, .chart-grid { grid-template-columns: 1fr; }
}
</style>

