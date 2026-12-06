<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Search } from '@element-plus/icons-vue'
import { lecturerApi } from '@/api/lecturer'
import { toApiError } from '@/api/errors'
import type { LecturerClassDto, LecturerGroupDto, TopicDifficulty, TopicDto, TopicRegistrationStatus, TopicStatus } from '@/api/types'
import { DIFFICULTY_LABELS, TOPIC_REGISTRATION_STATUS_LABELS, TOPIC_REGISTRATION_STATUS_TAG, TOPIC_STATUS_LABELS, TOPIC_STATUS_TAG, formatDateTime } from '@/utils/labels'
import { notifyError } from '@/utils/notify'
import EmptyState from '@/components/EmptyState.vue'
import { canEditTopicsInGroup, parseOptionalDate, toTopicPayload, validateTopicDates, type TopicFormValues } from '@/utils/topics'

const props = defineProps<{ cls: LecturerClassDto; version: number }>()
const emit = defineEmits<{ changed: [] }>()

const groups = ref<LecturerGroupDto[]>([])
const rows = ref<TopicDto[]>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const busy = ref(false)
const query = reactive({
  page: 1, pageSize: 10, keyword: '',
  groupId: undefined as number | undefined, status: '' as '' | TopicStatus, difficulty: '' as '' | TopicDifficulty,
})
let seq = 0

/** Capability do backend tính từ cùng ClassAccess với mutation; thiếu trường thì mặc định không cấp quyền. */
const writableGroups = computed(() => groups.value.filter(canEditTopicsInGroup))
const canCreate = computed(() => writableGroups.value.length > 0)

async function load() {
  const my = ++seq
  loading.value = true
  loadError.value = null
  try {
    const [g, t] = await Promise.all([
      lecturerApi.listGroups(props.cls.id),
      lecturerApi.listTopics(props.cls.id, {
        page: query.page, pageSize: query.pageSize, keyword: query.keyword.trim() || undefined,
        groupId: query.groupId, status: query.status || undefined, difficulty: query.difficulty || undefined,
      }),
    ])
    if (my !== seq) return
    groups.value = g
    rows.value = t.items
    total.value = t.total
  } catch (e) {
    if (my === seq) {
      const error = toApiError(e)
      groups.value = []
      rows.value = []
      total.value = 0
      loadError.value = error.message
      if (error.status === 403 || error.status === 404) emit('changed')
    }
  } finally {
    if (my === seq) loading.value = false
  }
}
function search() {
  query.page = 1
  void load()
}
watch(() => [props.cls.id, props.version], () => {
  seq++
  groups.value = []
  rows.value = []
  total.value = 0
  void load()
}, { immediate: true })

async function confirm(message: string, title: string, ok: string) {
  try {
    await ElMessageBox.confirm(message, title, { type: 'warning', confirmButtonText: ok, cancelButtonText: 'Hủy' })
    return true
  } catch {
    return false
  }
}

// ---------- Tạo / sửa ----------
interface Form extends TopicFormValues {
  groupId: number | null
}
const emptyForm = (): Form => ({
  groupId: null, code: '', title: '', description: '', objective: '', requirements: '', expectedOutput: '',
  technologies: '', field: '', difficulty: 'MEDIUM', supervisorLecturerId: null, maxMember: null,
  registrationStart: null, registrationEnd: null, registrationStatus: null,
})

const formOpen = ref(false)
const editing = ref<TopicDto | null>(null)
const form = reactive<Form>(emptyForm())
const formRef = ref<FormInstance>()
const serverErrors = reactive<Record<string, string>>({})
const supervisorOptions = computed(() => groups.value.find((g) => g.id === form.groupId)?.members ?? [])
const supervisorLookupError = computed(() => form.groupId && !groups.value.some((g) => g.id === form.groupId)
  ? 'Không tải được danh sách giảng viên của nhóm. Hãy tải lại dữ liệu.' : null)
const rules = computed<FormRules<Form>>(() => ({
  groupId: editing.value ? [] : [{ required: true, message: 'Vui lòng chọn nhóm giảng viên.', trigger: 'change' }],
  code: [{ required: true, whitespace: true, message: 'Vui lòng nhập mã chủ đề.', trigger: 'blur' }],
  title: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên chủ đề.', trigger: 'blur' }],
  description: [{ required: true, whitespace: true, message: 'Vui lòng nhập mô tả chủ đề.', trigger: 'blur' }],
  objective: [{ required: true, whitespace: true, message: 'Vui lòng nhập mục tiêu chủ đề.', trigger: 'blur' }],
  supervisorLecturerId: [{ required: true, message: 'Vui lòng chọn giảng viên hướng dẫn.', trigger: 'change' }],
  maxMember: [{ required: true, message: 'Vui lòng nhập số thành viên tối đa.', trigger: 'change' }],
  registrationStatus: [{ required: true, message: 'Vui lòng chọn trạng thái đăng ký.', trigger: 'change' }],
}))

function openForm(t?: TopicDto) {
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  editing.value = t ?? null
  Object.assign(form, t
    ? {
        groupId: t.lecturerGroupId, title: t.title, description: t.description, requirements: t.requirements ?? '',
        code: t.code ?? '', objective: t.objective ?? '', expectedOutput: t.expectedOutput ?? '', technologies: t.technologies ?? '',
        field: t.field ?? '', difficulty: t.difficulty, supervisorLecturerId: t.supervisorLecturerId,
        maxMember: t.maxMember, registrationStart: parseOptionalDate(t.registrationStart),
        registrationEnd: parseOptionalDate(t.registrationEnd), registrationStatus: t.registrationStatus,
      }
    : { ...emptyForm(), groupId: writableGroups.value.length === 1 ? writableGroups.value[0]!.id : null })
  formOpen.value = true
}

function groupChanged() {
  form.supervisorLecturerId = null
  delete serverErrors.supervisorLecturerId
}

async function saveForm() {
  if (busy.value || !formRef.value || !(await formRef.value.validate().catch(() => false))) return
  const dateError = validateTopicDates(form.registrationStart, form.registrationEnd)
  if (dateError) {
    serverErrors.registrationEnd = dateError
    return
  }
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  const payload = toTopicPayload(form)
  busy.value = true
  try {
    if (editing.value) await lecturerApi.updateTopic(editing.value.id, payload)
    else await lecturerApi.createTopic(form.groupId!, payload)
    formOpen.value = false
    ElMessage.success(editing.value ? 'Đã cập nhật chủ đề.' : 'Đã tạo chủ đề (nháp). Hãy công bố để sinh viên nhìn thấy.')
    emit('changed')
  } catch (e) {
    const err = toApiError(e)
    const fields = Object.entries(err.fieldErrors)
    if (fields.length === 0 || err.status !== 409 && err.status !== 400) notifyError(err)
    for (const [f, msgs] of fields) serverErrors[f] = msgs.join(' ')
    if (err.status === 403 || err.status === 404) {
      formOpen.value = false
      groups.value = []
      rows.value = []
      emit('changed')
    }
    if (err.status === 409) void load()
  } finally {
    busy.value = false
  }
}

// ---------- Công bố / ẩn / xóa ----------
async function setStatus(t: TopicDto, status: TopicStatus) {
  if (status === 'HIDDEN') {
    const warn = t.pendingRequestCount > 0 ? ` ${t.pendingRequestCount} yêu cầu đăng ký đang chờ sẽ bị từ chối tự động và sinh viên được thông báo.` : ''
    if (!(await confirm(`Ẩn chủ đề "${t.title}"? Sinh viên sẽ không nhìn thấy chủ đề này.${warn}`, 'Ẩn chủ đề', 'Ẩn'))) return
  }
  if (busy.value) return
  busy.value = true
  try {
    const r = await lecturerApi.setTopicStatus(t.id, status)
    ElMessage.success(status === 'PUBLISHED' ? 'Đã công bố chủ đề.' : r.rejectedRequests > 0 ? `Đã ẩn chủ đề và từ chối ${r.rejectedRequests} yêu cầu đang chờ.` : 'Đã ẩn chủ đề.')
    emit('changed')
  } catch (e) {
    const error = notifyError(e)
    if (error.status === 403 || error.status === 404) {
      groups.value = []
      rows.value = []
      emit('changed')
    } else if (error.status === 409) void load()
  } finally {
    busy.value = false
  }
}

async function remove(t: TopicDto) {
  if (!(await confirm(`Xóa chủ đề "${t.title}"? Chỉ xóa được khi chưa có yêu cầu hoặc lịch sử thực hiện.`, 'Xóa chủ đề', 'Xóa'))) return
  if (busy.value) return
  busy.value = true
  try {
    await lecturerApi.deleteTopic(t.id)
    ElMessage.success('Đã xóa chủ đề.')
    emit('changed')
  } catch (e) {
    const error = notifyError(e)
    if (error.status === 403 || error.status === 404) {
      groups.value = []
      rows.value = []
      emit('changed')
    } else if (error.status === 409) void load()
  } finally {
    busy.value = false
  }
}

const editWarning = computed(() =>
  editing.value?.activeStudentGroupName
    ? `Chủ đề đang được nhóm "${editing.value.activeStudentGroupName}" thực hiện. Khi lưu, các thành viên nhóm sẽ được thông báo.`
    : '')

const detail = ref<TopicDto | null>(null)
const asRow = (r: unknown) => r as TopicDto
watch(() => props.cls.id, () => {
  formOpen.value = false
  detail.value = null
})
</script>

<template>
  <div>
    <div class="toolbar">
      <el-input v-model="query.keyword" clearable :prefix-icon="Search" class="toolbar__search" placeholder="Tìm theo tên, công nghệ, lĩnh vực"
        @keyup.enter="search" @clear="search" />
      <el-select v-model="query.groupId" clearable placeholder="Tất cả nhóm GV" class="toolbar__sel" @change="search">
        <el-option v-for="g in groups" :key="g.id" :label="g.name" :value="g.id" />
      </el-select>
      <el-select v-model="query.status" clearable placeholder="Trạng thái" class="toolbar__sel" @change="search">
        <el-option v-for="(label, key) in TOPIC_STATUS_LABELS" :key="key" :label="label" :value="key" />
      </el-select>
      <el-select v-model="query.difficulty" clearable placeholder="Độ khó" class="toolbar__sel" @change="search">
        <el-option v-for="(label, key) in DIFFICULTY_LABELS" :key="key" :label="label" :value="key" />
      </el-select>
      <el-button @click="search">Tìm kiếm</el-button>
      <el-button v-if="canCreate" type="primary" :icon="Plus" class="toolbar__add" @click="openForm()">Tạo chủ đề</el-button>
    </div>
    <p v-if="!cls.isMainLecturer" class="text-muted note">Bạn chỉ thấy chủ đề của các nhóm giảng viên mà bạn thuộc về.</p>

    <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
      <el-button size="small" @click="load">Thử lại</el-button>
    </el-alert>

    <div class="table-wrap">
      <el-table v-loading="loading" :data="rows" row-key="id" stripe>
        <template #empty>
          <EmptyState v-if="!loadError" :title="query.keyword || query.groupId || query.status || query.difficulty ? 'Không có chủ đề phù hợp' : 'Chưa có chủ đề nào'"
            :description="canCreate && !query.keyword ? 'Bấm \'Tạo chủ đề\' để thêm chủ đề cho nhóm giảng viên.' : undefined" />
        </template>
        <el-table-column label="Chủ đề" min-width="260">
          <template #default="{ row }">
            <a class="link" @click="detail = asRow(row)">{{ row.code ? `${row.code} · ` : '' }}{{ row.title }}</a>
            <el-tag v-if="row.source === 'PROPOSAL'" size="small" type="warning" effect="plain" class="ml">SV đề xuất</el-tag>
            <el-tag v-if="row.requiresCompletion" size="small" type="danger" effect="plain" class="ml">Cần hoàn thiện thông tin</el-tag>
            <div v-if="row.technologies" class="text-muted sub">{{ row.technologies }}</div>
          </template>
        </el-table-column>
        <el-table-column prop="lecturerGroupName" label="Nhóm GV" min-width="130" />
        <el-table-column label="GV hướng dẫn" min-width="150"><template #default="{ row }">{{ row.supervisorLecturerName ?? 'Chưa cập nhật' }}</template></el-table-column>
        <el-table-column label="Đăng ký" width="130">
          <template #default="{ row }">
            <el-tag v-if="row.registrationStatus" :type="TOPIC_REGISTRATION_STATUS_TAG[row.registrationStatus as TopicRegistrationStatus]" effect="plain">
              {{ TOPIC_REGISTRATION_STATUS_LABELS[row.registrationStatus as TopicRegistrationStatus] }}
            </el-tag>
            <span v-else class="text-muted">Chưa cập nhật</span>
          </template>
        </el-table-column>
        <el-table-column label="Độ khó" width="110"><template #default="{ row }">{{ DIFFICULTY_LABELS[row.difficulty as TopicDifficulty] }}</template></el-table-column>
        <el-table-column label="Trạng thái" width="120">
          <template #default="{ row }"><el-tag :type="TOPIC_STATUS_TAG[row.status as TopicStatus]" effect="light">{{ TOPIC_STATUS_LABELS[row.status as TopicStatus] }}</el-tag></template>
        </el-table-column>
        <el-table-column label="Nhóm SV thực hiện" min-width="150">
          <template #default="{ row }">
            <el-tag v-if="row.activeStudentGroupName" type="success" effect="plain">{{ row.activeStudentGroupName }}</el-tag>
            <span v-else class="text-muted">Chưa có</span>
            <el-tag v-if="row.pendingRequestCount > 0" type="warning" size="small" class="ml">{{ row.pendingRequestCount }} chờ duyệt</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="Cập nhật" width="140"><template #default="{ row }">{{ formatDateTime(row.updatedAt) }}</template></el-table-column>
        <el-table-column label="Thao tác" width="230" fixed="right">
          <template #default="{ row }">
            <template v-if="row.canEdit">
              <el-button link type="primary" @click="openForm(asRow(row))">Sửa</el-button>
              <el-button v-if="row.status !== 'PUBLISHED'" link type="success" :disabled="busy || row.requiresCompletion"
                :title="row.requiresCompletion ? 'Hoàn thiện thông tin trước khi công bố.' : ''" @click="setStatus(asRow(row), 'PUBLISHED')">Công bố</el-button>
              <el-button v-else link type="warning" :disabled="busy" @click="setStatus(asRow(row), 'HIDDEN')">Ẩn</el-button>
              <el-button link type="danger" :disabled="busy" @click="remove(asRow(row))">Xóa</el-button>
            </template>
            <span v-else class="text-muted">Chỉ xem</span>
          </template>
        </el-table-column>
      </el-table>
    </div>

    <el-pagination v-if="total > 0" v-model:current-page="query.page" v-model:page-size="query.pageSize" class="pager" background
      layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="total" @current-change="load" @size-change="search" />

    <el-dialog v-model="formOpen" :title="editing ? 'Sửa chủ đề' : 'Tạo chủ đề'" width="680px" :close-on-click-modal="false" align-center>
      <el-alert v-if="editing?.activeStudentGroupName" type="warning" show-icon :closable="false" class="mb"
        :title="editWarning" />
      <el-alert v-if="editing?.requiresCompletion" type="warning" show-icon :closable="false" class="mb"
        title="Chủ đề cũ đang thiếu dữ liệu bắt buộc. Hãy hoàn thiện các trường còn trống trước khi lưu hoặc công bố." />
      <el-form ref="formRef" :model="form" :rules="rules" label-position="top" :disabled="busy" @submit.prevent="saveForm">
        <el-form-item v-if="!editing" label="Nhóm giảng viên" prop="groupId">
          <el-select v-model="form.groupId" placeholder="Chọn nhóm" style="width: 100%" @change="groupChanged">
            <el-option v-for="g in writableGroups" :key="g.id" :label="g.name" :value="g.id" />
          </el-select>
        </el-form-item>
        <el-alert v-if="supervisorLookupError" type="error" :closable="false" class="mb" :title="supervisorLookupError">
          <el-button size="small" @click="load">Thử lại</el-button>
        </el-alert>
        <div class="grid2">
          <el-form-item label="Mã chủ đề" prop="code" :error="serverErrors.code">
            <el-input v-model="form.code" maxlength="50" show-word-limit placeholder="VD: CDTN-001" @blur="form.code = form.code.trim().toUpperCase()" />
          </el-form-item>
          <el-form-item label="Giảng viên hướng dẫn" prop="supervisorLecturerId" :error="serverErrors.supervisorLecturerId">
            <el-select v-model="form.supervisorLecturerId" filterable placeholder="Chọn giảng viên thuộc nhóm" style="width: 100%" :loading="loading">
              <el-option v-for="member in supervisorOptions" :key="member.lecturerId" :value="member.lecturerId"
                :label="`${member.fullName} · ${member.lecturerCode}`" />
            </el-select>
            <div v-if="form.groupId && supervisorOptions.length === 0 && !loading" class="form-hint">Nhóm chưa có giảng viên để chọn.</div>
          </el-form-item>
        </div>
        <el-form-item label="Tên chủ đề" prop="title" :error="serverErrors.title"><el-input v-model="form.title" maxlength="300" show-word-limit /></el-form-item>
        <el-form-item label="Mô tả" prop="description" :error="serverErrors.description"><el-input v-model="form.description" type="textarea" :rows="4" maxlength="8000" /></el-form-item>
        <el-form-item label="Mục tiêu" prop="objective" :error="serverErrors.objective"><el-input v-model="form.objective" type="textarea" :rows="3" maxlength="8000" /></el-form-item>
        <el-form-item label="Yêu cầu đối với sinh viên"><el-input v-model="form.requirements" type="textarea" :rows="2" maxlength="8000" /></el-form-item>
        <el-form-item label="Sản phẩm dự kiến"><el-input v-model="form.expectedOutput" type="textarea" :rows="2" maxlength="8000" /></el-form-item>
        <div class="grid3">
          <el-form-item label="Công nghệ"><el-input v-model="form.technologies" maxlength="500" placeholder="VD: Vue, ASP.NET Core" /></el-form-item>
          <el-form-item label="Lĩnh vực"><el-input v-model="form.field" maxlength="150" /></el-form-item>
          <el-form-item label="Độ khó">
            <el-select v-model="form.difficulty" style="width: 100%"><el-option v-for="(label, key) in DIFFICULTY_LABELS" :key="key" :label="label" :value="key" /></el-select>
          </el-form-item>
        </div>
        <div class="grid2">
          <el-form-item :label="`Số thành viên tối đa (${cls.minGroupSize}–${cls.maxGroupSize})`" prop="maxMember" :error="serverErrors.maxMember">
            <el-input-number v-model="form.maxMember" :min="cls.minGroupSize" :max="cls.maxGroupSize" style="width: 100%" />
          </el-form-item>
          <el-form-item label="Trạng thái đăng ký" prop="registrationStatus" :error="serverErrors.registrationStatus">
            <el-select v-model="form.registrationStatus" placeholder="Chọn trạng thái" style="width: 100%">
              <el-option v-for="(label, key) in TOPIC_REGISTRATION_STATUS_LABELS" :key="key" :value="key" :label="label" />
            </el-select>
          </el-form-item>
        </div>
        <p class="form-hint">Để trống một hoặc cả hai mốc để kế thừa mốc tương ứng của lớp. Thời gian nhập theo giờ máy của bạn và được gửi lên dạng UTC.</p>
        <div class="grid2">
          <el-form-item label="Bắt đầu đăng ký (tùy chọn)" :error="serverErrors.registrationStart">
            <el-date-picker v-model="form.registrationStart" type="datetime" format="DD/MM/YYYY HH:mm" placeholder="Kế thừa từ lớp" style="width: 100%" />
          </el-form-item>
          <el-form-item label="Kết thúc đăng ký (tùy chọn)" :error="serverErrors.registrationEnd">
            <el-date-picker v-model="form.registrationEnd" type="datetime" format="DD/MM/YYYY HH:mm" placeholder="Kế thừa từ lớp" style="width: 100%" />
          </el-form-item>
        </div>
      </el-form>
      <template #footer>
        <el-button :disabled="busy" @click="formOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="busy" @click="saveForm">Lưu</el-button>
      </template>
    </el-dialog>

    <el-dialog :model-value="!!detail" :title="detail?.title" width="640px" align-center @close="detail = null">
      <el-descriptions v-if="detail" :column="1" border size="small">
        <el-descriptions-item label="Mã chủ đề">{{ detail.code ?? 'Chưa cập nhật' }}</el-descriptions-item>
        <el-descriptions-item label="Trạng thái hiển thị"><el-tag :type="TOPIC_STATUS_TAG[detail.status]">{{ TOPIC_STATUS_LABELS[detail.status] }}</el-tag></el-descriptions-item>
        <el-descriptions-item label="Trạng thái đăng ký">
          <el-tag v-if="detail.registrationStatus" :type="TOPIC_REGISTRATION_STATUS_TAG[detail.registrationStatus]" effect="plain">{{ TOPIC_REGISTRATION_STATUS_LABELS[detail.registrationStatus] }}</el-tag>
          <span v-else>Chưa cập nhật</span>
        </el-descriptions-item>
        <el-descriptions-item label="Nhóm giảng viên">{{ detail.lecturerGroupName }}</el-descriptions-item>
        <el-descriptions-item label="Giảng viên hướng dẫn">{{ detail.supervisorLecturerName ?? 'Chưa cập nhật' }}</el-descriptions-item>
        <el-descriptions-item label="Số thành viên tối đa">{{ detail.maxMember ?? 'Chưa cập nhật' }}</el-descriptions-item>
        <el-descriptions-item label="Mô tả"><span class="pre">{{ detail.description }}</span></el-descriptions-item>
        <el-descriptions-item label="Mục tiêu"><span class="pre">{{ detail.objective ?? 'Chưa cập nhật' }}</span></el-descriptions-item>
        <el-descriptions-item label="Yêu cầu"><span class="pre">{{ detail.requirements ?? '—' }}</span></el-descriptions-item>
        <el-descriptions-item label="Sản phẩm dự kiến"><span class="pre">{{ detail.expectedOutput ?? '—' }}</span></el-descriptions-item>
        <el-descriptions-item label="Công nghệ">{{ detail.technologies ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="Lĩnh vực">{{ detail.field ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="Thời gian đăng ký">
          {{ detail.registrationStart ? formatDateTime(detail.registrationStart) : 'Kế thừa bắt đầu từ lớp' }} –
          {{ detail.registrationEnd ? formatDateTime(detail.registrationEnd) : 'Kế thừa kết thúc từ lớp' }}
        </el-descriptions-item>
        <el-descriptions-item label="Người tạo">{{ detail.createdByName }} · {{ formatDateTime(detail.createdAt) }}</el-descriptions-item>
      </el-descriptions>
    </el-dialog>
  </div>
</template>

<style scoped>
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 12px; }
.toolbar__search { flex: 1 1 240px; max-width: 340px; }
.toolbar__sel { width: 160px; }
.toolbar__add { margin-left: auto; }
.note { font-size: 13px; margin: 0 0 12px; }
.table-wrap { overflow-x: auto; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.link { color: var(--app-primary); cursor: pointer; font-weight: 500; }
.sub { font-size: 12px; }
.ml { margin-left: 6px; }
.mb { margin-bottom: 16px; }
.grid3 { display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 0 16px; }
.grid2 { display: grid; grid-template-columns: 1fr 1fr; gap: 0 16px; }
.form-hint { color: var(--el-text-color-secondary); font-size: 12px; margin: -4px 0 12px; }
.pre { white-space: pre-wrap; }
@media (max-width: 767px) { .grid2, .grid3 { grid-template-columns: 1fr; } .toolbar__sel { width: 100%; } .toolbar__add { margin-left: 0; } }
</style>
