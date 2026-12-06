<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { lecturerApi } from '@/api/lecturer'
import { toApiError } from '@/api/errors'
import type {
  LecturerClassDto, LecturerGroupDto, RequestDto, RequestStatus, RequestType,
} from '@/api/types'
import {
  CLOSED_REASON_LABELS, DIFFICULTY_LABELS, REQUEST_STATUS_LABELS, REQUEST_STATUS_TAG, REQUEST_TYPE_LABELS,
  TOPIC_REGISTRATION_STATUS_LABELS, formatDateTime,
} from '@/utils/labels'
import { notifyError } from '@/utils/notify'
import EmptyState from '@/components/EmptyState.vue'
import { validateTopicDates, type TopicFormValues } from '@/utils/topics'
import { buildApproveRequestPayload, canApproveRequest, canRejectRequest, proposalFieldName } from '@/utils/requestApproval'

const props = defineProps<{ cls: LecturerClassDto; version: number }>()
const emit = defineEmits<{ changed: [] }>()

const groups = ref<LecturerGroupDto[]>([])
const rows = ref<RequestDto[]>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const busy = ref(false)
// Mặc định chỉ hiện yêu cầu đang chờ: đó là việc giảng viên cần xử lý.
const query = reactive({ page: 1, pageSize: 10, keyword: '', groupId: undefined as number | undefined,
  type: '' as '' | RequestType, status: 'PENDING' as '' | RequestStatus })
let seq = 0

async function load() {
  const my = ++seq
  loading.value = true
  loadError.value = null
  try {
    const [g, r] = await Promise.all([
      lecturerApi.listGroups(props.cls.id),
      lecturerApi.listRequests(props.cls.id, {
        page: query.page, pageSize: query.pageSize, keyword: query.keyword.trim() || undefined,
        groupId: query.groupId, type: query.type || undefined, status: query.status || undefined,
      }),
    ])
    if (my !== seq) return
    groups.value = g
    rows.value = r.items
    total.value = r.total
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
watch(() => [props.cls.id, props.version], load, { immediate: true })

const asRow = (r: unknown) => r as RequestDto

// ---------- Xem chi tiết ----------
const detail = ref<RequestDto | null>(null)

// ---------- Duyệt ----------
const approveFor = ref<RequestDto | null>(null)
const note = ref('')
const emptyProposal = (): TopicFormValues => ({
  code: '', title: '', description: '', objective: '', requirements: '', expectedOutput: '', technologies: '', field: '',
  difficulty: 'MEDIUM', supervisorLecturerId: null, maxMember: null,
  registrationStart: null, registrationEnd: null, registrationStatus: null,
})
const edited = reactive<TopicFormValues>(emptyProposal())
const formRef = ref<FormInstance>()
const serverErrors = reactive<Record<string, string>>({})
const proposalGroup = computed(() => groups.value.find((group) => group.id === approveFor.value?.lecturerGroupId))
const supervisorOptions = computed(() => proposalGroup.value?.members ?? [])
const proposalMaxMemberMin = computed(() => Math.max(props.cls.minGroupSize, approveFor.value?.members.length ?? 0))
const rules: FormRules<TopicFormValues> = {
  code: [{ required: true, whitespace: true, message: 'Vui lòng nhập mã chủ đề.', trigger: 'blur' }],
  title: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên chủ đề.', trigger: 'blur' }],
  description: [{ required: true, whitespace: true, message: 'Vui lòng nhập mô tả chủ đề.', trigger: 'blur' }],
  objective: [{ required: true, whitespace: true, message: 'Vui lòng nhập mục tiêu chủ đề.', trigger: 'blur' }],
  supervisorLecturerId: [{ required: true, message: 'Vui lòng chọn giảng viên hướng dẫn.', trigger: 'change' }],
  maxMember: [{ required: true, message: 'Vui lòng nhập số thành viên tối đa.', trigger: 'change' }],
  registrationStatus: [{ required: true, message: 'Vui lòng chọn trạng thái đăng ký.', trigger: 'change' }],
}

function openApprove(r: RequestDto) {
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  note.value = ''
  Object.assign(edited, emptyProposal(), {
    title: r.proposedTitle ?? '', description: r.proposedDescription ?? '', requirements: '', expectedOutput: '',
    technologies: r.proposedTechnologies ?? '', field: r.proposedField ?? '', difficulty: r.proposedDifficulty ?? 'MEDIUM',
  })
  approveFor.value = r
}

const approveHint = computed(() => {
  const r = approveFor.value
  if (!r) return ''
  return r.type === 'PROPOSAL'
    ? `Khi duyệt, hệ thống tạo chủ đề chính thức (đã công bố) và giao ngay cho nhóm "${r.studentGroupName}". Bạn có thể chỉnh nội dung bên dưới trước khi duyệt.`
    : `Nhóm "${r.studentGroupName}" sẽ được giao chủ đề "${r.topicTitle}". Các yêu cầu khác đang chờ của chủ đề này sẽ bị từ chối tự động.`
})

async function approve() {
  const r = approveFor.value
  if (!r || busy.value) return
  if (r.type === 'PROPOSAL' && formRef.value && !(await formRef.value.validate().catch(() => false))) return
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  if (r.type === 'PROPOSAL') {
    const dateError = validateTopicDates(edited.registrationStart, edited.registrationEnd)
    if (dateError) {
      serverErrors.registrationEnd = dateError
      return
    }
  }
  const body = buildApproveRequestPayload(r.type, note.value, edited)

  busy.value = true
  try {
    const res = await lecturerApi.approve(r.id, body)
    approveFor.value = null
    ElMessage.success(res.autoRejectedRequests > 0
      ? `Đã duyệt yêu cầu. ${res.autoRejectedRequests} yêu cầu khác của cùng chủ đề đã bị từ chối tự động.`
      : 'Đã duyệt yêu cầu.')
    emit('changed')
  } catch (e) {
    const err = toApiError(e)
    for (const [f, msgs] of Object.entries(err.fieldErrors)) serverErrors[proposalFieldName(f)] = msgs.join(' ')
    if (err.handled) return
    ElMessage.error(err.message)
    // Yêu cầu đã bị xử lý bởi người khác hoặc chủ đề đã đổi trạng thái: tải lại để thấy tình trạng mới.
    if (err.status === 409) {
      approveFor.value = null
      await load()
      emit('changed')
    }
  } finally {
    busy.value = false
  }
}

// ---------- Từ chối ----------
const rejectFor = ref<RequestDto | null>(null)
const reason = ref('')
const reasonError = ref('')

function openReject(r: RequestDto) {
  reason.value = ''
  reasonError.value = ''
  rejectFor.value = r
}

async function reject() {
  const r = rejectFor.value
  if (!r || busy.value) return
  if (!reason.value.trim()) {
    reasonError.value = 'Vui lòng nhập lý do từ chối.'
    return
  }
  busy.value = true
  try {
    await lecturerApi.reject(r.id, reason.value.trim())
    rejectFor.value = null
    ElMessage.success('Đã từ chối yêu cầu.')
    emit('changed')
  } catch (e) {
    const err = notifyError(e)
    if (err.status === 409) {
      rejectFor.value = null
      emit('changed')
    }
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div>
    <div class="toolbar">
      <el-input v-model="query.keyword" clearable class="toolbar__search" placeholder="Tìm theo nhóm SV hoặc tên chủ đề"
        @keyup.enter="search" @clear="search" />
      <el-select v-model="query.status" clearable placeholder="Tất cả trạng thái" class="toolbar__sel" @change="search">
        <el-option v-for="(label, key) in REQUEST_STATUS_LABELS" :key="key" :label="label" :value="key" />
      </el-select>
      <el-select v-model="query.type" clearable placeholder="Loại yêu cầu" class="toolbar__sel" @change="search">
        <el-option v-for="(label, key) in REQUEST_TYPE_LABELS" :key="key" :label="label" :value="key" />
      </el-select>
      <el-select v-model="query.groupId" clearable placeholder="Nhóm GV nhận" class="toolbar__sel" @change="search">
        <el-option v-for="g in groups" :key="g.id" :label="g.name" :value="g.id" />
      </el-select>
      <el-button @click="search">Tìm kiếm</el-button>
    </div>
    <p class="text-muted note">
      Quyền duyệt theo quy định của lớp. Bạn chỉ thấy yêu cầu gửi tới nhóm giảng viên của mình
      <template v-if="cls.isMainLecturer">(giảng viên phụ trách chính thấy toàn lớp)</template>.
    </p>

    <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
      <el-button size="small" @click="load">Thử lại</el-button>
    </el-alert>

    <div class="table-wrap">
      <el-table v-loading="loading" :data="rows" row-key="id" stripe>
        <template #empty>
          <EmptyState v-if="!loadError" :title="query.status === 'PENDING' && !query.keyword && !query.type && !query.groupId ? 'Không có yêu cầu nào đang chờ duyệt' : 'Không có yêu cầu phù hợp'" />
        </template>
        <el-table-column label="Nhóm sinh viên" min-width="170">
          <template #default="{ row }">
            <strong>{{ row.studentGroupName }}</strong>
            <div class="text-muted sub">{{ row.members.length }} thành viên</div>
          </template>
        </el-table-column>
        <el-table-column label="Yêu cầu" min-width="260">
          <template #default="{ row }">
            <el-tag :type="row.type === 'PROPOSAL' ? 'warning' : 'primary'" size="small" effect="plain">{{ REQUEST_TYPE_LABELS[row.type as RequestType] }}</el-tag>
            <div>{{ row.type === 'PROPOSAL' ? row.proposedTitle : row.topicTitle }}</div>
          </template>
        </el-table-column>
        <el-table-column prop="lecturerGroupName" label="Nhóm GV" min-width="120" />
        <el-table-column label="Gửi lúc" width="140"><template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template></el-table-column>
        <el-table-column label="Trạng thái" min-width="150">
          <template #default="{ row }">
            <el-tag :type="REQUEST_STATUS_TAG[row.status as RequestStatus]" effect="light">{{ REQUEST_STATUS_LABELS[row.status as RequestStatus] }}</el-tag>
            <div v-if="row.closedReason && row.closedReason !== 'REVIEWED'" class="text-muted sub">{{ CLOSED_REASON_LABELS[row.closedReason as keyof typeof CLOSED_REASON_LABELS] }}</div>
          </template>
        </el-table-column>
        <el-table-column label="Thao tác" width="210" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" @click="detail = asRow(row)">Chi tiết</el-button>
            <el-button v-if="canApproveRequest(asRow(row))" link type="success" :disabled="busy" @click="openApprove(asRow(row))">Duyệt</el-button>
            <el-button v-if="canRejectRequest(asRow(row))" link type="danger" :disabled="busy" @click="openReject(asRow(row))">Từ chối</el-button>
          </template>
        </el-table-column>
      </el-table>
    </div>

    <el-pagination v-if="total > 0" v-model:current-page="query.page" v-model:page-size="query.pageSize" class="pager" background
      layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="total" @current-change="load" @size-change="search" />

    <!-- Chi tiết -->
    <el-dialog :model-value="!!detail" title="Chi tiết yêu cầu" width="680px" align-center @close="detail = null">
      <template v-if="detail">
        <el-descriptions :column="1" border size="small">
          <el-descriptions-item label="Loại">{{ REQUEST_TYPE_LABELS[detail.type] }}</el-descriptions-item>
          <el-descriptions-item label="Nhóm sinh viên">{{ detail.studentGroupName }}</el-descriptions-item>
          <el-descriptions-item label="Thành viên">
            <div v-for="m in detail.members" :key="m.studentId">{{ m.fullName }} ({{ m.studentCode }})<el-tag v-if="m.isLeader" size="small" class="ml">Trưởng nhóm</el-tag></div>
          </el-descriptions-item>
          <el-descriptions-item label="Gửi tới nhóm GV">{{ detail.lecturerGroupName }}</el-descriptions-item>
          <template v-if="detail.type === 'REGISTER'">
            <el-descriptions-item label="Chủ đề đăng ký">{{ detail.topicTitle }}</el-descriptions-item>
          </template>
          <template v-else>
            <el-descriptions-item label="Tên đề xuất">{{ detail.proposedTitle }}</el-descriptions-item>
            <el-descriptions-item label="Mô tả"><span class="pre">{{ detail.proposedDescription ?? '—' }}</span></el-descriptions-item>
            <el-descriptions-item label="Công nghệ">{{ detail.proposedTechnologies ?? '—' }}</el-descriptions-item>
            <el-descriptions-item label="Lĩnh vực">{{ detail.proposedField ?? '—' }}</el-descriptions-item>
            <el-descriptions-item label="Độ khó">{{ detail.proposedDifficulty ? DIFFICULTY_LABELS[detail.proposedDifficulty] : '—' }}</el-descriptions-item>
          </template>
          <el-descriptions-item label="Ghi chú của sinh viên"><span class="pre">{{ detail.studentNote ?? '—' }}</span></el-descriptions-item>
          <el-descriptions-item label="Người gửi">{{ detail.submittedByName }} · {{ formatDateTime(detail.createdAt) }}</el-descriptions-item>
          <el-descriptions-item label="Kết quả">
            <el-tag :type="REQUEST_STATUS_TAG[detail.status]" effect="light">{{ REQUEST_STATUS_LABELS[detail.status] }}</el-tag>
            <span v-if="detail.closedReason" class="ml text-muted">{{ CLOSED_REASON_LABELS[detail.closedReason] }}</span>
          </el-descriptions-item>
          <el-descriptions-item v-if="detail.reviewedByName" label="Người xử lý">{{ detail.reviewedByName }} · {{ formatDateTime(detail.closedAt) }}</el-descriptions-item>
          <el-descriptions-item v-if="detail.reviewNote" label="Ghi chú / lý do"><span class="pre">{{ detail.reviewNote }}</span></el-descriptions-item>
        </el-descriptions>
      </template>
      <template #footer>
        <el-button @click="detail = null">Đóng</el-button>
        <el-button v-if="detail && canRejectRequest(detail)" type="danger" plain @click="openReject(detail!); detail = null">Từ chối</el-button>
        <el-button v-if="detail && canApproveRequest(detail)" type="success" @click="openApprove(detail!); detail = null">Duyệt</el-button>
      </template>
    </el-dialog>

    <!-- Duyệt -->
    <el-dialog :model-value="!!approveFor" :title="approveFor?.type === 'PROPOSAL' ? 'Duyệt đề xuất chủ đề' : 'Duyệt đăng ký chủ đề'" width="820px"
      :close-on-click-modal="false" align-center @close="approveFor = null">
      <template v-if="approveFor">
        <el-alert type="info" show-icon :closable="false" class="mb" :title="approveHint" />
        <el-form ref="formRef" :model="edited" :rules="rules" label-position="top" :disabled="busy" @submit.prevent="approve">
          <template v-if="approveFor.type === 'PROPOSAL'">
            <el-alert v-if="serverErrors.topic" type="error" show-icon :closable="false" class="mb" :title="serverErrors.topic" />
            <section class="proposal-reference">
              <strong>Nội dung sinh viên đề xuất</strong>
              <el-descriptions :column="2" border size="small" class="proposal-reference__content">
                <el-descriptions-item label="Tên" :span="2">{{ approveFor.proposedTitle ?? '—' }}</el-descriptions-item>
                <el-descriptions-item label="Mô tả" :span="2"><span class="pre">{{ approveFor.proposedDescription ?? '—' }}</span></el-descriptions-item>
                <el-descriptions-item label="Công nghệ">{{ approveFor.proposedTechnologies ?? '—' }}</el-descriptions-item>
                <el-descriptions-item label="Lĩnh vực">{{ approveFor.proposedField ?? '—' }}</el-descriptions-item>
                <el-descriptions-item label="Độ khó">{{ approveFor.proposedDifficulty ? DIFFICULTY_LABELS[approveFor.proposedDifficulty] : '—' }}</el-descriptions-item>
                <el-descriptions-item label="Ghi chú"><span class="pre">{{ approveFor.studentNote ?? '—' }}</span></el-descriptions-item>
              </el-descriptions>
            </section>
            <el-alert v-if="!proposalGroup" type="error" show-icon :closable="false" class="mb"
              title="Không tải được nhóm giảng viên nhận đề xuất. Hãy tải lại danh sách trước khi duyệt.">
              <el-button size="small" @click="load">Thử lại</el-button>
            </el-alert>
            <div class="grid2">
              <el-form-item label="Mã chủ đề" prop="code" :error="serverErrors.code">
                <el-input v-model="edited.code" maxlength="50" show-word-limit placeholder="VD: CDTN-001" @blur="edited.code = edited.code.trim().toUpperCase()" />
              </el-form-item>
              <el-form-item label="Giảng viên hướng dẫn" prop="supervisorLecturerId" :error="serverErrors.supervisorLecturerId">
                <el-select v-model="edited.supervisorLecturerId" filterable placeholder="Chọn giảng viên thuộc nhóm" style="width: 100%">
                  <el-option v-for="member in supervisorOptions" :key="member.lecturerId" :value="member.lecturerId"
                    :label="`${member.fullName} · ${member.lecturerCode}`" />
                </el-select>
                <div v-if="proposalGroup && supervisorOptions.length === 0" class="form-hint">Nhóm chưa có giảng viên để chọn.</div>
              </el-form-item>
            </div>
            <el-form-item label="Tên chủ đề" prop="title" :error="serverErrors.title"><el-input v-model="edited.title" maxlength="300" show-word-limit /></el-form-item>
            <el-form-item label="Mô tả" prop="description" :error="serverErrors.description"><el-input v-model="edited.description" type="textarea" :rows="4" maxlength="8000" /></el-form-item>
            <el-form-item label="Mục tiêu" prop="objective" :error="serverErrors.objective"><el-input v-model="edited.objective" type="textarea" :rows="3" maxlength="8000" /></el-form-item>
            <el-form-item label="Yêu cầu đối với sinh viên"><el-input v-model="edited.requirements" type="textarea" :rows="2" maxlength="8000" /></el-form-item>
            <el-form-item label="Sản phẩm dự kiến"><el-input v-model="edited.expectedOutput" type="textarea" :rows="2" maxlength="8000" /></el-form-item>
            <div class="grid3">
              <el-form-item label="Công nghệ"><el-input v-model="edited.technologies" maxlength="500" /></el-form-item>
              <el-form-item label="Lĩnh vực"><el-input v-model="edited.field" maxlength="150" /></el-form-item>
              <el-form-item label="Độ khó"><el-select v-model="edited.difficulty" style="width: 100%"><el-option v-for="(label, key) in DIFFICULTY_LABELS" :key="key" :label="label" :value="key" /></el-select></el-form-item>
            </div>
            <div class="grid2">
              <el-form-item :label="`Số thành viên tối đa (${cls.minGroupSize}–${cls.maxGroupSize})`" prop="maxMember" :error="serverErrors.maxMember">
                <el-input-number v-model="edited.maxMember" :min="proposalMaxMemberMin" :max="cls.maxGroupSize" style="width: 100%" />
                <div class="form-hint">Nhóm đề xuất hiện có {{ approveFor.members.length }} thành viên; backend sẽ kiểm tra lại khi duyệt.</div>
              </el-form-item>
              <el-form-item label="Trạng thái đăng ký" prop="registrationStatus" :error="serverErrors.registrationStatus">
                <el-select v-model="edited.registrationStatus" placeholder="Chọn trạng thái" style="width: 100%">
                  <el-option v-for="(label, key) in TOPIC_REGISTRATION_STATUS_LABELS" :key="key" :value="key" :label="label" />
                </el-select>
              </el-form-item>
            </div>
            <p class="form-hint">Để trống một hoặc cả hai mốc để kế thừa mốc tương ứng của lớp. Thời gian nhập theo giờ máy và được gửi lên dạng UTC.</p>
            <div class="grid2">
              <el-form-item label="Bắt đầu đăng ký (tùy chọn)" :error="serverErrors.registrationStart">
                <el-date-picker v-model="edited.registrationStart" type="datetime" format="DD/MM/YYYY HH:mm" placeholder="Kế thừa từ lớp" style="width: 100%" />
              </el-form-item>
              <el-form-item label="Kết thúc đăng ký (tùy chọn)" :error="serverErrors.registrationEnd">
                <el-date-picker v-model="edited.registrationEnd" type="datetime" format="DD/MM/YYYY HH:mm" placeholder="Kế thừa từ lớp" style="width: 100%" />
              </el-form-item>
            </div>
          </template>
          <el-form-item label="Ghi chú cho sinh viên (không bắt buộc)"><el-input v-model="note" type="textarea" :rows="2" maxlength="1000" /></el-form-item>
        </el-form>
      </template>
      <template #footer>
        <el-button :disabled="busy" @click="approveFor = null">Hủy</el-button>
        <el-button type="success" :loading="busy" @click="approve">Xác nhận duyệt</el-button>
      </template>
    </el-dialog>

    <!-- Từ chối -->
    <el-dialog :model-value="!!rejectFor" title="Từ chối yêu cầu" width="520px" :close-on-click-modal="false" align-center @close="rejectFor = null">
      <p v-if="rejectFor" class="text-muted">Nhóm "{{ rejectFor.studentGroupName }}" sẽ nhận được lý do này qua thông báo.</p>
      <el-form label-position="top" @submit.prevent="reject">
        <el-form-item label="Lý do từ chối" required :error="reasonError">
          <el-input v-model="reason" type="textarea" :rows="3" maxlength="1000" show-word-limit :disabled="busy" @input="reasonError = ''" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button :disabled="busy" @click="rejectFor = null">Hủy</el-button>
        <el-button type="danger" :loading="busy" @click="reject">Từ chối</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 12px; }
.toolbar__search { flex: 1 1 240px; max-width: 320px; }
.toolbar__sel { width: 160px; }
.note { font-size: 13px; margin: 0 0 12px; }
.table-wrap { overflow-x: auto; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.sub { font-size: 12px; }
.ml { margin-left: 8px; }
.mb { margin-bottom: 16px; }
.pre { white-space: pre-wrap; }
.grid3 { display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 0 16px; }
.grid2 { display: grid; grid-template-columns: 1fr 1fr; gap: 0 16px; }
.form-hint { color: var(--el-text-color-secondary); font-size: 12px; margin: -4px 0 12px; }
.proposal-reference { margin-bottom: 16px; }
.proposal-reference__content { margin-top: 8px; }
@media (max-width: 767px) { .grid2, .grid3 { grid-template-columns: 1fr; } .toolbar__sel { width: 100%; } }
</style>
