
<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { Search } from '@element-plus/icons-vue'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { ApprovalPolicy, ClassStatus, StudentClassDto } from '@/api/types'
import {
  APPROVAL_POLICY_LABELS,
  CLASS_STATUS_LABELS,
  CLASS_STATUS_TAG,
  formatDateTime,
} from '@/utils/labels'
import { facultyLabel } from '@/utils/faculties'
import EmptyState from '@/components/EmptyState.vue'
import { useStudentLecturerGroups } from '@/composables/useStudentLecturerGroups'

const props = defineProps<{ id: string }>()
const classId = computed(() => Number(props.id))
const router = useRouter()

const cls = ref<StudentClassDto | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const accessRevoked = ref(false)
let sequence = 0

const groups = reactive(useStudentLecturerGroups())

const groupCount = computed(() => groups.total)
const topicCount = computed(() =>
  groups.rows.reduce((sum, group) => sum + group.publishedTopicCount, 0),
)

async function load() {
  const request = ++sequence
  cls.value = null
  loading.value = true
  loadError.value = null
  accessRevoked.value = false

  try {
    const result = await studentApi.getClass(classId.value)
    if (request === sequence) {
      cls.value = result
      await groups.load(classId.value)
    }
  } catch (error) {
    if (request !== sequence) return

    const apiError = toApiError(error)
    accessRevoked.value = apiError.status === 404
    loadError.value = apiError.status === 404
      ? 'Không tìm thấy lớp hoặc quyền truy cập của bạn đã bị thu hồi.'
      : apiError.message
  } finally {
    if (request === sequence) loading.value = false
  }
}

watch(classId, () => {
  groups.clear()
  groups.query.page = 1
  groups.query.keyword = ''
  void load()
}, { immediate: true })

function openGroup(groupId: number) {
  void router.push({
    name: 'student-group-topics',
    params: { classId: classId.value, groupId },
  })
}

function roleLabel(role: string) {
  return role === 'LEADER' ? 'Trưởng nhóm' : 'Giảng viên hỗ trợ'
}
</script>

<template>
  <div class="detail-page">
    <!-- Header -->
    <header class="page-intro">
      <div>
        <div class="eyebrow">
          <span class="eyebrow-dot"></span>
          KHÔNG GIAN HỌC TẬP
        </div>
        <h1>Chi tiết lớp chuyên đề</h1>
        <p>Thông tin lớp học, đội ngũ giảng viên và các chủ đề chuyên môn.</p>
      </div>

      <div class="header-actions">
        <el-button
          plain
          @click="router.push({ name: 'student-requests', params: { classId } })"
        >
          Yêu cầu của tôi
        </el-button>
        <el-button
          plain
          @click="router.push({ name: 'student-my-group', params: { classId } })"
        >
          Nhóm của tôi
        </el-button>
        <el-button
          @click="router.push({ name: 'student-classes' })"
        >
          ← Danh sách lớp
        </el-button>
      </div>
    </header>

    <!-- Loading / Error / Class -->
    <section class="app-card overview-card" v-loading="loading">
      <el-alert
        v-if="loadError"
        type="error"
        show-icon
        :closable="false"
        :title="loadError"
      >
        <el-button v-if="!accessRevoked" size="small" @click="load">
          Thử lại
        </el-button>
        <el-button v-else size="small" @click="router.push({ name: 'student-classes' })">
          Về danh sách lớp
        </el-button>
      </el-alert>

      <template v-else-if="cls">
        <div class="class-heading">
          <div class="class-heading-main">
            <div class="class-icon">
              <el-icon><Search /></el-icon>
            </div>
            <div>
              <div class="class-code">{{ cls.code }}</div>
              <h2>{{ cls.name }}</h2>
              <p>Học kỳ {{ cls.semester }} · Năm học {{ cls.academicYear }}</p>
            </div>
          </div>

          <el-tag
            :type="CLASS_STATUS_TAG[cls.status as ClassStatus]"
            effect="light"
            round
            size="large"
          >
            {{ CLASS_STATUS_LABELS[cls.status as ClassStatus] }}
          </el-tag>
        </div>

        <div class="stat-grid">
          <div class="stat-item">
            <div class="stat-icon blue">
              <el-icon><Search /></el-icon>
            </div>
            <div>
              <strong>{{ groupCount }}</strong>
              <span>Nhóm giảng viên</span>
            </div>
          </div>

          <div class="stat-item">
            <div class="stat-icon purple">
              <el-icon><Search /></el-icon>
            </div>
            <div>
              <strong>{{ topicCount }}</strong>
              <span>Chủ đề đã công bố</span>
            </div>
          </div>

          <div class="stat-item">
            <div class="stat-icon green">
              <el-icon><Search /></el-icon>
            </div>
            <div>
              <strong>{{ cls.minGroupSize }}–{{ cls.maxGroupSize }}</strong>
              <span>Sinh viên mỗi nhóm</span>
            </div>
          </div>

          <div class="stat-item">
            <div class="stat-icon orange">
              <el-icon><Search /></el-icon>
            </div>
            <div>
              <strong class="date-stat">{{ formatDateTime(cls.registrationEnd) }}</strong>
              <span>Hạn đăng ký</span>
            </div>
          </div>
        </div>

        <!-- Class information -->
        <div class="info-section">
          <div class="section-title">
            <div>
              <h3>Thông tin chung</h3>
              <p>Các thông tin và quy định của lớp chuyên đề.</p>
            </div>
          </div>

          <el-descriptions :column="2" border class="desc">
            <el-descriptions-item label="Khoa">
              {{ facultyLabel(cls) }}
            </el-descriptions-item>

            <el-descriptions-item label="Giảng viên phụ trách chính">
              {{ cls.mainLecturerName ?? 'Chưa phân công' }}
            </el-descriptions-item>

            <el-descriptions-item label="Bắt đầu đăng ký">
              {{ formatDateTime(cls.registrationStart) }}
            </el-descriptions-item>

            <el-descriptions-item label="Hạn đăng ký">
              {{ formatDateTime(cls.registrationEnd) }}
            </el-descriptions-item>

            <el-descriptions-item label="Đề xuất chủ đề">
              <el-tag :type="cls.allowProposal ? 'success' : 'info'" size="small">
                {{ cls.allowProposal ? 'Được phép' : 'Không cho phép' }}
              </el-tag>
            </el-descriptions-item>

            <el-descriptions-item label="Quyền duyệt">
              {{ APPROVAL_POLICY_LABELS[cls.approvalPolicy as ApprovalPolicy] }}
            </el-descriptions-item>

            <el-descriptions-item v-if="cls.description" label="Mô tả" :span="2">
              {{ cls.description }}
            </el-descriptions-item>
          </el-descriptions>
        </div>
      </template>
    </section>

    <!-- Lecturer groups -->
    <section v-if="cls" class="app-card groups-card">
      <div class="groups-heading">
        <div>
          <div class="eyebrow">
            <span class="eyebrow-dot"></span>
            ĐỘI NGŨ CHUYÊN MÔN
          </div>
          <h2>Nhóm giảng viên</h2>
          <p>
            Khám phá các nhóm chuyên môn, giảng viên phụ trách
            và những chủ đề đã được công bố.
          </p>
        </div>

        <div class="group-total">
          <strong>{{ groups.total }}</strong>
          <span>Nhóm</span>
        </div>
      </div>

      <!-- Search -->
      <div class="toolbar">
        <el-input
          v-model="groups.query.keyword"
          clearable
          :prefix-icon="Search"
          placeholder="Tìm kiếm theo tên nhóm giảng viên..."
          @keyup.enter="groups.search(classId)"
          @clear="groups.search(classId)"
        />
        <el-button type="primary" @click="groups.search(classId)">
          <el-icon><Search /></el-icon>
          Tìm kiếm
        </el-button>
      </div>

      <el-alert
        v-if="groups.loadError"
        type="error"
        show-icon
        :closable="false"
        :title="groups.loadError"
        class="mb"
      >
        <el-button
          v-if="!groups.unavailable"
          size="small"
          @click="groups.load(classId)"
        >
          Thử lại
        </el-button>
        <el-button
          v-else
          size="small"
          @click="router.push({ name: 'student-classes' })"
        >
          Về danh sách lớp
        </el-button>
      </el-alert>

      <!-- Group cards -->
      <div v-loading="groups.loading" class="group-grid">
        <template v-if="groups.rows.length">
          <article
            v-for="(group, index) in groups.rows"
            :key="group.id"
            class="group-card"
            @click="openGroup(group.id)"
          >
            <div class="group-card-header">
              <div class="group-number">
                NHÓM {{ String((groups.query.page - 1) * groups.query.pageSize + index + 1).padStart(2, '0') }}
              </div>
              <el-tag type="success" effect="light" size="small">
                Đang hoạt động
              </el-tag>
            </div>

            <h3>{{ group.name }}</h3>
            <p class="group-description">
              {{ group.description || 'Nhóm chưa cập nhật mô tả.' }}
            </p>

            <div class="group-divider"></div>

            <div class="member-heading">
              <span>ĐỘI NGŨ GIẢNG VIÊN</span>
              <span>{{ group.lecturers.length }} thành viên</span>
            </div>

            <div v-if="group.lecturers.length" class="lecturer-list">
              <div
                v-for="lecturer in group.lecturers"
                :key="lecturer.lecturerId"
                class="lecturer-item"
              >
                <div
                  class="lecturer-avatar"
                  :class="{ leader: lecturer.role === 'LEADER' }"
                >
                  {{ lecturer.fullName.charAt(0).toUpperCase() }}
                </div>

                <div class="lecturer-info">
                  <strong>{{ lecturer.fullName }}</strong>
                  <span>
                    {{ lecturer.role === 'LEADER' ? 'Người phụ trách nhóm' : 'Giảng viên hỗ trợ' }}
                  </span>
                </div>

                <el-tag
                  :type="lecturer.role === 'LEADER' ? 'warning' : 'info'"
                  effect="plain"
                  size="small"
                >
                  {{ roleLabel(lecturer.role) }}
                </el-tag>
              </div>
            </div>

            <div v-else class="no-lecturer">
              Chưa có giảng viên hiệu lực.
            </div>

            <div class="group-footer">
              <div class="topic-stat">
                <strong>{{ group.publishedTopicCount }}</strong>
                <span>Chủ đề đã công bố</span>
              </div>

              <el-button link type="primary" @click.stop="openGroup(group.id)">
                Xem chủ đề →
              </el-button>
            </div>
          </article>
        </template>

        <div v-else-if="!groups.loading" class="empty-groups">
          <EmptyState
            :title="
              groups.query.keyword
                ? 'Không tìm thấy nhóm phù hợp'
                : 'Lớp chưa có nhóm giảng viên đang hoạt động'
            "
            description="Danh sách nhóm giảng viên sẽ xuất hiện tại đây."
          />
        </div>
      </div>

      <!-- Pagination -->
      <div v-if="groups.total > 0" class="pagination-wrap">
        <el-pagination
          v-model:current-page="groups.query.page"
          v-model:page-size="groups.query.pageSize"
          background
          layout="total, sizes, prev, pager, next"
          :page-sizes="[10, 20, 50]"
          :total="groups.total"
          @current-change="groups.load(classId)"
          @size-change="groups.search(classId)"
        />
      </div>
    </section>
  </div>
</template>

<style scoped>
.detail-page {
  display: flex;
  flex-direction: column;
  gap: 20px;
  color: var(--app-text);
}

.page-intro {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 18px;
}

.eyebrow {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 9px;
  color: var(--app-primary);
  font-size: 10px;
  font-weight: 750;
  letter-spacing: 1.2px;
}

.eyebrow-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: var(--app-primary);
}

.page-intro h1 {
  margin: 0 0 7px;
  font-size: 27px;
  font-weight: 750;
  letter-spacing: -0.6px;
}

.page-intro p,
.groups-heading p {
  margin: 0;
  color: var(--app-text-muted);
  font-size: 13px;
  line-height: 1.6;
}

.header-actions {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}

.header-actions :deep(.el-button) {
  border-radius: 9px;
}

.overview-card,
.groups-card {
  padding: 22px;
}

.class-heading {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 16px;
  margin-bottom: 24px;
}

.class-heading-main {
  display: flex;
  align-items: center;
  gap: 15px;
  min-width: 0;
}

.class-icon {
  width: 54px;
  height: 54px;
  flex-shrink: 0;
  display: grid;
  place-items: center;
  border-radius: 14px;
  background: var(--app-primary-light, #eef3ff);
  color: var(--app-primary);
  font-size: 23px;
}

.class-code {
  margin-bottom: 5px;
  color: var(--app-primary);
  font-size: 11px;
  font-weight: 700;
  letter-spacing: .5px;
}

.class-heading h2 {
  margin: 0 0 5px;
  font-size: 21px;
  line-height: 1.4;
}

.class-heading p {
  margin: 0;
  color: var(--app-text-muted);
  font-size: 12px;
}

.stat-grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  border: 1px solid var(--app-border);
  border-radius: 13px;
  overflow: hidden;
  margin-bottom: 25px;
}

.stat-item {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
  padding: 17px 14px;
}

.stat-item + .stat-item {
  border-left: 1px solid var(--app-border);
}

.stat-icon {
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  display: grid;
  place-items: center;
  border-radius: 10px;
  font-size: 17px;
}

.stat-icon.blue { background: #eaf1ff; color: #4775cc; }
.stat-icon.purple { background: #f0ebff; color: #8561ca; }
.stat-icon.green { background: #e8f6ed; color: #33975d; }
.stat-icon.orange { background: #fff2e5; color: #ce8741; }

.stat-item strong {
  display: block;
  font-size: 19px;
  line-height: 1.3;
  overflow-wrap: anywhere;
}

.stat-item span {
  display: block;
  margin-top: 4px;
  color: var(--app-text-muted);
  font-size: 11px;
}

.stat-item .date-stat {
  font-size: 12px;
}

.info-section {
  border-top: 1px solid var(--app-border);
  padding-top: 21px;
}

.section-title {
  margin-bottom: 15px;
}

.section-title h3 {
  margin: 0 0 5px;
  font-size: 16px;
}

.section-title p {
  margin: 0;
  color: var(--app-text-muted);
  font-size: 12px;
}

.desc {
  width: 100%;
}

.desc :deep(.el-descriptions__label) {
  width: 185px;
}

.groups-heading {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 16px;
  margin-bottom: 20px;
}

.groups-heading h2 {
  margin: 0 0 7px;
  font-size: 21px;
}

.group-total {
  min-width: 75px;
  text-align: center;
  padding: 10px 15px;
  border-radius: 12px;
  background: var(--app-primary-light, #eef3ff);
  color: var(--app-primary);
}

.group-total strong {
  display: block;
  font-size: 23px;
}

.group-total span {
  font-size: 11px;
}

.toolbar {
  display: flex;
  gap: 10px;
  max-width: 570px;
  margin-bottom: 20px;
}

.toolbar :deep(.el-input__wrapper) {
  min-height: 40px;
  border-radius: 9px;
}

.toolbar :deep(.el-button) {
  border-radius: 9px;
}

.mb {
  margin-bottom: 16px;
}

.group-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 16px;
  min-height: 80px;
}

.group-card {
  min-width: 0;
  padding: 19px;
  border: 1px solid var(--app-border);
  border-radius: 14px;
  background: var(--app-surface);
  cursor: pointer;
  transition: border-color .2s, box-shadow .2s, transform .2s;
}

.group-card:hover {
  border-color: var(--app-primary);
  box-shadow: var(--app-shadow);
  transform: translateY(-2px);
}

.group-card-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 10px;
  margin-bottom: 13px;
}

.group-number {
  color: var(--app-primary);
  font-size: 10px;
  font-weight: 750;
  letter-spacing: 1px;
}

.group-card h3 {
  margin: 0 0 7px;
  font-size: 17px;
  line-height: 1.4;
}

.group-description {
  min-height: 38px;
  margin: 0;
  color: var(--app-text-muted);
  font-size: 12px;
  line-height: 1.6;
}

.group-divider {
  height: 1px;
  background: var(--app-border);
  margin: 15px 0;
}

.member-heading {
  display: flex;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 12px;
  color: var(--app-text-muted);
  font-size: 10px;
  font-weight: 700;
}

.lecturer-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.lecturer-item {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.lecturer-avatar {
  width: 37px;
  height: 37px;
  flex-shrink: 0;
  display: grid;
  place-items: center;
  border-radius: 50%;
  background: #edf1f6;
  color: #596a82;
  font-weight: 700;
  font-size: 14px;
}

.lecturer-avatar.leader {
  background: #fff2dc;
  color: #bd832a;
}

.lecturer-info {
  flex: 1;
  min-width: 0;
}

.lecturer-info strong {
  display: block;
  font-size: 12px;
  overflow-wrap: anywhere;
}

.lecturer-info span {
  display: block;
  margin-top: 3px;
  color: var(--app-text-muted);
  font-size: 10px;
}

.lecturer-item :deep(.el-tag) {
  flex-shrink: 0;
}

.no-lecturer {
  padding: 14px;
  color: var(--app-text-muted);
  background: var(--app-bg, #f7f8fa);
  border-radius: 9px;
  font-size: 12px;
}

.group-footer {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 10px;
  border-top: 1px solid var(--app-border);
  margin-top: 17px;
  padding-top: 14px;
}

.topic-stat strong {
  display: block;
  font-size: 19px;
  color: var(--app-primary);
}

.topic-stat span {
  display: block;
  margin-top: 3px;
  color: var(--app-text-muted);
  font-size: 10px;
}

.empty-groups {
  grid-column: 1 / -1;
  padding: 25px 0;
}

.pagination-wrap {
  display: flex;
  justify-content: flex-end;
  margin-top: 22px;
}

@media (max-width: 1050px) {
  .stat-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .stat-item:nth-child(3) {
    border-left: none;
    border-top: 1px solid var(--app-border);
  }

  .stat-item:nth-child(4) {
    border-top: 1px solid var(--app-border);
  }
}

@media (max-width: 767px) {
  .page-intro {
    align-items: flex-start;
    flex-direction: column;
  }

  .header-actions {
    width: 100%;
  }

  .header-actions :deep(.el-button) {
    flex: 1;
    margin-left: 0;
  }

  .overview-card,
  .groups-card {
    padding: 15px;
  }

  .class-heading {
    flex-direction: column;
  }

  .class-heading h2 {
    font-size: 17px;
  }

  .stat-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .stat-item {
    padding: 13px 9px;
    gap: 8px;
  }

  .stat-item:nth-child(2) {
    border-left: 1px solid var(--app-border);
  }

  .stat-item:nth-child(3) {
    border-top: 1px solid var(--app-border);
  }

  .stat-icon {
    width: 32px;
    height: 32px;
  }

  .stat-item strong {
    font-size: 16px;
  }

  .desc :deep(.el-descriptions__label) {
    width: 115px;
  }

  .groups-heading {
    align-items: flex-start;
  }

  .groups-heading h2 {
    font-size: 19px;
  }

  .toolbar {
    flex-direction: column;
    max-width: none;
  }

  .toolbar :deep(.el-button) {
    width: 100%;
    margin-left: 0;
  }

  .group-grid {
    grid-template-columns: 1fr;
  }

  .pagination-wrap {
    justify-content: center;
    overflow-x: auto;
  }
}
</style>
