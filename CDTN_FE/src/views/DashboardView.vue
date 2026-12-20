
<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { Refresh } from '@element-plus/icons-vue'
import { dashboardApi } from '@/api/dashboard'
import { toApiError } from '@/api/errors'
import type { DashboardStatistics } from '@/api/types'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const statistics = ref<DashboardStatistics | null>(null)
const selectedClassId = ref<number | null>(null)
const loading = ref(false)
const errorMessage = ref('')
let requestSequence = 0

const canViewStatistics = computed(
  () => auth.role === 'ADMIN' || auth.role === 'LECTURER'
)

const greeting = computed(() => {
  const h = new Date().getHours()
  return h < 11 ? 'Chào buổi sáng' :
    h < 14 ? 'Chào buổi trưa' :
    h < 18 ? 'Chào buổi chiều' : 'Chào buổi tối'
})

const hasClasses = computed(
  () => (statistics.value?.classes.length ?? 0) > 0
)

const studentFeatures = [
  {
    number: '01',
    title: 'Lớp chuyên đề',
    description: 'Theo dõi thông tin lớp học, giảng viên phụ trách và các hoạt động chuyên đề được phân công.',
    label: 'QUẢN LÝ HỌC TẬP',
    tone: 'blue',
  },
  {
    number: '02',
    title: 'Nhóm sinh viên',
    description: 'Làm việc cùng các thành viên trong nhóm, theo dõi chủ đề và phối hợp thực hiện chuyên đề.',
    label: 'LÀM VIỆC NHÓM',
    tone: 'purple',
  },
  {
    number: '03',
    title: 'Đề xuất chủ đề',
    description: 'Khám phá ý tưởng, gửi đề xuất chủ đề và theo dõi quá trình xét duyệt từ giảng viên.',
    label: 'PHÁT TRIỂN Ý TƯỞNG',
    tone: 'orange',
  },
]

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
    { label: 'Nháp', value: counts.draft, color: '#9AB5F3' },
    { label: 'Đang mở', value: counts.open, color: '#356AE6' },
    { label: 'Đã khóa', value: counts.locked, color: '#A9B9E8' },
    { label: 'Đã đóng', value: counts.closed, color: '#718096' },
  ]
})

const progressBreakdown = computed(() => {
  const counts = statistics.value?.assignmentCounts
  if (!counts) return []

  return [
    { label: 'Chưa bắt đầu', value: counts.notStarted, color: '#9AB5F3' },
    { label: 'Đang thực hiện', value: counts.inProgress, color: '#356AE6' },
    { label: 'Tạm dừng', value: counts.suspended, color: '#F0B86E' },
    { label: 'Hoàn thành', value: counts.completed, color: '#4F9A72' },
  ]
})

function percentage(value: number, total: number): string {
  return total <= 0 ? '0%' :
    `${Math.max(4, Math.round((value / total) * 100))}%`
}

async function loadStatistics(): Promise<void> {
  if (!canViewStatistics.value) return

  const sequence = ++requestSequence
  loading.value = true
  errorMessage.value = ''

  try {
    const result = await dashboardApi.statistics(
      selectedClassId.value ?? undefined
    )

    if (sequence !== requestSequence) return
    statistics.value = result
  } catch (error) {
    if (sequence !== requestSequence) return
    errorMessage.value =
      toApiError(error).message || 'Không thể tải số liệu thống kê.'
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
  <div class="dashboard-page">

    <!-- STUDENT DASHBOARD -->
    <template v-if="!canViewStatistics">

      <section class="student-hero">
        <div class="hero-content">
          <div class="hero-eyebrow">
            <span class="hero-dot"></span>
            CDTN · HỆ THỐNG QUẢN LÝ CHUYÊN ĐỀ TỐT NGHIỆP
          </div>

          <h1>
            {{ greeting }},
            <span>{{ auth.user?.fullName || 'bạn' }}!</span>
          </h1>

          <p class="hero-description">
            Chào mừng bạn đến với không gian quản lý chuyên đề tốt nghiệp.
            Hãy bắt đầu hành trình học tập, kết nối nhóm và phát triển
            ý tưởng của mình tại đây.
          </p>

          <div class="hero-note">
            <span class="hero-note-icon">✦</span>
            <span>Học tập chủ động · Hợp tác hiệu quả · Hoàn thành chuyên đề</span>
          </div>
        </div>

        <div class="hero-visual" aria-hidden="true">
          <div class="visual-orbit orbit-one"></div>
          <div class="visual-orbit orbit-two"></div>
          <div class="visual-circle">
            <div class="visual-document">
              <div class="document-top"></div>
              <div class="document-line"></div>
              <div class="document-line short"></div>
              <div class="document-line"></div>
              <div class="document-check">✓</div>
            </div>
          </div>
          <div class="visual-bubble bubble-one">✦</div>
          <div class="visual-bubble bubble-two">✓</div>
          <div class="visual-caption">YOUR JOURNEY STARTS HERE</div>
        </div>
      </section>

      <section class="welcome-section">
        <div>
          <div class="section-eyebrow">STUDENT WORKSPACE</div>
          <h2>Không gian học tập của bạn</h2>
          <p>
            Tất cả những gì bạn cần để quản lý và thực hiện chuyên đề tốt nghiệp.
          </p>
        </div>
        <div class="workspace-badge">
          <span></span>
          Khu vực sinh viên
        </div>
      </section>

      <section class="feature-grid">
        <article
          v-for="feature in studentFeatures"
          :key="feature.number"
          class="feature-card"
          :data-tone="feature.tone"
        >
          <div class="feature-top">
            <span class="feature-number">{{ feature.number }}</span>
            <span class="feature-symbol">
              <template v-if="feature.number === '01'">▤</template>
              <template v-else-if="feature.number === '02'">◎</template>
              <template v-else>✧</template>
            </span>
          </div>

          <div class="feature-label">{{ feature.label }}</div>
          <h3>{{ feature.title }}</h3>
          <p>{{ feature.description }}</p>

          <div class="feature-bottom">
            <span>Truy cập từ menu bên trái</span>
            <span class="feature-arrow">↗</span>
          </div>
        </article>
      </section>

      <section class="student-guide">
        <div class="guide-icon">i</div>
        <div>
          <h3>Bắt đầu với chuyên đề của bạn</h3>
          <p>
            Chọn <strong>Lớp của tôi</strong> để xem các lớp được cấp quyền,
            thông tin nhóm và những hoạt động bạn có thể tham gia.
            Kiểm tra <strong>Lời mời của tôi</strong> để không bỏ lỡ
            các lời mời tham gia nhóm.
          </p>
        </div>
      </section>

      <footer class="dashboard-footer">
        <span>CDTN</span>
        <span>Hệ thống quản lý chuyên đề tốt nghiệp</span>
      </footer>

    </template>

    <!-- ADMIN / LECTURER DASHBOARD -->
    <template v-else>

      <div class="page-header dashboard-header">
        <div>
          <h1>{{ greeting }}, {{ auth.user?.fullName }}</h1>
          <p>
            Số liệu được giới hạn theo phạm vi lớp và phân công hiện tại của bạn.
          </p>
        </div>

        <el-select
          v-if="statistics?.classes.length"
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

      <section class="dashboard-content" aria-live="polite">
        <div
          v-if="loading && !statistics"
          class="app-card"
          aria-label="Đang tải thống kê"
        >
          <el-skeleton :rows="6" animated />
        </div>

        <div v-else-if="errorMessage && !statistics" class="app-card">
          <el-result
            icon="error"
            title="Không thể tải dashboard"
            :sub-title="errorMessage"
          >
            <template #extra>
              <el-button
                type="primary"
                :icon="Refresh"
                :loading="loading"
                @click="loadStatistics"
              >
                Thử lại
              </el-button>
            </template>
          </el-result>
        </div>

        <template v-else-if="statistics">
          <el-alert
            v-if="errorMessage"
            type="error"
            :title="errorMessage"
            show-icon
            :closable="false"
            class="refresh-error"
          >
            <template #default>
              <el-button
                size="small"
                :icon="Refresh"
                :loading="loading"
                @click="loadStatistics"
              >
                Thử tải lại
              </el-button>
            </template>
          </el-alert>

          <el-empty
            v-if="!hasClasses"
            description="Chưa có lớp chuyên đề nào trong phạm vi được phép xem."
            class="app-card"
          />

          <template v-else>
            <div class="stat-grid" :class="{ 'is-loading': loading }">
              <article
                v-for="card in headlineCards"
                :key="card.label"
                class="stat-card"
                :data-tone="card.tone"
              >
                <span>{{ card.label }}</span>
                <strong>{{ card.value.toLocaleString('vi-VN') }}</strong>
              </article>
            </div>

            <div class="chart-grid" :class="{ 'is-loading': loading }">
              <section class="app-card chart-card">
                <h2>Trạng thái lớp</h2>
                <p>{{ statistics.classCounts.total }} lớp trong phạm vi đang chọn</p>

                <div
                  v-if="statistics.classCounts.total"
                  class="bar-list"
                >
                  <div
                    v-for="item in classBreakdown"
                    :key="item.label"
                    class="bar-row"
                  >
                    <div class="bar-label">
                      <span>{{ item.label }}</span>
                      <strong>{{ item.value }}</strong>
                    </div>
                    <div class="bar-track">
                      <span
                        :style="{
                          width: percentage(item.value, statistics.classCounts.total),
                          backgroundColor: item.color
                        }"
                      />
                    </div>
                  </div>
                </div>
                <el-empty
                  v-else
                  description="Không có lớp trong bộ lọc"
                  :image-size="72"
                />
              </section>

              <section class="app-card chart-card">
                <h2>Tiến độ thực hiện</h2>
                <p>{{ statistics.assignmentCounts.total }} assignment còn hiệu lực</p>

                <div
                  v-if="statistics.assignmentCounts.total"
                  class="bar-list"
                >
                  <div
                    v-for="item in progressBreakdown"
                    :key="item.label"
                    class="bar-row"
                  >
                    <div class="bar-label">
                      <span>{{ item.label }}</span>
                      <strong>{{ item.value }}</strong>
                    </div>
                    <div class="bar-track">
                      <span
                        :style="{
                          width: percentage(item.value, statistics.assignmentCounts.total),
                          backgroundColor: item.color
                        }"
                      />
                    </div>
                  </div>
                </div>
                <el-empty
                  v-else
                  description="Chưa có assignment hiệu lực"
                  :image-size="72"
                />
              </section>
            </div>
          </template>
        </template>
      </section>
    </template>
  </div>
</template>

<style scoped>
.dashboard-page {
  width: 100%;
  min-width: 0;
}

/* STUDENT HERO */
.student-hero {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: space-between;
  min-height: 300px;
  overflow: hidden;
  padding: 42px 48px;
  border-radius: 20px;
  color: #fff;
  background: linear-gradient(115deg, #172b55 0%, #294d91 55%, #426fe0 100%);
  box-shadow: 0 14px 36px rgba(35, 67, 130, 0.16);
}

.hero-content {
  position: relative;
  z-index: 2;
  max-width: 650px;
}

.hero-eyebrow {
  display: flex;
  align-items: center;
  gap: 9px;
  color: #c9d9ff;
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 1.1px;
}

.hero-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #71e0c2;
  box-shadow: 0 0 12px rgba(113, 224, 194, .7);
}

.student-hero h1 {
  margin: 26px 0 14px;
  color: #fff;
  font-size: clamp(26px, 3vw, 38px);
  line-height: 1.3;
  font-weight: 800;
  letter-spacing: -.7px;
}

.student-hero h1 span {
  color: #b9d0ff;
}

.hero-description {
  max-width: 590px;
  margin: 0;
  color: #e0e9ff;
  font-size: 15px;
  line-height: 1.85;
}

.hero-note {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  margin-top: 27px;
  padding: 11px 16px;
  border: 1px solid rgba(255,255,255,.22);
  border-radius: 9px;
  color: #fff;
  background: rgba(255,255,255,.10);
  font-size: 12px;
}

.hero-note-icon {
  color: #8cf0d4;
  font-size: 18px;
}

.hero-visual {
  position: relative;
  flex: 0 0 280px;
  width: 280px;
  height: 230px;
  display: grid;
  place-items: center;
}

.visual-orbit {
  position: absolute;
  border: 1px solid rgba(255,255,255,.18);
  border-radius: 50%;
}

.orbit-one {
  width: 220px;
  height: 220px;
}

.orbit-two {
  width: 170px;
  height: 170px;
}

.visual-circle {
  width: 128px;
  height: 128px;
  display: grid;
  place-items: center;
  border-radius: 35px;
  transform: rotate(-8deg);
  background: linear-gradient(145deg, #a8c5ff, #e5edff);
  box-shadow: 0 20px 45px rgba(0,0,0,.2);
}

.visual-document {
  position: relative;
  width: 70px;
  height: 86px;
  padding: 16px 10px;
  border-radius: 8px;
  transform: rotate(8deg);
  background: #fff;
  box-shadow: 0 8px 20px rgba(20,40,80,.12);
}

.document-top {
  width: 30px;
  height: 5px;
  margin-bottom: 11px;
  border-radius: 5px;
  background: #4775df;
}

.document-line {
  width: 100%;
  height: 4px;
  margin-bottom: 7px;
  border-radius: 5px;
  background: #dce6f8;
}

.document-line.short {
  width: 65%;
}

.document-check {
  position: absolute;
  right: -12px;
  bottom: -9px;
  width: 28px;
  height: 28px;
  display: grid;
  place-items: center;
  border: 3px solid #fff;
  border-radius: 50%;
  color: #fff;
  background: #42b99a;
  font-weight: 800;
}

.visual-bubble {
  position: absolute;
  display: grid;
  place-items: center;
  border: 1px solid rgba(255,255,255,.3);
  border-radius: 13px;
  color: white;
  background: rgba(255,255,255,.16);
  backdrop-filter: blur(8px);
}

.bubble-one {
  top: 22px;
  right: 35px;
  width: 42px;
  height: 42px;
  color: #ffe49c;
  font-size: 21px;
}

.bubble-two {
  bottom: 38px;
  left: 13px;
  width: 37px;
  height: 37px;
  color: #9af1d6;
}

.visual-caption {
  position: absolute;
  bottom: 0;
  color: #c8d8fa;
  font-size: 9px;
  font-weight: 700;
  letter-spacing: 2px;
}

/* SECTION */
.welcome-section {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 16px;
  margin: 34px 0 19px;
}

.section-eyebrow {
  margin-bottom: 8px;
  color: #5276c5;
  font-size: 10px;
  font-weight: 800;
  letter-spacing: 1.6px;
}

.welcome-section h2 {
  margin: 0;
  color: var(--app-text);
  font-size: 22px;
  font-weight: 750;
}

.welcome-section p {
  margin: 7px 0 0;
  color: var(--app-text-muted);
  font-size: 13px;
}

.workspace-badge {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 9px 13px;
  border: 1px solid #dce7fb;
  border-radius: 9px;
  color: #4265ad;
  background: #f1f5ff;
  font-size: 12px;
  font-weight: 650;
  white-space: nowrap;
}

.workspace-badge span {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: #4bb994;
}

/* FEATURE CARDS */
.feature-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 17px;
}

.feature-card {
  position: relative;
  min-width: 0;
  padding: 23px;
  overflow: hidden;
  border: 1px solid var(--app-border);
  border-radius: 15px;
  background: #fff;
  box-shadow: var(--app-shadow);
  transition: transform .2s ease, box-shadow .2s ease;
}

.feature-card:hover {
  transform: translateY(-4px);
  box-shadow: 0 12px 28px rgba(23,32,51,.09);
}

.feature-top {
  display: flex;
  align-items: center;
  justify-content: space-between;
}

.feature-number {
  color: #9ba8bc;
  font-size: 12px;
  font-weight: 750;
  letter-spacing: 1px;
}

.feature-symbol {
  width: 45px;
  height: 45px;
  display: grid;
  place-items: center;
  border-radius: 13px;
  font-size: 24px;
  font-weight: 700;
}

.feature-card[data-tone="blue"] .feature-symbol {
  color: #356ae6;
  background: #edf3ff;
}

.feature-card[data-tone="purple"] .feature-symbol {
  color: #7955d9;
  background: #f2edff;
}

.feature-card[data-tone="orange"] .feature-symbol {
  color: #d58a3b;
  background: #fff4e7;
}

.feature-label {
  margin-top: 21px;
  color: #8293ad;
  font-size: 10px;
  font-weight: 800;
  letter-spacing: 1px;
}

.feature-card h3 {
  margin: 8px 0 10px;
  color: var(--app-text);
  font-size: 18px;
  font-weight: 750;
}

.feature-card p {
  min-height: 66px;
  margin: 0;
  color: var(--app-text-muted);
  font-size: 13px;
  line-height: 1.75;
}

.feature-bottom {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 8px;
  margin-top: 21px;
  padding-top: 15px;
  border-top: 1px solid var(--app-border);
  color: #8290a6;
  font-size: 11px;
}

.feature-arrow {
  color: var(--app-primary-hover);
  font-size: 19px;
}

/* GUIDE */
.student-guide {
  display: flex;
  align-items: flex-start;
  gap: 15px;
  margin-top: 22px;
  padding: 20px 23px;
  border: 1px solid #dce7fb;
  border-radius: 13px;
  background: linear-gradient(110deg, #f0f5ff, #f9fbff);
}

.guide-icon {
  flex: 0 0 30px;
  width: 30px;
  height: 30px;
  display: grid;
  place-items: center;
  border-radius: 50%;
  color: white;
  background: #5279d5;
  font-weight: 800;
}

.student-guide h3 {
  margin: 1px 0 6px;
  color: #263d68;
  font-size: 14px;
}

.student-guide p {
  margin: 0;
  color: #687b9b;
  font-size: 12px;
  line-height: 1.8;
}

.dashboard-footer {
  display: flex;
  justify-content: space-between;
  gap: 12px;
  margin-top: 27px;
  padding: 16px 2px;
  border-top: 1px solid var(--app-border);
  color: #9aa5b5;
  font-size: 11px;
}

.dashboard-footer span:first-child {
  color: #526da5;
  font-weight: 800;
  letter-spacing: 1px;
}

/* ADMIN / LECTURER */
.dashboard-header {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 20px;
}

.class-filter {
  width: min(360px, 100%);
}

.dashboard-content {
  min-height: 300px;
}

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
  border: 1px solid var(--app-border);
  border-radius: 14px;
  background: white;
  box-shadow: var(--app-shadow);
}

.stat-card::before {
  content: '';
  position: absolute;
  inset: 0 auto 0 0;
  width: 5px;
  background: var(--tone, var(--app-primary));
}

.stat-card[data-tone="accent"] { --tone: #6F96ED; }
.stat-card[data-tone="warning"] { --tone: #D18B3B; }
.stat-card[data-tone="secondary"] { --tone: #9AB5F3; }
.stat-card[data-tone="success"] { --tone: #4F9A72; }

.stat-card span {
  display: block;
  color: var(--app-text-muted);
  font-size: 13px;
  line-height: 1.4;
}

.stat-card strong {
  display: block;
  margin-top: 10px;
  color: var(--app-text);
  font-size: 30px;
}

.chart-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 18px;
}

.chart-card h2 {
  margin: 0;
  color: var(--app-text);
  font-size: 18px;
}

.chart-card p {
  margin: 5px 0 0;
  color: var(--app-text-muted);
  font-size: 13px;
}

.bar-list {
  display: grid;
  gap: 18px;
  margin-top: 24px;
}

.bar-label {
  display: flex;
  justify-content: space-between;
  margin-bottom: 7px;
  color: var(--app-text);
  font-size: 14px;
}

.bar-track {
  height: 10px;
  overflow: hidden;
  border-radius: 999px;
  background: #edf1f7;
}

.bar-track span {
  display: block;
  height: 100%;
  border-radius: inherit;
  transition: width .25s ease;
}

.is-loading {
  opacity: .55;
  pointer-events: none;
}

.refresh-error {
  margin-bottom: 16px;
}

@media (max-width: 1200px) {
  .stat-grid {
    grid-template-columns: repeat(3, minmax(150px, 1fr));
  }

  .hero-visual {
    flex-basis: 220px;
    transform: scale(.85);
  }
}

@media (max-width: 900px) {
  .student-hero {
    padding: 32px;
  }

  .hero-visual {
    flex-basis: 170px;
    transform: scale(.75);
  }

  .feature-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 760px) {
  .student-hero {
    min-height: auto;
    padding: 28px 23px;
  }

  .hero-visual {
    display: none;
  }

  .hero-eyebrow {
    font-size: 9px;
    line-height: 1.6;
  }

  .student-hero h1 {
    font-size: 27px;
  }

  .hero-description {
    font-size: 13px;
  }

  .hero-note {
    font-size: 10px;
    line-height: 1.6;
  }

  .welcome-section {
    align-items: flex-start;
    flex-direction: column;
  }

  .welcome-section h2 {
    font-size: 19px;
  }

  .feature-grid,
  .stat-grid,
  .chart-grid {
    grid-template-columns: 1fr;
  }

  .feature-card p {
    min-height: auto;
  }

  .student-guide {
    padding: 16px;
  }

  .dashboard-header {
    align-items: stretch;
    flex-direction: column;
  }

  .class-filter {
    width: 100%;
  }

  .dashboard-footer {
    flex-direction: column;
  }
}
</style>
