<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { InvitationCandidateDto, StudentCurrentGroupDto, StudentInvitationDto, StudentProgressUpdateDto } from '@/api/types'
import EmptyState from '@/components/EmptyState.vue'
import { formatDateTime, PROGRESS_LABELS, PROGRESS_TAG } from '@/utils/labels'
import { INVITATION_STATUS_LABELS, INVITATION_STATUS_TAG, invitationErrorMessage } from '@/utils/studentInvitations'
import { startGroupErrorMessage } from '@/utils/studentGroupStart'
import { groupMembershipErrorMessage } from '@/utils/studentGroupMembership'
import { formatReservationDeadline } from '@/utils/reservationDeadline'
import StudentReportPanel from '@/components/StudentReportPanel.vue'

const props = defineProps<{ classId: string }>()
const route = useRoute() ?? { query: {} }
const classKey = computed(() => Number(props.classId))
const managementTab = ref(route.query.tab === 'progress' ? 'progress' : 'report')
const group = ref<StudentCurrentGroupDto | null>(null)
const loading = ref(false), error = ref<string | null>(null), unavailable = ref(false)
const candidates = ref<InvitationCandidateDto[]>([]), candidateTotal = ref(0), candidateLoading = ref(false)
const outgoing = ref<StudentInvitationDto[]>([]), outgoingTotal = ref(0), outgoingLoading = ref(false)
const candidateQuery = reactive({ page: 1, pageSize: 10, keyword: '' })
const outgoingQuery = reactive({ page: 1, pageSize: 10 })
const busy = ref<number | null>(null)
const starting = ref(false)
const membershipBusy = ref<'leave' | 'transfer' | null>(null)
const transferDialogOpen = ref(false)
const newLeaderStudentId = ref<number | null>(null)
const transferCandidates = computed(() => group.value?.members.filter(member => !member.isLeader) ?? [])
const progressRows = ref<StudentProgressUpdateDto[]>([])
const progressTotal = ref(0)
const progressLoading = ref(false)
const progressError = ref<string | null>(null)
const progressQuery = reactive({ page: 1, pageSize: 10 })
let sequence = 0
let progressSequence = 0

async function loadProgress() {
  const request = ++progressSequence
  const classId = classKey.value
  if (!group.value?.assignmentId) {
    progressRows.value = []
    progressTotal.value = 0
    progressError.value = null
    return
  }
  progressLoading.value = true
  progressError.value = null
  try {
    const result = await studentApi.listMyGroupProgress(classId, progressQuery)
    if (request !== progressSequence || classId !== classKey.value) return
    progressRows.value = result.items
    progressTotal.value = result.total
  } catch (reason) {
    if (request !== progressSequence || classId !== classKey.value) return
    const e = toApiError(reason)
    progressRows.value = []
    progressTotal.value = 0
    progressError.value = e.status === 404 ? 'Nhóm hoặc lịch sử tiến độ không còn khả dụng.' : e.message
  } finally {
    if (request === progressSequence && classId === classKey.value) progressLoading.value = false
  }
}

async function loadGroup() {
  const request = ++sequence; loading.value = true; error.value = null; unavailable.value = false
  group.value = null; candidates.value = []; outgoing.value = []; progressRows.value = []; progressTotal.value = 0; progressError.value = null
  try {
    const result = await studentApi.getMyGroup(classKey.value)
    if (request !== sequence) return
    group.value = result
    const loaders: Promise<unknown>[] = []
    if (result?.assignmentId) loaders.push(loadProgress())
    if (result?.isLeader) {
      loaders.push(loadOutgoing())
      if (result.canInvite) loaders.push(loadCandidates())
      else { candidates.value = []; candidateTotal.value = 0 }
    }
    await Promise.all(loaders)
  } catch (reason) {
    if (request !== sequence) return
    const e = toApiError(reason); unavailable.value = e.status === 404
    error.value = e.status === 404 ? 'Lớp hoặc nhóm không còn khả dụng.' : e.message
  } finally { if (request === sequence) loading.value = false }
}
async function loadCandidates() {
  const request = sequence; candidateLoading.value = true
  try {
    const r = await studentApi.listInvitationCandidates(classKey.value, candidateQuery)
    if (request === sequence) { candidates.value = r.items; candidateTotal.value = r.total }
  } catch (reason) { if (request === sequence) error.value = toApiError(reason).message }
  finally { if (request === sequence) candidateLoading.value = false }
}
async function loadOutgoing() {
  const request = sequence; outgoingLoading.value = true
  try {
    const r = await studentApi.listOutgoingInvitations(classKey.value, outgoingQuery)
    if (request === sequence) { outgoing.value = r.items; outgoingTotal.value = r.total }
  } catch (reason) { if (request === sequence) error.value = toApiError(reason).message }
  finally { if (request === sequence) outgoingLoading.value = false }
}
function search() { candidateQuery.page = 1; void loadCandidates() }
async function invite(value: unknown) {
  const row = value as InvitationCandidateDto
  if (busy.value !== null) return; busy.value = row.studentId
  try { await studentApi.sendInvitation(classKey.value, row.studentId); ElMessage.success('Đã gửi lời mời.'); await Promise.all([loadCandidates(), loadOutgoing()]) }
  catch (reason) { const e = toApiError(reason); ElMessage.error(invitationErrorMessage(e.code, e.message)); if (e.status === 404 || e.code === 'RESERVATION_EXPIRED') await loadGroup(); else await Promise.all([loadCandidates(), loadOutgoing()]) }
  finally { busy.value = null }
}
async function cancel(value: unknown) {
  const row = value as StudentInvitationDto
  try { await ElMessageBox.confirm('Thu hồi lời mời đang chờ này?', 'Xác nhận', { type: 'warning' }) } catch { return }
  if (busy.value !== null) return; busy.value = -row.id
  try { await studentApi.cancelInvitation(classKey.value, row.id); ElMessage.success('Đã thu hồi lời mời.'); await Promise.all([loadCandidates(), loadOutgoing()]) }
  catch (reason) { const e = toApiError(reason); ElMessage.error(invitationErrorMessage(e.code, e.message)); await loadOutgoing() }
  finally { busy.value = null }
}
async function startGroup() {
  if (!group.value?.isLeader || !group.value.canStart || starting.value || membershipBusy.value !== null) return
  try {
    await ElMessageBox.confirm(
      'Sau khi bắt đầu, các lời mời đang chờ của nhóm sẽ bị hủy. Bạn có chắc muốn bắt đầu thực hiện chủ đề?',
      'Xác nhận bắt đầu',
      { type: 'warning', confirmButtonText: 'Bắt đầu thực hiện', cancelButtonText: 'Hủy' },
    )
  } catch { return }

  const request = sequence
  const requestedClassId = classKey.value
  starting.value = true
  try {
    await studentApi.startMyGroup(requestedClassId)
    if (request !== sequence || requestedClassId !== classKey.value) return
    ElMessage.success('Nhóm đã bắt đầu thực hiện chủ đề.')
    await loadGroup()
    if (error.value) ElMessage.warning('Đã bắt đầu thành công nhưng chưa thể làm mới dữ liệu. Vui lòng thử tải lại trang nhóm.')
  } catch (reason) {
    if (request !== sequence || requestedClassId !== classKey.value) return
    const e = toApiError(reason)
    if (e.status === 404) { await loadGroup(); return }
    ElMessage.error(startGroupErrorMessage(e.code, e.message))
    if (e.status === 409) await loadGroup()
  } finally {
    if (requestedClassId === classKey.value) starting.value = false
  }
}
async function leaveGroup() {
  if (!group.value?.canLeave || membershipBusy.value !== null) return
  try {
    await ElMessageBox.confirm(
      'Bạn sẽ mất quyền thành viên trong nhóm. Sau khi rời, nhóm có thể cần bổ sung thêm người trước khi bắt đầu thực hiện. Bạn có chắc muốn rời nhóm?',
      'Xác nhận rời nhóm',
      { type: 'warning', confirmButtonText: 'Rời nhóm', cancelButtonText: 'Hủy' },
    )
  } catch { return }

  const request = sequence
  const requestedClassId = classKey.value
  membershipBusy.value = 'leave'
  try {
    await studentApi.leaveMyGroup(requestedClassId)
    if (request !== sequence || requestedClassId !== classKey.value) return
    ElMessage.success('Đã rời nhóm sinh viên.')
    await loadGroup()
    if (error.value) ElMessage.warning('Đã rời nhóm thành công nhưng chưa thể làm mới dữ liệu. Vui lòng thử tải lại.')
  } catch (reason) {
    if (request !== sequence || requestedClassId !== classKey.value) return
    const e = toApiError(reason)
    ElMessage.error(groupMembershipErrorMessage(e.code, e.message))
    if (e.status === 404 || e.status === 409) await loadGroup()
  } finally {
    if (requestedClassId === classKey.value) membershipBusy.value = null
  }
}
function openTransferDialog() {
  if (!group.value?.canTransferLeader || membershipBusy.value !== null) return
  newLeaderStudentId.value = null
  transferDialogOpen.value = true
}
async function transferLeader() {
  if (!group.value?.canTransferLeader || !newLeaderStudentId.value || membershipBusy.value !== null) return
  const request = sequence
  const requestedClassId = classKey.value
  const requestedLeaderId = newLeaderStudentId.value
  membershipBusy.value = 'transfer'
  try {
    await studentApi.transferMyGroupLeader(requestedClassId, { newLeaderStudentId: requestedLeaderId })
    if (request !== sequence || requestedClassId !== classKey.value) return
    transferDialogOpen.value = false
    ElMessage.success('Đã chuyển quyền trưởng nhóm.')
    await loadGroup()
    if (error.value) ElMessage.warning('Đã chuyển quyền thành công nhưng chưa thể làm mới dữ liệu. Vui lòng thử tải lại.')
  } catch (reason) {
    if (request !== sequence || requestedClassId !== classKey.value) return
    const e = toApiError(reason)
    ElMessage.error(groupMembershipErrorMessage(e.code, e.message))
    if (e.status === 404 || e.status === 409) await loadGroup()
  } finally {
    if (requestedClassId === classKey.value) membershipBusy.value = null
  }
}
watch(classKey, () => {
  sequence++; progressSequence++; starting.value = false; membershipBusy.value = null
  transferDialogOpen.value = false; newLeaderStudentId.value = null
  candidateQuery.page = outgoingQuery.page = progressQuery.page = 1; candidateQuery.keyword = ''; void loadGroup()
}, { immediate: true })
function statusLabel(value: unknown) { return INVITATION_STATUS_LABELS[(value as StudentInvitationDto).status] }
function statusTag(value: unknown) { return INVITATION_STATUS_TAG[(value as StudentInvitationDto).status] }
</script>

<template><div>
  <div class="page-header"><div><h1>Nhóm của tôi</h1><p>Thành viên và lời mời trong lớp chuyên đề.</p></div><RouterLink :to="{ name: 'student-class-detail', params: { id: classKey } }">← Quay lại lớp</RouterLink></div>
  <el-alert v-if="error" type="error" show-icon :closable="false" :title="error" class="mb"><el-button v-if="!unavailable" size="small" @click="loadGroup">Thử lại</el-button></el-alert>
  <section class="app-card" v-loading="loading">
    <EmptyState v-if="!loading && !error && !group" title="Bạn chưa có nhóm trong lớp này" description="Bạn vẫn có thể xem lời mời từ mục Lời mời của tôi." />
    <template v-else-if="group"><div class="title-row"><div><h2>{{ group.name }}</h2><p>Leader: {{ group.leaderName }} · {{ group.leaderStudentCode }}</p></div><el-tag>{{ group.status }}</el-tag></div>
      <el-alert v-if="group.isAwaitingMembers" title="Đang bổ sung thành viên" type="warning" show-icon :closable="false" class="mb" />
      <el-alert v-if="group.isReservationExpired" title="Đã hết hạn, đang chờ giải phóng" type="error" show-icon :closable="false" class="mb" />
      <el-descriptions :column="2" border class="group-info">
        <el-descriptions-item label="Chủ đề" :span="2">
          <template v-if="group.assignmentId">{{ group.topicCode ? `${group.topicCode} · ` : '' }}{{ group.topicTitle ?? 'Chưa cập nhật' }}</template>
          <span v-else>Chưa có assignment</span>
        </el-descriptions-item>
        <el-descriptions-item label="Tiến độ">
          <el-tag v-if="group.progressStatus" :type="PROGRESS_TAG[group.progressStatus]">{{ PROGRESS_LABELS[group.progressStatus] }}</el-tag>
          <span v-else>Chưa có assignment</span>
        </el-descriptions-item>
        <el-descriptions-item label="Số thành viên">{{ group.activeMemberCount }}</el-descriptions-item>
        <el-descriptions-item label="Tối thiểu">{{ group.minGroupSize }}</el-descriptions-item>
        <el-descriptions-item label="Tối đa">{{ group.effectiveMaxMember ?? 'Chưa cập nhật' }}</el-descriptions-item>
        <el-descriptions-item label="Hạn giữ chỗ" :span="2">{{ formatReservationDeadline(group.reservationExpiresAt) }}</el-descriptions-item>
      </el-descriptions>
      <div v-if="group.canLeave || group.canTransferLeader" class="membership-actions">
        <el-button v-if="group.canTransferLeader" type="primary" plain
          :loading="membershipBusy === 'transfer'" :disabled="membershipBusy !== null || starting || busy !== null"
          @click="openTransferDialog">Chuyển trưởng nhóm</el-button>
        <el-button v-if="group.canLeave" type="danger" plain
          :loading="membershipBusy === 'leave'" :disabled="membershipBusy !== null || starting || busy !== null"
          @click="leaveGroup">Rời nhóm</el-button>
      </div>
      <div v-if="group.isLeader && group.canStart" class="start-actions">
        <el-button type="success" :loading="starting" :disabled="starting || busy !== null || membershipBusy !== null" @click="startGroup">Bắt đầu thực hiện</el-button>
      </div>
      <el-table :data="group.members" row-key="studentId"><el-table-column prop="studentCode" label="Mã sinh viên" width="150"/><el-table-column prop="fullName" label="Họ tên"/><el-table-column label="Vai trò" width="120"><template #default="{ row }"><el-tag :type="row.isLeader ? 'success' : 'info'">{{ row.isLeader ? 'Leader' : 'Thành viên' }}</el-tag></template></el-table-column><el-table-column label="Ngày tham gia" width="180"><template #default="{ row }">{{ formatDateTime(row.joinedAt) }}</template></el-table-column></el-table>
    </template>
  </section>
  <section v-if="group" class="app-card section management-card">
    <h2>Quản lý chuyên đề</h2>
    <el-tabs v-model="managementTab" class="management-tabs">
      <el-tab-pane label="Báo cáo chuyên đề" name="report">
        <StudentReportPanel :class-id="classKey" :group-id="group.id" :is-leader="group.isLeader" />
      </el-tab-pane>
      <el-tab-pane label="Tiến độ thực hiện" name="progress">
        <div v-if="group.assignmentId">
          <div class="title-row"><div><h3>Lịch sử tiến độ</h3><p>Các cập nhật mới nhất của nhóm.</p></div></div>
    <el-alert v-if="progressError" type="error" show-icon :closable="false" :title="progressError" class="mb">
      <el-button size="small" @click="loadProgress">Thử lại</el-button>
    </el-alert>
    <div v-loading="progressLoading">
      <EmptyState v-if="!progressLoading && !progressError && progressRows.length === 0" title="Chưa có cập nhật tiến độ nào" />
      <el-timeline v-else-if="progressRows.length" class="progress-timeline">
        <el-timeline-item v-for="item in progressRows" :key="item.id"
          :timestamp="`${formatDateTime(item.createdAt)} · ${item.createdByName}`" placement="top">
          <el-tag :type="PROGRESS_TAG[item.status]" size="small">{{ PROGRESS_LABELS[item.status] }}</el-tag>
          <p class="progress-content">{{ item.content }}</p>
        </el-timeline-item>
      </el-timeline>
    </div>
    <el-pagination v-if="progressTotal > progressQuery.pageSize" v-model:current-page="progressQuery.page"
      :page-size="progressQuery.pageSize" :total="progressTotal" layout="total, prev, pager, next"
      @current-change="loadProgress" />
        </div>
        <EmptyState v-else title="Chưa có chủ đề được phân công" description="Tiến độ sẽ hiển thị sau khi nhóm được phân công chủ đề." />
      </el-tab-pane>
    </el-tabs>
  </section>
  <template v-if="group?.isLeader">
    <section v-if="group.canInvite" class="app-card section"><h2>Mời thành viên</h2><div class="toolbar"><el-input v-model="candidateQuery.keyword" clearable placeholder="Tìm theo mã hoặc tên" @keyup.enter="search" @clear="search"/><el-button @click="search">Tìm</el-button></div>
      <el-table v-loading="candidateLoading" :data="candidates" row-key="studentId"><template #empty><EmptyState title="Không có sinh viên phù hợp"/></template><el-table-column prop="studentCode" label="Mã sinh viên"/><el-table-column prop="fullName" label="Họ tên"/><el-table-column width="120"><template #default="{ row }"><el-button type="primary" :loading="busy === row.studentId" :disabled="busy !== null || membershipBusy !== null || starting" @click="invite(row)">Mời</el-button></template></el-table-column></el-table>
      <el-pagination v-if="candidateTotal" v-model:current-page="candidateQuery.page" :page-size="candidateQuery.pageSize" :total="candidateTotal" layout="total, prev, pager, next" @current-change="loadCandidates"/>
    </section>
    <section class="app-card section"><h2>Lời mời đã gửi</h2><el-table v-loading="outgoingLoading" :data="outgoing" row-key="id"><template #empty><EmptyState title="Chưa gửi lời mời nào"/></template><el-table-column prop="invitedStudentCode" label="Mã SV"/><el-table-column prop="invitedStudentName" label="Họ tên"/><el-table-column label="Trạng thái"><template #default="{ row }"><el-tag :type="statusTag(row)">{{ statusLabel(row) }}</el-tag></template></el-table-column><el-table-column label="Gửi lúc"><template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template></el-table-column><el-table-column width="130"><template #default="{ row }"><el-button v-if="row.status === 'PENDING'" type="danger" plain :loading="busy === -row.id" :disabled="busy !== null || membershipBusy !== null || starting" @click="cancel(row)">Thu hồi</el-button></template></el-table-column></el-table>
      <el-pagination v-if="outgoingTotal" v-model:current-page="outgoingQuery.page" :page-size="outgoingQuery.pageSize" :total="outgoingTotal" layout="total, prev, pager, next" @current-change="loadOutgoing"/>
    </section>
  </template>
  <el-dialog v-model="transferDialogOpen" title="Chuyển trưởng nhóm" width="520px"
    :close-on-click-modal="membershipBusy === null" :close-on-press-escape="membershipBusy === null">
    <p>Chọn một thành viên hiện tại để tiếp quản quyền mời, thu hồi lời mời và bắt đầu thực hiện.</p>
    <el-select v-model="newLeaderStudentId" class="leader-select" placeholder="Chọn trưởng nhóm mới" :disabled="membershipBusy !== null">
      <el-option v-for="member in transferCandidates" :key="member.studentId"
        :label="`${member.fullName} · ${member.studentCode}`" :value="member.studentId" />
    </el-select>
    <template #footer>
      <el-button :disabled="membershipBusy !== null" @click="transferDialogOpen = false">Hủy</el-button>
      <el-button type="primary" :loading="membershipBusy === 'transfer'"
        :disabled="!newLeaderStudentId || membershipBusy !== null" @click="transferLeader">Xác nhận chuyển quyền</el-button>
    </template>
  </el-dialog>
</div></template>
<style scoped>.mb,.section{margin-top:16px}.management-card{padding:20px}.management-tabs{margin-top:12px}.title-row,.toolbar{display:flex;gap:12px;align-items:center;justify-content:space-between}.toolbar{max-width:520px;margin:12px 0}.group-info{margin:16px 0}.membership-actions,.start-actions{display:flex;gap:10px;justify-content:flex-end;margin:0 0 16px}.leader-select{width:100%;margin-top:10px}.el-pagination{margin-top:14px;justify-content:flex-end}.progress-timeline{padding:8px 0 0 4px}.progress-content{margin:8px 0 0;white-space:pre-wrap}@media (max-width:767px){.management-card{padding:12px}.management-tabs :deep(.el-tabs__item){padding:0 12px}}</style>
