<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { ProgressStatus, RequestClosedReason, RequestStatus, RequestType, StudentRequestTrackingDto, TopicDifficulty } from '@/api/types'
import {
  CLOSED_REASON_LABELS, DIFFICULTY_LABELS, formatDateTime, PROGRESS_LABELS, PROGRESS_TAG,
  REQUEST_STATUS_LABELS, REQUEST_STATUS_TAG, REQUEST_TYPE_LABELS,
} from '@/utils/labels'
import { legacyProposalValue, studentRequestTitle } from '@/utils/studentRequestTracking'
import { hasReservationRelease, reservationReleaseLabel } from '@/utils/reservationRelease'
import { formatReservationDeadline } from '@/utils/reservationDeadline'

const props = defineProps<{ classId: string; requestId: string }>()
const classKey = computed(() => Number(props.classId))
const requestKey = computed(() => Number(props.requestId))
const detail = ref<StudentRequestTrackingDto | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const unavailable = ref(false)
let sequence = 0

async function load() {
  const current = ++sequence
  detail.value = null
  loading.value = true
  loadError.value = null
  unavailable.value = false
  try {
    const result = await studentApi.getRequest(classKey.value, requestKey.value)
    if (current === sequence) detail.value = result
  } catch (reason) {
    if (current !== sequence) return
    const error = toApiError(reason)
    unavailable.value = error.status === 404
    loadError.value = error.status === 404
      ? 'Yêu cầu không tồn tại, không thuộc về bạn hoặc quyền truy cập lớp đã thay đổi.'
      : error.message
  } finally {
    if (current === sequence) loading.value = false
  }
}

watch([classKey, requestKey], () => void load(), { immediate: true })
</script>

<template>
  <div>
    <div class="page-header">
      <div><h1>Chi tiết yêu cầu</h1><p v-if="detail">{{ studentRequestTitle(detail) }}</p></div>
      <RouterLink :to="{ name: 'student-requests', params: { classId: classKey } }">← Yêu cầu của tôi</RouterLink>
    </div>
    <section class="app-card" v-loading="loading">
      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError">
        <el-button v-if="!unavailable" size="small" @click="load">Thử lại</el-button>
        <template v-else><RouterLink :to="{ name: 'student-requests', params: { classId: classKey } }">Quay lại danh sách yêu cầu</RouterLink><span class="sep">·</span><RouterLink :to="{ name: 'student-classes' }">Danh sách lớp</RouterLink></template>
      </el-alert>

      <template v-else-if="detail">
        <div class="title-row">
          <div><h2>{{ studentRequestTitle(detail) }}</h2><p class="text-muted">{{ detail.lecturerGroupName }}</p></div>
          <el-tag :type="REQUEST_STATUS_TAG[detail.status as RequestStatus]">{{ REQUEST_STATUS_LABELS[detail.status as RequestStatus] }}</el-tag>
        </div>
        <el-descriptions :column="2" border class="desc">
          <el-descriptions-item label="Loại yêu cầu">{{ REQUEST_TYPE_LABELS[detail.type as RequestType] }}</el-descriptions-item>
          <el-descriptions-item label="Ngày gửi">{{ formatDateTime(detail.createdAt) }}</el-descriptions-item>
          <el-descriptions-item label="Nhóm giảng viên">{{ detail.lecturerGroupName }}</el-descriptions-item>
          <el-descriptions-item label="Ngày xử lý">{{ formatDateTime(detail.closedAt) }}</el-descriptions-item>
          <el-descriptions-item label="Ghi chú của bạn" :span="2">{{ detail.studentNote ?? 'Không có' }}</el-descriptions-item>
        </el-descriptions>

        <section v-if="detail.reviewNote || detail.closedReason" class="subsection">
          <h3>Phản hồi dành cho sinh viên</h3>
          <el-alert :type="detail.status === 'REJECTED' ? 'warning' : 'info'" :closable="false" show-icon>
            <template #title>{{ detail.reviewNote ?? 'Yêu cầu đã được hệ thống xử lý.' }}</template>
            <p v-if="detail.closedReason">Lý do: {{ CLOSED_REASON_LABELS[detail.closedReason as RequestClosedReason] }}</p>
          </el-alert>
        </section>

        <section v-if="detail.type === 'PROPOSAL'" class="subsection">
          <h3>Đề xuất ban đầu</h3>
          <el-descriptions :column="2" border class="desc">
            <el-descriptions-item label="Tên đề xuất" :span="2">{{ legacyProposalValue(detail.proposedTitle) }}</el-descriptions-item>
            <el-descriptions-item label="Mô tả" :span="2"><span class="pre">{{ legacyProposalValue(detail.proposedDescription) }}</span></el-descriptions-item>
            <el-descriptions-item label="Mục tiêu" :span="2"><span class="pre">{{ legacyProposalValue(detail.proposedObjective) }}</span></el-descriptions-item>
            <el-descriptions-item label="Công nghệ">{{ legacyProposalValue(detail.proposedTechnologies) }}</el-descriptions-item>
            <el-descriptions-item label="Lĩnh vực">{{ legacyProposalValue(detail.proposedField) }}</el-descriptions-item>
            <el-descriptions-item label="Độ khó">{{ detail.proposedDifficulty ? DIFFICULTY_LABELS[detail.proposedDifficulty as TopicDifficulty] : 'Chưa cập nhật' }}</el-descriptions-item>
          </el-descriptions>
        </section>

        <section v-if="detail.topicId" class="subsection">
          <h3>{{ detail.type === 'PROPOSAL' ? 'Chủ đề chính thức sau khi duyệt' : 'Chủ đề đăng ký' }}</h3>
          <el-descriptions :column="2" border class="desc">
            <el-descriptions-item label="Mã chủ đề">{{ detail.topicCode ?? 'Chưa cập nhật' }}</el-descriptions-item>
            <el-descriptions-item label="Tên chủ đề">{{ detail.topicTitle ?? 'Chưa cập nhật' }}</el-descriptions-item>
          </el-descriptions>
        </section>

        <section v-if="detail.status === 'APPROVED'" class="subsection">
          <h3>Nhóm sinh viên và tiến độ</h3>
          <el-alert v-if="hasReservationRelease(detail.assignmentReleasedAt)" type="info" show-icon :closable="false" class="mb">
            <template #title>{{ reservationReleaseLabel(detail.assignmentReleaseType) }}</template>
            <p>Thời điểm: {{ formatDateTime(detail.assignmentReleasedAt!) }}</p>
            <p v-if="detail.assignmentReleaseReason" class="release-reason">Lý do: {{ detail.assignmentReleaseReason }}</p>
          </el-alert>
          <el-alert v-else-if="detail.isAssignmentActive && detail.isReservationExpired" type="error" show-icon :closable="false" class="mb"
            title="Đã hết hạn, đang chờ giải phóng" />
          <el-alert v-if="detail.isAwaitingMembers" type="warning" show-icon :closable="false" class="mb"
            :title="`Đang bổ sung thành viên${detail.activeMemberCount == null ? '' : ` · ${detail.activeMemberCount} thành viên hiệu lực`}`" />
          <el-descriptions :column="2" border class="desc">
            <el-descriptions-item label="Nhóm sinh viên">{{ detail.studentGroupName ?? 'Chưa có nhóm' }}</el-descriptions-item>
            <el-descriptions-item label="Thành viên hiệu lực">{{ detail.activeMemberCount ?? 'Chưa xác định' }}</el-descriptions-item>
            <el-descriptions-item label="Tiến độ">
              <el-tag v-if="detail.progressStatus" :type="PROGRESS_TAG[detail.progressStatus as ProgressStatus]">{{ PROGRESS_LABELS[detail.progressStatus as ProgressStatus] }}</el-tag>
              <span v-else>Chưa có assignment hiệu lực</span>
            </el-descriptions-item>
            <el-descriptions-item label="Ngày giao">{{ formatDateTime(detail.assignedAt) }}</el-descriptions-item>
            <el-descriptions-item label="Hạn giữ chỗ">{{ formatReservationDeadline(detail.reservationExpiresAt) }}</el-descriptions-item>
          </el-descriptions>
        </section>
      </template>
    </section>
  </div>
</template>

<style scoped>
.title-row { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; margin-bottom: 18px; }
.title-row h2, .title-row p { margin: 0 0 6px; }
.subsection { margin-top: 24px; }
.subsection h3 { margin: 0 0 12px; }
.desc :deep(.el-descriptions__label) { width: 180px; }
.pre { white-space: pre-wrap; }
.mb { margin-bottom: 12px; }
.release-reason { white-space: pre-wrap; margin-bottom: 0; }
.sep { margin: 0 8px; }
@media (max-width: 767px) { .title-row { flex-direction: column; } .desc :deep(.el-descriptions__label) { width: 120px; } }
</style>
