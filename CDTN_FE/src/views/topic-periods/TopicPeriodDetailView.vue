<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import EmptyState from '@/components/EmptyState.vue'
import { topicPeriodApi } from '@/api/topicPeriods'
import { toApiError } from '@/api/errors'
import { ErrorCodes, type PeriodMemberDto, type PeriodMemberStatus, type TopicPeriodDto, type UpdateTopicPeriodPayload } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { usePeriodMembers } from '@/composables/usePeriodMembers'
import { formatDateTime } from '@/utils/labels'
import {
  canFilterLeftMembers,
  canLeaveTopicPeriod,
  canViewPeriodMembers,
  confirmBeforeMutation,
  joinAvailability,
  isCurrentPeriodResponse,
  membershipLabel,
  localDateToUtcIso,
  ownerPeriodActions,
  PERIOD_MEMBER_ROLE_LABELS,
  TOPIC_PERIOD_PHASE_LABELS,
  TOPIC_PERIOD_PHASE_TAG,
  topicPeriodPhase,
  validateTopicPeriodUpdate,
} from '@/utils/topicPeriods'

const props = defineProps<{ id: string }>()
const auth = useAuthStore()
const router = useRouter()
const period = ref<TopicPeriodDto | null>(null)
const loading = ref(false)
const mutation = ref<'join' | 'leave' | 'update' | 'lock' | 'open' | 'close' | 'allowProposal' | 'delete' | null>(null)
const editVisible = ref(false)
const editForm = reactive({ name: '', description: '', maxMember: 1, startDate: null as Date | null, endDate: null as Date | null })
const editErrors = reactive<Record<string, string>>({})
const error = ref<{ status: number | null; message: string } | null>(null)
let detailGeneration = 0
let mutationGeneration = 0

const numericId = computed(() => Number(props.id))
const phase = computed(() => period.value ? topicPeriodPhase(period.value) : null)
const joinState = computed(() => period.value
  ? joinAvailability(period.value, auth.user)
  : { visible: false, allowed: false, reason: null })
const mayLeave = computed(() => period.value ? canLeaveTopicPeriod(period.value, auth.user) : false)
const mayViewMembers = computed(() => period.value ? canViewPeriodMembers(period.value, auth.role) : false)
const mayFilterLeft = computed(() => period.value ? canFilterLeftMembers(period.value, auth.role) : false)
const ownerActions = computed(() => period.value
  ? ownerPeriodActions(period.value, auth.role)
  : { visible: false, canEdit: false, canLock: false, canOpen: false, canClose: false, canChangeAllowProposal: false, canDelete: false })
const periodStarted = computed(() => period.value ? Date.now() >= new Date(period.value.startDate).getTime() : false)

const members = usePeriodMembers(async () => {
  members.reset(null)
  await loadDetail()
})

function beginMutation(kind: NonNullable<typeof mutation.value>): number {
  mutation.value = kind
  return ++mutationGeneration
}

function finishMutation(generation: number) {
  if (generation === mutationGeneration) mutation.value = null
}

async function loadDetail(): Promise<boolean> {
  const requestGeneration = ++detailGeneration
  const requestedId = numericId.value
  loading.value = true
  error.value = null
  try {
    const result = await topicPeriodApi.get(requestedId)
    if (requestGeneration !== detailGeneration || requestedId !== numericId.value) return false
    period.value = result
    return true
  } catch (raw) {
    if (requestGeneration !== detailGeneration || requestedId !== numericId.value) return false
    period.value = null
    const apiError = toApiError(raw)
    error.value = {
      status: apiError.status,
      message: apiError.status === 404
        ? 'Không tìm thấy đợt đăng ký đề tài.'
        : apiError.status === 403
          ? 'Bạn không có quyền xem đợt đăng ký này.'
          : apiError.message,
    }
    return false
  } finally {
    if (requestGeneration === detailGeneration && requestedId === numericId.value) loading.value = false
  }
}

async function refreshDetailAndMembers() {
  const loaded = await loadDetail()
  members.reset(loaded && mayViewMembers.value ? numericId.value : null)
  if (loaded && mayViewMembers.value) await members.load()
}

async function join() {
  if (!period.value || !joinState.value.allowed || mutation.value) return
  const mutationToken = beginMutation('join')
  try {
    const result = await topicPeriodApi.join(period.value.id)
    ElMessage.success(result.changed ? 'Tham gia đợt thành công.' : 'Bạn đã tham gia đợt này.')
    await refreshDetailAndMembers()
  } catch (raw) {
    const apiError = toApiError(raw)
    if ([ErrorCodes.IN_USE, ErrorCodes.FORBIDDEN, ErrorCodes.CONSTRAINT_VIOLATED].includes(apiError.code as never)
      || apiError.status === 409) await refreshDetailAndMembers()
    ElMessage.error(apiError.code === ErrorCodes.IN_USE
      ? 'Đợt vừa hết chỗ. Dữ liệu đã được cập nhật lại.'
      : apiError.message)
  } finally {
    finishMutation(mutationToken)
  }
}

async function leave() {
  if (!period.value || !mayLeave.value || mutation.value) return
  try {
    await ElMessageBox.confirm(
      'Bạn có chắc muốn rời đợt đăng ký này?',
      'Xác nhận rời đợt',
      { type: 'warning', confirmButtonText: 'Rời đợt', cancelButtonText: 'Hủy' },
    )
  } catch { return }

  const mutationToken = beginMutation('leave')
  try {
    const result = await topicPeriodApi.leave(period.value.id)
    members.reset(null)
    await loadDetail()
    ElMessage.success(result.changed ? 'Bạn đã rời đợt đăng ký.' : 'Bạn đã rời đợt này trước đó.')
  } catch (raw) {
    ElMessage.error(toApiError(raw).message)
  } finally {
    finishMutation(mutationToken)
  }
}

async function changeMemberStatus(value: PeriodMemberStatus) {
  await members.setStatus(value)
}

function clearEditErrors() {
  for (const key of Object.keys(editErrors)) delete editErrors[key]
}

function openEdit() {
  if (!period.value || !ownerActions.value.canEdit || mutation.value) return
  clearEditErrors()
  Object.assign(editForm, {
    name: period.value.name,
    description: period.value.description ?? '',
    maxMember: period.value.maxMember,
    startDate: new Date(period.value.startDate),
    endDate: new Date(period.value.endDate),
  })
  editVisible.value = true
}

async function saveEdit() {
  const current = period.value
  if (!current || mutation.value) return
  clearEditErrors()
  Object.assign(editErrors, validateTopicPeriodUpdate(editForm, current.joinedMemberCount, current.startDate))
  if (Object.keys(editErrors).length) return
  const payload: UpdateTopicPeriodPayload = {
    name: editForm.name.trim(),
    description: editForm.description.trim() || null,
    maxMember: editForm.maxMember,
    startDate: localDateToUtcIso(editForm.startDate!),
    endDate: localDateToUtcIso(editForm.endDate!),
  }
  const targetId = current.id
  const mutationToken = beginMutation('update')
  try {
    await topicPeriodApi.update(targetId, payload)
    if (!isCurrentPeriodResponse(targetId, numericId.value)) return
    editVisible.value = false
    await refreshDetailAndMembers()
    ElMessage.success('Đã cập nhật đợt đăng ký.')
  } catch (raw) {
    const apiError = toApiError(raw)
    for (const [field, messages] of Object.entries(apiError.fieldErrors))
      if (messages[0]) editErrors[field] = messages[0]
    if (apiError.status === 403 || apiError.status === 404 || apiError.status === 409)
      await refreshDetailAndMembers()
    if (!Object.keys(apiError.fieldErrors).length) ElMessage.error(apiError.message)
  } finally {
    finishMutation(mutationToken)
  }
}

async function confirmAction(message: string, title: string, confirmButtonText: string): Promise<boolean> {
  let accepted = false
  await confirmBeforeMutation(
    () => ElMessageBox.confirm(message, title, { type: 'warning', confirmButtonText, cancelButtonText: 'Hủy' }),
    async () => { accepted = true },
  )
  return accepted
}

async function changeStatus(action: 'lock' | 'open' | 'close') {
  const current = period.value
  if (!current || mutation.value) return
  const confirmations = {
    lock: ['Khóa đợt sẽ ngừng nhận đăng ký và đề xuất mới. Bạn có muốn tiếp tục?', 'Xác nhận khóa đợt', 'Khóa đợt'],
    close: ['Đóng đợt là thao tác không thể mở lại. Bạn có muốn tiếp tục?', 'Xác nhận đóng đợt', 'Đóng đợt'],
  } as const
  if (action !== 'open') {
    const [message, title, button] = confirmations[action]
    if (!await confirmAction(message, title, button)) return
  }
  const targetId = current.id
  const mutationToken = beginMutation(action)
  try {
    await topicPeriodApi[action](targetId)
    if (!isCurrentPeriodResponse(targetId, numericId.value)) return
    await refreshDetailAndMembers()
    ElMessage.success(action === 'lock' ? 'Đã khóa đợt đăng ký.' : action === 'open' ? 'Đã mở đợt đăng ký.' : 'Đã đóng đợt đăng ký.')
  } catch (raw) {
    const apiError = toApiError(raw)
    if (isCurrentPeriodResponse(targetId, numericId.value) && [403, 404, 409].includes(apiError.status ?? 0)) await refreshDetailAndMembers()
    ElMessage.error(apiError.message)
  } finally { finishMutation(mutationToken) }
}

async function changeAllowProposal(value: string | number | boolean) {
  const current = period.value
  if (!current || mutation.value || typeof value !== 'boolean') return
  const targetId = current.id
  const mutationToken = beginMutation('allowProposal')
  try {
    await topicPeriodApi.setAllowProposal(targetId, value)
    if (!isCurrentPeriodResponse(targetId, numericId.value)) return
    await refreshDetailAndMembers()
    ElMessage.success('Đã cập nhật quyền đề xuất đề tài.')
  } catch (raw) {
    const apiError = toApiError(raw)
    if (isCurrentPeriodResponse(targetId, numericId.value)) await refreshDetailAndMembers()
    ElMessage.error(apiError.message)
  } finally { finishMutation(mutationToken) }
}

async function deletePeriod() {
  const current = period.value
  if (!current || mutation.value) return
  if (!await confirmAction(
    'Backend sẽ kiểm tra toàn bộ lịch sử thành viên trước khi xóa. Bạn có chắc muốn xóa đợt này?',
    'Xác nhận xóa đợt', 'Xóa đợt',
  )) return
  const targetId = current.id
  const mutationToken = beginMutation('delete')
  try {
    await topicPeriodApi.delete(targetId)
    if (!isCurrentPeriodResponse(targetId, numericId.value)) return
    ElMessage.success('Đã xóa đợt đăng ký.')
    await router.push({ name: 'topic-periods' })
  } catch (raw) {
    const apiError = toApiError(raw)
    if (isCurrentPeriodResponse(targetId, numericId.value) && [403, 404, 409].includes(apiError.status ?? 0)) await refreshDetailAndMembers()
    ElMessage.error(apiError.message)
  } finally { finishMutation(mutationToken) }
}

function scopeLabel(value: TopicPeriodDto): string {
  if (value.isPublic) return 'Công khai — mọi khoa'
  return value.facultyCode && value.facultyName
    ? `${value.facultyCode} — ${value.facultyName}`
    : value.facultyName ?? 'Theo khoa'
}

function facultyLabel(row: PeriodMemberDto): string {
  if (!row.facultyId) return 'Chưa cập nhật'
  return row.facultyCode && row.facultyName ? `${row.facultyCode} — ${row.facultyName}` : row.facultyName ?? 'Chưa cập nhật'
}

watch(() => props.id, async () => {
  detailGeneration++
  period.value = null
  error.value = null
  members.reset(null)
  editVisible.value = false
  mutationGeneration++
  mutation.value = null
  const loaded = await loadDetail()
  if (loaded && mayViewMembers.value) {
    members.reset(numericId.value)
    await members.load()
  }
}, { immediate: true })
</script>

<template>
  <div>
    <RouterLink :to="{ name: 'topic-periods' }" class="back">← Danh sách đợt đăng ký</RouterLink>

    <section v-loading="loading" class="app-card" aria-live="polite">
      <el-alert v-if="error" type="error" show-icon :closable="false" :title="error.message">
        <template #default><el-button v-if="error.status !== 404" size="small" @click="refreshDetailAndMembers">Thử lại</el-button></template>
      </el-alert>

      <template v-if="period">
        <div class="head">
          <div><h1>{{ period.name }}</h1><p class="text-muted">Owner: {{ period.ownerName }}</p></div>
          <el-tag v-if="phase" :type="TOPIC_PERIOD_PHASE_TAG[phase]" size="large" effect="light">{{ TOPIC_PERIOD_PHASE_LABELS[phase] }}</el-tag>
        </div>

        <div v-if="joinState.visible || mayLeave" class="actions">
          <el-button v-if="joinState.visible" type="primary" :disabled="!joinState.allowed || mutation !== null" :loading="mutation === 'join'" @click="join">Tham gia đợt</el-button>
          <el-button v-if="mayLeave" type="danger" plain :disabled="mutation !== null" :loading="mutation === 'leave'" @click="leave">Rời đợt</el-button>
          <span v-if="joinState.reason" class="join-reason">{{ joinState.reason }}</span>
        </div>

        <el-descriptions :column="1" border class="details">
          <el-descriptions-item label="Phạm vi">{{ scopeLabel(period) }}</el-descriptions-item>
          <el-descriptions-item label="Bắt đầu">{{ formatDateTime(period.startDate) }}</el-descriptions-item>
          <el-descriptions-item label="Kết thúc">{{ formatDateTime(period.endDate) }}</el-descriptions-item>
          <el-descriptions-item label="Sức chứa">{{ period.joinedMemberCount }}/{{ period.maxMember }} thành viên <span class="text-muted">({{ period.remainingCapacity }} chỗ còn lại)</span></el-descriptions-item>
          <el-descriptions-item label="Cho phép đề xuất"><el-tag :type="period.allowProposal ? 'success' : 'info'" effect="plain">{{ period.allowProposal ? 'Có' : 'Không' }}</el-tag></el-descriptions-item>
          <el-descriptions-item label="Vai trò của bạn"><el-tag :type="period.isOwner ? 'primary' : period.myMembershipStatus === 'JOINED' ? 'success' : 'info'" effect="light">{{ membershipLabel(period) }}</el-tag></el-descriptions-item>
          <el-descriptions-item label="Mô tả"><span v-if="period.description" class="description">{{ period.description }}</span><span v-else class="text-muted">Không có mô tả</span></el-descriptions-item>
        </el-descriptions>

        <div v-if="ownerActions.visible" class="owner-panel">
          <div class="owner-title"><strong>Quản lý đợt</strong><span class="text-muted">Chỉ Owner có quyền thực hiện.</span></div>
          <div class="owner-actions">
            <el-button v-if="ownerActions.canEdit" :disabled="mutation !== null" @click="openEdit">Sửa thông tin</el-button>
            <el-button v-if="ownerActions.canLock" type="warning" plain :loading="mutation === 'lock'" :disabled="mutation !== null" @click="changeStatus('lock')">Khóa đợt</el-button>
            <el-button v-if="ownerActions.canOpen" type="success" plain :loading="mutation === 'open'" :disabled="mutation !== null" @click="changeStatus('open')">Mở đợt</el-button>
            <el-button v-if="ownerActions.canClose" type="danger" plain :loading="mutation === 'close'" :disabled="mutation !== null" @click="changeStatus('close')">Đóng đợt</el-button>
            <div v-if="ownerActions.canChangeAllowProposal" class="proposal-control">
              <span>Cho phép đề xuất</span>
              <el-switch :model-value="period.allowProposal" :loading="mutation === 'allowProposal'" :disabled="mutation !== null" @change="changeAllowProposal" />
            </div>
            <el-button v-if="ownerActions.canDelete" type="danger" :loading="mutation === 'delete'" :disabled="mutation !== null" @click="deletePeriod">Xóa đợt</el-button>
          </div>
          <p v-if="period.status === 'CLOSED'" class="text-muted owner-note">Đợt đã đóng hoặc hết hạn nên không thể sửa, mở lại hay đổi quyền đề xuất. Quyền xóa vẫn do backend kiểm tra theo lịch sử thành viên.</p>
        </div>
      </template>
    </section>

    <section v-if="period && mayViewMembers" class="app-card members">
      <div class="members-head">
        <h2>Thành viên</h2>
        <el-select v-if="mayFilterLeft" :model-value="members.query.status" aria-label="Lọc trạng thái thành viên" style="width: 170px" @change="changeMemberStatus">
          <el-option label="Đang tham gia" value="JOINED" />
          <el-option label="Đã rời" value="LEFT" />
        </el-select>
      </div>
      <el-alert v-if="members.error.value" type="error" show-icon :closable="false" :title="members.error.value">
        <template #default><el-button size="small" @click="members.load">Thử lại</el-button></template>
      </el-alert>
      <div v-loading="members.loading.value">
        <el-table v-if="members.rows.value.length" :data="members.rows.value" stripe>
          <el-table-column prop="fullName" label="Họ tên" min-width="180" />
          <el-table-column label="Vai trò" width="125"><template #default="{ row }">{{ PERIOD_MEMBER_ROLE_LABELS[(row as PeriodMemberDto).memberRole] }}</template></el-table-column>
          <el-table-column label="Khoa" min-width="210"><template #default="{ row }">{{ facultyLabel(row as PeriodMemberDto) }}</template></el-table-column>
          <el-table-column label="Trạng thái" width="125"><template #default="{ row }"><el-tag :type="(row as PeriodMemberDto).status === 'JOINED' ? 'success' : 'info'" effect="plain">{{ (row as PeriodMemberDto).status === 'JOINED' ? 'Đang tham gia' : 'Đã rời' }}</el-tag></template></el-table-column>
          <el-table-column label="Ngày tham gia" min-width="170"><template #default="{ row }">{{ formatDateTime((row as PeriodMemberDto).joinDate) }}</template></el-table-column>
          <el-table-column v-if="members.query.status === 'LEFT'" label="Ngày rời" min-width="170"><template #default="{ row }">{{ (row as PeriodMemberDto).leaveDate ? formatDateTime((row as PeriodMemberDto).leaveDate!) : '—' }}</template></el-table-column>
        </el-table>
        <EmptyState v-else-if="!members.loading.value && !members.error.value" :title="members.query.status === 'LEFT' ? 'Chưa có thành viên đã rời' : 'Chưa có thành viên'" />
      </div>
      <el-pagination v-if="members.total.value > 0" :current-page="members.query.page" :page-size="members.query.pageSize" :total="members.total.value" layout="prev, pager, next, total" class="pager" @current-change="members.setPage" />
    </section>

    <el-dialog v-model="editVisible" title="Sửa thông tin đợt đăng ký" width="min(680px, 94vw)" :close-on-click-modal="false" :close-on-press-escape="mutation !== 'update'" :show-close="mutation !== 'update'">
      <el-form :model="editForm" label-position="top" :disabled="mutation === 'update'" @submit.prevent="saveEdit">
        <el-form-item label="Tên đợt" :error="editErrors.name">
          <el-input v-model="editForm.name" maxlength="200" show-word-limit />
        </el-form-item>
        <el-form-item label="Mô tả" :error="editErrors.description">
          <el-input v-model="editForm.description" type="textarea" :rows="4" maxlength="2000" show-word-limit />
        </el-form-item>
        <el-form-item label="Số thành viên tối đa" :error="editErrors.maxMember">
          <el-input-number v-model="editForm.maxMember" :min="period?.joinedMemberCount ?? 1" :max="100000" controls-position="right" />
          <span class="field-note text-muted">Hiện có {{ period?.joinedMemberCount ?? 0 }} thành viên đang tham gia.</span>
        </el-form-item>
        <div class="edit-dates">
          <el-form-item label="Bắt đầu (giờ địa phương)" :error="editErrors.startDate">
            <el-date-picker v-model="editForm.startDate" type="datetime" format="DD/MM/YYYY HH:mm" style="width: 100%" :disabled="periodStarted" />
            <span v-if="periodStarted" class="field-note text-muted">Không thể đổi vì đợt đã bắt đầu.</span>
          </el-form-item>
          <el-form-item label="Kết thúc (giờ địa phương)" :error="editErrors.endDate">
            <el-date-picker v-model="editForm.endDate" type="datetime" format="DD/MM/YYYY HH:mm" style="width: 100%" />
          </el-form-item>
        </div>
      </el-form>
      <template #footer>
        <el-button :disabled="mutation === 'update'" @click="editVisible = false">Hủy</el-button>
        <el-button type="primary" :loading="mutation === 'update'" :disabled="mutation !== null && mutation !== 'update'" @click="saveEdit">Lưu thay đổi</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.back { display: inline-block; margin-bottom: 12px; text-decoration: none; }
.head, .members-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; margin-bottom: 20px; }
.head h1, .members-head h2 { margin: 0; }
.head h1 { font-size: 22px; } .members-head h2 { font-size: 18px; }
.head p { margin: 6px 0 0; }
.actions { display: flex; align-items: center; flex-wrap: wrap; gap: 10px; margin-bottom: 18px; }
.join-reason { color: var(--el-text-color-secondary); font-size: 14px; }
.details :deep(.el-descriptions__label) { width: 190px; }
.description { white-space: pre-wrap; }
.members { margin-top: 16px; }
.owner-panel { margin-top: 20px; padding-top: 18px; border-top: 1px solid var(--el-border-color-lighter); }
.owner-title { display: flex; align-items: baseline; gap: 10px; margin-bottom: 12px; }
.owner-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; }
.proposal-control { display: inline-flex; align-items: center; gap: 8px; padding: 0 8px; }
.owner-note { margin: 12px 0 0; font-size: 13px; }
.edit-dates { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
.field-note { display: block; width: 100%; margin-top: 5px; font-size: 12px; }
.pager { justify-content: flex-end; margin-top: 16px; }
@media (max-width: 600px) { .head, .members-head { flex-direction: column; } .details :deep(.el-descriptions__label) { width: 120px; } .edit-dates { grid-template-columns: 1fr; gap: 0; } }
</style>
