<script setup lang="ts">
import { reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { Search } from '@element-plus/icons-vue'
import { lecturerApi } from '@/api/lecturer'
import { toApiError } from '@/api/errors'
import type { LecturerClassDto, ProgressStatus, StudentGroupDetailDto, StudentGroupDto } from '@/api/types'
import { PROGRESS_LABELS, PROGRESS_TAG, formatDateTime } from '@/utils/labels'
import { notifyError } from '@/utils/notify'
import { reservationReleaseErrorMessage, reservationReleaseLabel, validateReservationReleaseReason } from '@/utils/reservationRelease'
import { formatReservationDeadline } from '@/utils/reservationDeadline'
import {
  canExtendReservation, extensionDeadlineToIso, extensionErrorMessage,
  maximumReservationDeadline, validateExtensionDeadline, validateExtensionReason,
} from '@/utils/reservationExtension'
import EmptyState from '@/components/EmptyState.vue'
import LecturerReportPanel from '@/components/LecturerReportPanel.vue'

const props = defineProps<{ cls: LecturerClassDto; version: number }>()
const emit = defineEmits<{ changed: [] }>()
const route = useRoute() ?? { query: {} }
const managementTab = ref(route.query.managementTab === 'report' ? 'report' : 'progress')

const rows = ref<StudentGroupDto[]>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const busy = ref(false)
const query = reactive({ page: 1, pageSize: 10, keyword: '', hasTopic: '' as '' | 'yes' | 'no', progress: '' as '' | ProgressStatus })
let seq = 0

async function load() {
  const my = ++seq
  loading.value = true
  loadError.value = null
  try {
    const res = await lecturerApi.listStudentGroups(props.cls.id, {
      page: query.page, pageSize: query.pageSize, keyword: query.keyword.trim() || undefined,
      hasTopic: query.hasTopic === '' ? undefined : query.hasTopic === 'yes', progress: query.progress || undefined,
    })
    if (my !== seq) return
    rows.value = res.items
    total.value = res.total
    const targetGroupId = Number(route.query.groupId)
    if (targetGroupId && res.items.some(item => item.id === targetGroupId)) void openDetail(targetGroupId)
  } catch (e) {
    if (my === seq) loadError.value = toApiError(e).message
  } finally {
    if (my === seq) loading.value = false
  }
}
function search() {
  query.page = 1
  void load()
}
const asRow = (r: unknown) => r as StudentGroupDto

// ---------- Chi tiết + tiến độ ----------
const detail = ref<StudentGroupDetailDto | null>(null)
const detailLoading = ref(false)
const progress = reactive({ targetStatus: '' as '' | ProgressStatus, expectedCurrentStatus: null as ProgressStatus | null, content: '' })
const contentError = ref('')
let detailSeq = 0

watch(() => [props.cls.id, props.version] as const, ([classId], previous) => {
  if (!previous || classId !== previous[0]) {
    detailSeq++
    detail.value = null
  }
  void load()
}, { immediate: true })

async function openDetail(id: number, resetForm = true) {
  const request = ++detailSeq
  detailLoading.value = true
  try {
    const result = await lecturerApi.getStudentGroup(id)
    if (request !== detailSeq) return
    detail.value = result
    if (resetForm) {
      progress.targetStatus = ''
      progress.expectedCurrentStatus = result.group.topic?.progressStatus ?? null
      progress.content = ''
      contentError.value = ''
    }
  } catch (e) {
    if (request === detailSeq) {
      const err = toApiError(e)
      if (err.status === 403 || err.status === 404) detail.value = null
      notifyError(err)
    }
  } finally {
    if (request === detailSeq) detailLoading.value = false
  }
}

function transitionMessage(status: ProgressStatus): string {
  if (status === 'SUSPENDED') return 'Tạm dừng nhóm cho đến khi giảng viên tiếp tục lại?'
  if (status === 'IN_PROGRESS') return 'Tiếp tục quá trình thực hiện chủ đề của nhóm?'
  return 'Hoàn thành sẽ kết thúc luồng cập nhật tiến độ thông thường. Bạn có chắc muốn hoàn thành?'
}

async function addProgress() {
  const g = detail.value?.group
  if (!g || busy.value) return
  if (!progress.content.trim()) {
    contentError.value = 'Vui lòng nhập nội dung cập nhật.'
    return
  }
  if (progress.targetStatus) {
    try {
      await ElMessageBox.confirm(transitionMessage(progress.targetStatus), 'Xác nhận chuyển trạng thái', {
        type: progress.targetStatus === 'COMPLETED' ? 'warning' : 'info',
        confirmButtonText: progress.targetStatus === 'COMPLETED' ? 'Hoàn thành' : 'Xác nhận',
        cancelButtonText: 'Hủy',
      })
    } catch { return }
  }
  const groupId = g.id
  busy.value = true
  try {
    await lecturerApi.addProgress(groupId, {
      newStatus: progress.targetStatus || null,
      expectedCurrentStatus: progress.targetStatus ? progress.expectedCurrentStatus : undefined,
      content: progress.content.trim(),
    })
    ElMessage.success('Đã cập nhật tiến độ.')
    emit('changed')
    await openDetail(groupId)
  } catch (e) {
    const err = toApiError(e)
    if (err.status === 409 && err.code === 'CONCURRENCY_CONFLICT') {
      const preservedContent = progress.content
      progress.targetStatus = ''
      await openDetail(groupId, false)
      progress.content = preservedContent
      progress.expectedCurrentStatus = detail.value?.group.topic?.progressStatus ?? null
      ElMessage.warning('Trạng thái đã thay đổi bởi thao tác khác. Nội dung được giữ lại; vui lòng xem trạng thái mới và chọn lại thao tác.')
    } else if (err.code === 'INVALID_STATE' || err.status === 403 || err.status === 404) {
      notifyError(err)
      const preservedContent = progress.content
      await openDetail(groupId, false)
      progress.content = preservedContent
      progress.targetStatus = ''
      progress.expectedCurrentStatus = detail.value?.group.topic?.progressStatus ?? null
    } else notifyError(err)
  } finally {
    busy.value = false
  }
}

// ---------- Gỡ chủ đề ----------
const unassignOpen = ref(false)
const reason = ref('')
const reasonError = ref('')

function openUnassign() {
  reason.value = ''
  reasonError.value = ''
  unassignOpen.value = true
}

async function unassign() {
  const g = detail.value?.group
  if (!g || busy.value) return
  const validationError = validateReservationReleaseReason(reason.value)
  if (validationError) {
    reasonError.value = validationError
    return
  }
  busy.value = true
  try {
    await lecturerApi.unassign(g.id, reason.value.trim())
    unassignOpen.value = false
    ElMessage.success('Đã giải phóng chỗ đã giữ. Lịch sử assignment được giữ lại.')
    emit('changed')
    await load()
    try {
      detail.value = await lecturerApi.getStudentGroup(g.id)
    } catch (refreshError) {
      const refresh = toApiError(refreshError)
      detail.value = null
      if (refresh.status !== 404)
        ElMessage.warning('Đã giải phóng thành công nhưng chưa thể làm mới dữ liệu. Vui lòng tải lại danh sách nhóm.')
    }
  } catch (e) {
    const err = toApiError(e)
    if (err.status === 409 && err.code === 'INVALID_STATE') {
      ElMessage.warning(reservationReleaseErrorMessage(err.code, err.message))
      emit('changed')
      await load()
      try { detail.value = await lecturerApi.getStudentGroup(g.id) }
      catch (refreshError) { if (toApiError(refreshError).status === 404) detail.value = null }
    } else {
      notifyError(err)
      if (err.status === 404) { detail.value = null; await load() }
    }
  } finally {
    busy.value = false
  }
}

// Backend chưa có canExtendReservation riêng. Hợp đồng 5I5 hiện tương đương
// canUnassign + assignment có deadline; backend vẫn là nguồn xác nhận cuối cùng.
const extendOpen = ref(false)
const extendDeadline = ref<Date | null>(null)
const extendReason = ref('')
const extendDeadlineError = ref('')
const extendReasonError = ref('')
const extensionRefreshFailed = ref(false)

function openExtend() {
  const group = detail.value?.group
  if (!canExtendReservation(group)) return
  extendDeadline.value = null
  extendReason.value = ''
  extendDeadlineError.value = ''
  extendReasonError.value = ''
  extendOpen.value = true
}

async function reloadDetailAfterExtension(groupId: number): Promise<boolean> {
  try {
    detail.value = await lecturerApi.getStudentGroup(groupId)
    extensionRefreshFailed.value = false
    return true
  } catch {
    extensionRefreshFailed.value = true
    return false
  }
}

async function extendReservation() {
  const group = detail.value?.group
  const topic = group?.topic
  if (!group || !topic?.reservationExpiresAt || busy.value) return
  extendDeadlineError.value = validateExtensionDeadline(extendDeadline.value, topic.reservationExpiresAt, topic.assignedAt) ?? ''
  extendReasonError.value = validateExtensionReason(extendReason.value) ?? ''
  if (extendDeadlineError.value || extendReasonError.value || !extendDeadline.value) return

  busy.value = true
  try {
    await lecturerApi.extendReservation(group.id, {
      newExpiresAt: extensionDeadlineToIso(extendDeadline.value),
      reason: extendReason.value.trim(),
    })
    extendOpen.value = false
    ElMessage.success('Đã gia hạn thời hạn giữ chỗ.')
    emit('changed')
    await load()
    if (!await reloadDetailAfterExtension(group.id))
      ElMessage.warning('Đã lưu hạn mới nhưng chưa thể làm mới chi tiết nhóm. Vui lòng thử tải lại.')
  } catch (e) {
    const err = toApiError(e)
    extendDeadlineError.value = err.fieldError('newExpiresAt') ?? ''
    extendReasonError.value = err.fieldError('reason') ?? ''
    if (err.status === 409 && (err.code === 'RESERVATION_EXPIRED' || err.code === 'INVALID_STATE')) {
      ElMessage.warning(extensionErrorMessage(err.code, err.message))
      extendOpen.value = false
      emit('changed')
      await load()
      await reloadDetailAfterExtension(group.id)
    } else if (err.status !== 400) {
      notifyError(err)
      if (err.status === 404) { detail.value = null; await load() }
    } else if (!extendDeadlineError.value && !extendReasonError.value) {
      ElMessage.error(err.message)
    }
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div>
    <div class="toolbar">
      <el-input v-model="query.keyword" clearable :prefix-icon="Search" class="toolbar__search" placeholder="Tìm theo tên nhóm, tên hoặc mã sinh viên"
        @keyup.enter="search" @clear="search" />
      <el-select v-model="query.hasTopic" clearable placeholder="Chủ đề" class="toolbar__sel" @change="search">
        <el-option label="Đã có chủ đề" value="yes" />
        <el-option label="Chưa có chủ đề" value="no" />
      </el-select>
      <el-select v-model="query.progress" clearable placeholder="Tiến độ" class="toolbar__sel" @change="search">
        <el-option v-for="(label, key) in PROGRESS_LABELS" :key="key" :label="label" :value="key" />
      </el-select>
      <el-button @click="search">Tìm kiếm</el-button>
    </div>
    <p class="text-muted note">
      Đây là nhóm <strong>sinh viên</strong> thực hiện chủ đề.
      <template v-if="!cls.isMainLecturer">Bạn chỉ thấy nhóm đang thực hiện chủ đề của nhóm giảng viên mình thuộc về.</template>
    </p>

    <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
      <el-button size="small" @click="load">Thử lại</el-button>
    </el-alert>

    <div class="table-wrap">
      <el-table v-loading="loading" :data="rows" row-key="id" stripe>
        <template #empty>
          <EmptyState v-if="!loadError" :title="query.keyword || query.hasTopic || query.progress ? 'Không có nhóm phù hợp' : 'Chưa có nhóm sinh viên nào'" />
        </template>
        <el-table-column label="Nhóm sinh viên" min-width="200">
          <template #default="{ row }">
            <strong>{{ row.name }}</strong>
            <div class="text-muted sub">{{ row.members.map((m: { fullName: string }) => m.fullName).join(', ') }}</div>
          </template>
        </el-table-column>
        <el-table-column label="Chủ đề đang thực hiện" min-width="230">
          <template #default="{ row }">
            <template v-if="row.topic">{{ row.topic.topicTitle }}<div class="text-muted sub">Nhóm GV: {{ row.topic.lecturerGroupName }}</div></template>
            <span v-else class="text-muted">Chưa có chủ đề</span>
            <el-tag v-if="row.pendingRequestCount > 0" type="warning" size="small" class="ml">Có yêu cầu chờ duyệt</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="Tiến độ" width="150">
          <template #default="{ row }">
            <el-tag v-if="row.topic" :type="PROGRESS_TAG[row.topic.progressStatus as ProgressStatus]" effect="light">{{ PROGRESS_LABELS[row.topic.progressStatus as ProgressStatus] }}</el-tag>
            <span v-else class="text-muted">—</span>
          </template>
        </el-table-column>
        <el-table-column label="" width="100" fixed="right">
          <template #default="{ row }"><el-button link type="primary" @click="openDetail(asRow(row).id)">Chi tiết</el-button></template>
        </el-table-column>
      </el-table>
    </div>

    <el-pagination v-if="total > 0" v-model:current-page="query.page" v-model:page-size="query.pageSize" class="pager" background
      layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="total" @current-change="load" @size-change="search" />

    <el-dialog :model-value="!!detail" :title="detail ? `Nhóm ${detail.group.name}` : ''" width="760px" align-center @close="detail = null">
      <div v-loading="detailLoading">
        <template v-if="detail">
          <el-alert v-if="extensionRefreshFailed" type="warning" show-icon :closable="false" class="mb"
            title="Hạn mới đã được lưu nhưng chưa thể làm mới chi tiết nhóm.">
            <el-button size="small" @click="reloadDetailAfterExtension(detail.group.id)">Thử tải lại</el-button>
          </el-alert>
          <h4>Thành viên</h4>
          <div v-for="m in detail.group.members" :key="m.studentId">
            {{ m.fullName }} <span class="text-muted">({{ m.studentCode }})</span><el-tag v-if="m.isLeader" size="small" class="ml">Trưởng nhóm</el-tag>
          </div>

          <section class="management-card">
            <h3>Quản lý chuyên đề</h3>
          <el-tabs v-model="managementTab" class="management-tabs">
            <el-tab-pane label="Tiến độ thực hiện" name="progress">
          <h4>Chủ đề hiện tại</h4>
          <template v-if="detail.group.topic">
            <p class="topic">{{ detail.group.topic.topicTitle }}
              <el-tag :type="PROGRESS_TAG[detail.group.topic.progressStatus]" effect="light" class="ml">{{ PROGRESS_LABELS[detail.group.topic.progressStatus] }}</el-tag>
            </p>
            <p class="text-muted sub">Nhóm GV {{ detail.group.topic.lecturerGroupName }} · giao lúc {{ formatDateTime(detail.group.topic.assignedAt) }}</p>
            <p class="text-muted sub">Hạn giữ chỗ: {{ formatReservationDeadline(detail.group.topic.reservationExpiresAt) }}</p>

            <el-alert v-if="detail.group.topic.progressStatus === 'NOT_STARTED'" type="info" show-icon :closable="false" class="mb"
              title="Nhóm đang chờ Leader bắt đầu thực hiện." />
            <el-alert v-else-if="detail.group.topic.progressStatus === 'COMPLETED'" type="success" show-icon :closable="false" class="mb"
              title="Assignment đã hoàn thành. Lịch sử tiến độ hiện chỉ có thể xem." />
            <el-form v-if="detail.group.canAddProgressUpdate" label-position="top" class="progress-form" :disabled="busy" @submit.prevent="addProgress">
              <div class="row">
                <el-form-item label="Thao tác" class="grow">
                  <el-select v-model="progress.targetStatus" style="width: 100%">
                    <el-option label="Chỉ cập nhật nội dung" value="" />
                    <el-option v-for="status in detail.group.allowedProgressTransitions" :key="status"
                      :label="PROGRESS_LABELS[status]" :value="status" />
                  </el-select>
                </el-form-item>
              </div>
              <el-form-item label="Nội dung cập nhật" :error="contentError">
                <el-input v-model="progress.content" type="textarea" :rows="2" maxlength="4000" show-word-limit @input="contentError = ''" />
              </el-form-item>
              <el-button type="primary" :loading="busy" @click="addProgress">Cập nhật tiến độ</el-button>
            </el-form>
            <el-button v-if="canExtendReservation(detail.group)" type="primary" plain :disabled="busy" class="release-button" @click="openExtend">Gia hạn giữ chỗ</el-button>
            <el-button v-if="detail.group.canUnassign" type="danger" plain :disabled="busy" class="release-button" @click="openUnassign">Giải phóng chỗ đã giữ</el-button>
            <p v-else-if="detail.group.topic.progressStatus !== 'COMPLETED' && detail.group.topic.progressStatus !== 'NOT_STARTED'" class="text-muted sub">Bạn không có quyền ghi cập nhật tiến độ của nhóm này.</p>
          </template>
          <p v-else class="text-muted">Nhóm chưa có chủ đề đang thực hiện.</p>

          <h4>Lịch sử cập nhật tiến độ</h4>
          <p v-if="detail.progress.length === 0" class="text-muted sub">Chưa có cập nhật nào.</p>
          <el-timeline v-else class="timeline">
            <el-timeline-item v-for="p in detail.progress" :key="p.id" :timestamp="`${formatDateTime(p.createdAt)} · ${p.createdByName}`" placement="top">
              <el-tag :type="PROGRESS_TAG[p.status]" size="small" effect="light">{{ PROGRESS_LABELS[p.status] }}</el-tag>
              <span class="pre ml">{{ p.content }}</span>
            </el-timeline-item>
          </el-timeline>

           <h4>Lịch sử chủ đề</h4>
           <el-table :data="detail.history" size="small">
             <el-table-column prop="topicTitle" label="Chủ đề" min-width="180" />
             <el-table-column label="Giao lúc" width="140"><template #default="{ row }">{{ formatDateTime(row.assignedAt) }}</template></el-table-column>
             <el-table-column label="Hạn giữ chỗ" min-width="190"><template #default="{ row }">{{ formatReservationDeadline(row.reservationExpiresAt) }}</template></el-table-column>
             <el-table-column label="Kết thúc" min-width="200">
               <template #default="{ row }">
                 <template v-if="row.unassignedAt"><el-tag size="small" type="info">{{ reservationReleaseLabel(row.releaseType) }}</el-tag> · {{ formatDateTime(row.unassignedAt) }}<div class="text-muted sub">{{ row.unassignedByName ? `${row.unassignedByName}: ` : '' }}{{ row.unassignReason }}</div></template>
                 <el-tag v-else type="success" size="small" effect="plain">Đang thực hiện</el-tag>
               </template>
             </el-table-column>
           </el-table>

            </el-tab-pane>
            <el-tab-pane label="Báo cáo chuyên đề" name="report">
              <LecturerReportPanel :class-id="props.cls.id" :group-id="detail.group.id" />
            </el-tab-pane>
          </el-tabs>
          </section>
        </template>
      </div>
    </el-dialog>

    <el-dialog v-model="extendOpen" title="Gia hạn giữ chỗ" width="540px" :close-on-click-modal="false"
      :close-on-press-escape="!busy" :show-close="!busy" align-center append-to-body>
      <template v-if="detail?.group.topic">
        <el-descriptions :column="1" border class="mb">
          <el-descriptions-item label="Hạn hiện tại">{{ formatReservationDeadline(detail.group.topic.reservationExpiresAt) }}</el-descriptions-item>
          <el-descriptions-item label="Thời điểm giao">{{ formatReservationDeadline(detail.group.topic.assignedAt) }}</el-descriptions-item>
          <el-descriptions-item label="Hạn tối đa">
            {{ maximumReservationDeadline(detail.group.topic.assignedAt)
              ? formatReservationDeadline(maximumReservationDeadline(detail.group.topic.assignedAt)!.toISOString()) : 'Chưa xác định' }}
          </el-descriptions-item>
        </el-descriptions>
        <el-form label-position="top" @submit.prevent="extendReservation">
          <el-form-item label="Hạn giữ chỗ mới" required :error="extendDeadlineError">
            <el-date-picker v-model="extendDeadline" type="datetime" format="DD/MM/YYYY HH:mm"
              placeholder="Chọn ngày giờ mới" style="width: 100%" :disabled="busy"
              @change="extendDeadlineError = ''" />
            <div class="text-muted sub">Thời gian nhập theo múi giờ thiết bị và được gửi lên dưới dạng ISO-8601 UTC.</div>
          </el-form-item>
          <el-form-item label="Lý do gia hạn" required :error="extendReasonError">
            <el-input v-model="extendReason" type="textarea" :rows="3" maxlength="1000" show-word-limit
              :disabled="busy" @input="extendReasonError = ''" />
          </el-form-item>
        </el-form>
      </template>
      <template #footer>
        <el-button :disabled="busy" @click="extendOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="busy" :disabled="busy" @click="extendReservation">Gia hạn giữ chỗ</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="unassignOpen" title="Giải phóng chỗ đã giữ" width="520px" :close-on-click-modal="false" :close-on-press-escape="!busy" :show-close="!busy" align-center append-to-body>
      <el-alert type="warning" show-icon :closable="false" class="mb"
        title="Nhóm sẽ bị giải tán, các thành viên sẽ rời nhóm và mọi lời mời đang chờ sẽ bị hủy. Chủ đề được giải phóng theo quy tắc của hệ thống và lịch sử assignment vẫn được giữ lại." />
      <el-form label-position="top" @submit.prevent="unassign">
        <el-form-item label="Lý do" required :error="reasonError">
          <el-input v-model="reason" type="textarea" :rows="3" maxlength="1000" show-word-limit :disabled="busy" @input="reasonError = ''" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button :disabled="busy" @click="unassignOpen = false">Hủy</el-button>
        <el-button type="danger" :loading="busy" :disabled="busy" @click="unassign">Giải phóng chỗ đã giữ</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 12px; }
.toolbar__search { flex: 1 1 260px; max-width: 360px; }
.toolbar__sel { width: 160px; }
.note { font-size: 13px; margin: 0 0 12px; }
.table-wrap { overflow-x: auto; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.sub { font-size: 12px; margin: 2px 0; }
.ml { margin-left: 8px; }
.mb { margin-bottom: 16px; }
.pre { white-space: pre-wrap; }
h4 { margin: 18px 0 8px; font-size: 14px; }
.topic { margin: 0; font-weight: 600; }
.progress-form { margin-top: 12px; padding: 14px; background: var(--app-bg); border-radius: 8px; }
.release-button { margin-top: 12px; }
.row { display: flex; gap: 12px; }
.grow { flex: 1; }
.timeline { padding-left: 4px; }
.management-card { margin-top: 18px; padding: 16px; border: 1px solid var(--el-border-color-lighter); border-radius: 8px; }
.management-card h3 { margin: 0 0 8px; }
@media (max-width: 767px) { .toolbar__sel { width: 100%; } }
</style>
