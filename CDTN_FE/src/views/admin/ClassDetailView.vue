<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Search } from '@element-plus/icons-vue'
import { adminApi } from '@/api/admin'
import { toApiError } from '@/api/errors'
import type { ApprovalPolicy, ClassDto, ClassStatus, ClassStudentDto, StudentDto } from '@/api/types'
import { APPROVAL_POLICY_LABELS, CLASS_STATUS_LABELS, CLASS_STATUS_TAG, formatDateTime } from '@/utils/labels'
import { notifyError } from '@/utils/notify'
import EmptyState from '@/components/EmptyState.vue'
import LecturerSelect from '@/components/LecturerSelect.vue'
import { useFacultyCatalog } from '@/composables/useFacultyCatalog'
import { facultyLabel, isFacultySelected } from '@/utils/faculties'
import { normalizeReservationDuration, validateReservationDuration } from '@/utils/reservationDeadline'

const props = defineProps<{ id: string }>()
const { faculties, loadingFaculties, facultyLoadError, hasFaculties, loadFaculties } = useFacultyCatalog()
const classId = computed(() => Number(props.id))

const cls = ref<ClassDto | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const busy = ref(false)
const isClosed = computed(() => cls.value?.status === 'CLOSED')

async function loadClass() {
  loading.value = true
  loadError.value = null
  try {
    cls.value = await adminApi.getClass(classId.value)
  } catch (e) {
    cls.value = null
    loadError.value = toApiError(e).message
  } finally {
    loading.value = false
  }
}

// ---------- Hành động trạng thái ----------
async function confirmThen(message: string, title: string, confirmText: string, type: 'warning' | 'info') {
  try {
    await ElMessageBox.confirm(message, title, { type, confirmButtonText: confirmText, cancelButtonText: 'Hủy' })
    return true
  } catch {
    return false
  }
}

async function openClass() {
  if (!cls.value || busy.value) return
  if (!(await confirmThen('Mở lớp để sinh viên có thể đăng ký? Cần có giảng viên phụ trách chính và thời hạn đăng ký.', 'Mở lớp', 'Mở lớp', 'info'))) return
  busy.value = true
  try {
    cls.value = await adminApi.openClass(classId.value)
    ElMessage.success('Đã mở lớp chuyên đề.')
  } catch (e) {
    const err = notifyError(e)
    const first = err.allFieldMessages()[0]
    if (first) ElMessage.warning(first)
  } finally {
    busy.value = false
  }
}

async function lockClass() {
  if (!cls.value || busy.value) return
  const ok = await confirmThen(
    'Khóa lớp sẽ tạm chặn đăng ký, đề xuất, duyệt yêu cầu, gửi/chấp nhận lời mời và bắt đầu thực hiện. Deadline giữ chỗ vẫn tiếp tục chạy và có thể tự hết hạn.',
    'Khóa lớp chuyên đề', 'Khóa lớp', 'warning')
  if (!ok) return
  busy.value = true
  try {
    const result = await adminApi.lockClass(classId.value)
    cls.value = result.class
    ElMessage.success(result.changed ? 'Đã khóa lớp chuyên đề.' : 'Lớp đã ở trạng thái khóa.')
  } catch (e) { notifyError(e) } finally { busy.value = false }
}

async function unlockClass() {
  if (!cls.value || busy.value) return
  const ok = await confirmThen(
    'Mở khóa lớp? Các thao tác đăng ký chỉ hoạt động trở lại nếu vẫn thỏa thời gian và các điều kiện nghiệp vụ hiện hành.',
    'Mở khóa lớp chuyên đề', 'Mở khóa', 'info')
  if (!ok) return
  busy.value = true
  try {
    const result = await adminApi.unlockClass(classId.value)
    cls.value = result.class
    ElMessage.success(result.changed ? 'Đã mở khóa lớp chuyên đề.' : 'Lớp đang ở trạng thái mở.')
  } catch (e) { notifyError(e) } finally { busy.value = false }
}

async function closeClass() {
  if (!cls.value || busy.value) return
  const ok = await confirmThen(
    'Đóng lớp? Thao tác này không thể hoàn tác: lớp chỉ còn xem được, các yêu cầu đăng ký/đề xuất và lời mời đang chờ sẽ bị hủy (kèm thông báo cho sinh viên).',
    'Đóng lớp chuyên đề', 'Đóng lớp', 'warning')
  if (!ok) return
  busy.value = true
  try {
    const r = await adminApi.closeClass(classId.value)
    cls.value = r.class
    ElMessage.success(`Đã đóng lớp. Đã hủy ${r.cancelledRequests} yêu cầu và ${r.cancelledInvitations} lời mời đang chờ.`)
  } catch (e) {
    notifyError(e)
  } finally {
    busy.value = false
  }
}

// ---------- Giảng viên phụ trách chính ----------
const lecturerDialog = ref(false)
const lecturerKey = ref(0)
const newLecturerId = ref<number | null>(null)

function openLecturerDialog() {
  newLecturerId.value = cls.value?.mainLecturerId ?? null
  lecturerKey.value++
  lecturerDialog.value = true
}

async function saveLecturer() {
  if (!newLecturerId.value) return ElMessage.warning('Vui lòng chọn giảng viên.')
  if (newLecturerId.value === cls.value?.mainLecturerId) {
    lecturerDialog.value = false
    return
  }
  busy.value = true
  try {
    cls.value = await adminApi.setMainLecturer(classId.value, newLecturerId.value)
    lecturerDialog.value = false
    ElMessage.success('Đã phân công giảng viên phụ trách chính.')
  } catch (e) {
    notifyError(e)
  } finally {
    busy.value = false
  }
}

// ---------- Sửa thông tin lớp ----------
interface Form {
  facultyId: number | null
  code: string
  name: string
  semester: string
  academicYear: string
  description: string
  period: [Date, Date] | null
  minGroupSize: number
  maxGroupSize: number
  allowProposal: boolean
  approvalPolicy: ApprovalPolicy
  reservationDurationHours: number | null
}

const editOpen = ref(false)
const form = reactive<Form>({
  facultyId: null,
  code: '', name: '', semester: '', academicYear: '', description: '', period: null,
  minGroupSize: 1, maxGroupSize: 3, allowProposal: true, approvalPolicy: 'GROUP_LEADER',
  reservationDurationHours: null,
})
const formRef = ref<FormInstance>()
const serverErrors = reactive<Record<string, string>>({})

const rules = computed<FormRules<Form>>(() => ({
  facultyId: [{
    validator: (_r, value, callback) => isFacultySelected(value) ? callback() : callback(new Error('Vui lòng chọn khoa.')),
    trigger: 'change',
  }],
  code: [{ required: true, whitespace: true, message: 'Vui lòng nhập mã lớp.', trigger: 'blur' }],
  name: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên lớp.', trigger: 'blur' }],
  semester: [{ required: true, whitespace: true, message: 'Vui lòng nhập học kỳ.', trigger: 'blur' }],
  academicYear: [{ required: true, whitespace: true, message: 'Vui lòng nhập năm học.', trigger: 'blur' }],
  maxGroupSize: [{
    validator: (_r, v: number, cb) => (v < form.minGroupSize ? cb(new Error('Phải lớn hơn hoặc bằng số tối thiểu.')) : cb()),
    trigger: 'change',
  }],
  reservationDurationHours: [{
    validator: (_r, value: number | null, callback) => {
      const message = validateReservationDuration(value)
      message ? callback(new Error(message)) : callback()
    },
    trigger: 'change',
  }],
}))

function openEdit() {
  const c = cls.value
  if (!c) return
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  Object.assign(form, {
    facultyId: c.facultyId,
    code: c.code, name: c.name, semester: c.semester, academicYear: c.academicYear, description: c.description ?? '',
    period: c.registrationStart && c.registrationEnd ? [new Date(c.registrationStart), new Date(c.registrationEnd)] : null,
    minGroupSize: c.minGroupSize, maxGroupSize: c.maxGroupSize, allowProposal: c.allowProposal, approvalPolicy: c.approvalPolicy,
    reservationDurationHours: c.reservationDurationHours,
  })
  editOpen.value = true
  if (!hasFaculties.value && !loadingFaculties.value) void loadFaculties()
}

async function saveEdit() {
  if (busy.value || !formRef.value) return
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  if (!(await formRef.value.validate().catch(() => false))) return
  busy.value = true
  try {
    cls.value = await adminApi.updateClass(classId.value, {
      code: form.code.trim(), name: form.name.trim(), semester: form.semester.trim(), academicYear: form.academicYear.trim(),
      description: form.description.trim() || null,
      facultyId: form.facultyId as number,
      registrationStart: form.period ? form.period[0].toISOString() : null,
      registrationEnd: form.period ? form.period[1].toISOString() : null,
      reservationDurationHours: normalizeReservationDuration(form.reservationDurationHours),
      minGroupSize: form.minGroupSize, maxGroupSize: form.maxGroupSize,
      allowProposal: form.allowProposal, approvalPolicy: form.approvalPolicy,
    })
    editOpen.value = false
    ElMessage.success('Đã cập nhật lớp chuyên đề.')
  } catch (e) {
    const err = toApiError(e)
    if (err.handled) return
    const fields = Object.entries(err.fieldErrors)
    if (fields.length === 0) notifyError(err)
    // Thông báo tổng quát (vd: không giảm được số thành viên tối đa) vẫn cần hiển thị.
    else ElMessage.error(err.message)
    for (const [f, msgs] of fields) serverErrors[f.charAt(0).toLowerCase() + f.slice(1)] = msgs.join(' ')
  } finally {
    busy.value = false
  }
}

// ---------- Sinh viên trong lớp ----------
const students = ref<ClassStudentDto[]>([])
const stTotal = ref(0)
const stLoading = ref(false)
const stError = ref<string | null>(null)
const stQuery = reactive({ page: 1, pageSize: 10, keyword: '' })
let stSeq = 0

async function loadStudents() {
  const my = ++stSeq
  stLoading.value = true
  stError.value = null
  try {
    const res = await adminApi.listClassStudents(classId.value, {
      page: stQuery.page, pageSize: stQuery.pageSize, keyword: stQuery.keyword.trim() || undefined,
    })
    if (my !== stSeq) return
    students.value = res.items
    stTotal.value = res.total
  } catch (e) {
    if (my === stSeq) stError.value = toApiError(e).message
  } finally {
    if (my === stSeq) stLoading.value = false
  }
}

function searchStudents() {
  stQuery.page = 1
  void loadStudents()
}

async function removeStudent(raw: unknown) {
  const s = raw as ClassStudentDto
  if (!(await confirmThen(`Gỡ "${s.fullName}" khỏi lớp?`, 'Gỡ sinh viên', 'Gỡ', 'warning'))) return
  try {
    await adminApi.removeClassStudent(classId.value, s.studentId)
    ElMessage.success('Đã gỡ sinh viên khỏi lớp.')
    await Promise.all([loadStudents(), loadClass()])
  } catch (e) {
    notifyError(e)
  }
}

// ---------- Thêm sinh viên ----------
const addOpen = ref(false)
const cand = ref<StudentDto[]>([])
const candTotal = ref(0)
const candLoading = ref(false)
const candError = ref<string | null>(null)
const candQuery = reactive({ page: 1, pageSize: 10, keyword: '' })
const selected = ref<Map<number, StudentDto>>(new Map())
const tableRef = ref()
const adding = ref(false)
let candSeq = 0

async function loadCandidates() {
  const my = ++candSeq
  candLoading.value = true
  candError.value = null
  try {
    // Chỉ liệt kê sinh viên đang hoạt động và chưa thuộc lớp này.
    const res = await adminApi.listStudents({
      page: candQuery.page, pageSize: candQuery.pageSize, keyword: candQuery.keyword.trim() || undefined,
      isActive: true, excludeClassId: classId.value,
    })
    if (my !== candSeq) return
    cand.value = res.items
    candTotal.value = res.total
    await nextTickRestore()
  } catch (e) {
    if (my === candSeq) candError.value = toApiError(e).message
  } finally {
    if (my === candSeq) candLoading.value = false
  }
}

// Khôi phục dấu chọn khi chuyển trang hoặc tìm kiếm lại.
async function nextTickRestore() {
  await Promise.resolve()
  await new Promise((r) => setTimeout(r))
  for (const row of cand.value) tableRef.value?.toggleRowSelection(row, selected.value.has(row.id))
}

function onSelectionChange(rows: StudentDto[]) {
  for (const row of cand.value) selected.value.delete(row.id)
  for (const row of rows) selected.value.set(row.id, row)
  selected.value = new Map(selected.value)
}

function openAdd() {
  selected.value = new Map()
  candQuery.page = 1
  candQuery.keyword = ''
  addOpen.value = true
  void loadCandidates()
}

function searchCandidates() {
  candQuery.page = 1
  void loadCandidates()
}

async function addSelected() {
  if (adding.value || selected.value.size === 0) return
  adding.value = true
  try {
    const r = await adminApi.addClassStudents(classId.value, [...selected.value.keys()])
    addOpen.value = false
    ElMessage.success(`Đã thêm ${r.added + r.restored} sinh viên vào lớp.`)
    await Promise.all([loadStudents(), loadClass()])
  } catch (e) {
    notifyError(e)
    void loadCandidates()
  } finally {
    adding.value = false
  }
}

watch(classId, () => {
  stQuery.page = 1
  stQuery.keyword = ''
  void loadClass()
  void loadStudents()
}, { immediate: true })
</script>

<template>
  <div v-loading="loading && !cls">
    <RouterLink :to="{ name: 'admin-classes' }" class="back">← Danh sách lớp</RouterLink>

    <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
      <el-button size="small" @click="loadClass">Thử lại</el-button>
    </el-alert>

    <template v-if="cls">
      <div class="page-header head">
        <div>
          <h1>{{ cls.name }}</h1>
          <p>{{ cls.code }} · {{ cls.semester }} · {{ cls.academicYear }}</p>
        </div>
        <el-tag :type="CLASS_STATUS_TAG[cls.status as ClassStatus]" size="large" effect="light">
          {{ CLASS_STATUS_LABELS[cls.status as ClassStatus] }}
        </el-tag>
      </div>

      <el-alert v-if="isClosed" type="info" show-icon :closable="false" class="mb"
        title="Lớp đã đóng: chỉ xem được thông tin và lịch sử, không thể chỉnh sửa hoặc mở lại." />
      <el-alert v-else-if="cls.status === 'DRAFT'" type="warning" show-icon :closable="false" class="mb"
        title="Lớp đang ở trạng thái nháp, sinh viên chưa nhìn thấy. Cần có giảng viên phụ trách chính và thời hạn đăng ký trước khi mở lớp." />
      <el-alert v-else-if="cls.status === 'LOCKED'" type="warning" show-icon :closable="false" class="mb"
        title="Lớp đang khóa: tạm dừng đăng ký, đề xuất, duyệt, thêm thành viên và bắt đầu thực hiện. Deadline giữ chỗ vẫn tiếp tục chạy." />

      <section class="app-card">
        <div class="section-head">
          <h2 class="app-card__title">Thông tin lớp</h2>
          <div class="actions">
            <el-button v-if="!isClosed" :disabled="busy" @click="openEdit">Sửa thông tin</el-button>
            <el-button v-if="cls.status === 'DRAFT'" type="primary" :loading="busy" @click="openClass">Mở lớp</el-button>
            <el-button v-if="cls.status === 'OPEN'" type="warning" plain :loading="busy" @click="lockClass">Khóa</el-button>
            <el-button v-if="cls.status === 'LOCKED'" type="primary" plain :loading="busy" @click="unlockClass">Mở khóa</el-button>
            <el-button v-if="cls.status === 'OPEN' || cls.status === 'LOCKED'" type="danger" plain :loading="busy" @click="closeClass">Đóng lớp</el-button>
          </div>
        </div>
        <el-descriptions :column="2" border class="desc">
          <el-descriptions-item label="Khoa">{{ facultyLabel(cls) }}</el-descriptions-item>
          <el-descriptions-item label="Giảng viên phụ trách chính">
            <span :class="{ 'text-muted': !cls.mainLecturerName }">{{ cls.mainLecturerName ?? 'Chưa phân công' }}</span>
            <el-button v-if="!isClosed" link type="primary" class="ml" @click="openLecturerDialog">
              {{ cls.mainLecturerId ? 'Đổi' : 'Phân công' }}
            </el-button>
          </el-descriptions-item>
          <el-descriptions-item label="Số sinh viên">{{ cls.studentCount }}</el-descriptions-item>
          <el-descriptions-item label="Bắt đầu đăng ký">{{ formatDateTime(cls.registrationStart) }}</el-descriptions-item>
          <el-descriptions-item label="Hạn đăng ký">{{ formatDateTime(cls.registrationEnd) }}</el-descriptions-item>
          <el-descriptions-item label="Thời lượng giữ chỗ">{{ cls.reservationDurationHours == null ? 'Chỉ giải phóng thủ công' : `${cls.reservationDurationHours} giờ từ lúc duyệt` }}</el-descriptions-item>
          <el-descriptions-item label="Số thành viên mỗi nhóm">{{ cls.minGroupSize }} – {{ cls.maxGroupSize }}{{ cls.minGroupSize === 1 ? ' (cho phép làm cá nhân)' : '' }}</el-descriptions-item>
          <el-descriptions-item label="Đề xuất chủ đề mới">{{ cls.allowProposal ? 'Cho phép' : 'Không cho phép' }}</el-descriptions-item>
          <el-descriptions-item label="Quyền duyệt yêu cầu" :span="2">{{ APPROVAL_POLICY_LABELS[cls.approvalPolicy as ApprovalPolicy] }}</el-descriptions-item>
          <el-descriptions-item v-if="cls.closedAt" label="Thời điểm đóng lớp" :span="2">{{ formatDateTime(cls.closedAt) }}</el-descriptions-item>
          <el-descriptions-item v-if="cls.description" label="Mô tả" :span="2">{{ cls.description }}</el-descriptions-item>
        </el-descriptions>
      </section>

      <section class="app-card">
        <div class="section-head">
          <h2 class="app-card__title">Sinh viên trong lớp ({{ cls.studentCount }})</h2>
          <el-button v-if="!isClosed" type="primary" :icon="Plus" @click="openAdd">Thêm sinh viên</el-button>
        </div>
        <div class="toolbar">
          <el-input v-model="stQuery.keyword" clearable :prefix-icon="Search" class="toolbar__search"
            placeholder="Tìm theo tên, mã sinh viên" @keyup.enter="searchStudents" @clear="searchStudents" />
          <el-button @click="searchStudents">Tìm kiếm</el-button>
        </div>
        <el-alert v-if="stError" type="error" show-icon :closable="false" :title="stError" class="mb">
          <el-button size="small" @click="loadStudents">Thử lại</el-button>
        </el-alert>
        <div class="table-wrap">
          <el-table v-loading="stLoading" :data="students" row-key="studentId" stripe>
            <template #empty>
              <EmptyState v-if="!stError" :title="stQuery.keyword ? 'Không có kết quả phù hợp' : 'Lớp chưa có sinh viên nào'" />
            </template>
            <el-table-column prop="studentCode" label="Mã sinh viên" min-width="120" />
            <el-table-column prop="fullName" label="Họ và tên" min-width="170" />
            <el-table-column label="Lớp hành chính" min-width="130"><template #default="{ row }">{{ row.administrativeClass ?? '—' }}</template></el-table-column>
            <el-table-column label="Nhóm" width="110">
              <template #default="{ row }"><el-tag :type="row.inGroup ? 'success' : 'info'" effect="plain">{{ row.inGroup ? 'Đã vào nhóm' : 'Chưa có nhóm' }}</el-tag></template>
            </el-table-column>
            <el-table-column label="Tài khoản" width="110">
              <template #default="{ row }"><el-tag :type="row.isActive ? 'success' : 'danger'" effect="light">{{ row.isActive ? 'Hoạt động' : 'Đã khóa' }}</el-tag></template>
            </el-table-column>
            <el-table-column label="Ngày thêm" width="140"><template #default="{ row }">{{ formatDateTime(row.addedAt) }}</template></el-table-column>
            <el-table-column v-if="!isClosed" label="" width="90" fixed="right">
              <template #default="{ row }">
                <el-button link type="danger" :disabled="row.inGroup" :title="row.inGroup ? 'Sinh viên đang thuộc một nhóm' : ''" @click="removeStudent(row)">Gỡ</el-button>
              </template>
            </el-table-column>
          </el-table>
        </div>
        <el-pagination v-if="stTotal > 0" v-model:current-page="stQuery.page" v-model:page-size="stQuery.pageSize" class="pager"
          background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="stTotal"
          @current-change="loadStudents" @size-change="searchStudents" />
      </section>
    </template>

    <!-- Phân công giảng viên -->
    <el-dialog v-model="lecturerDialog" title="Giảng viên phụ trách chính" width="480px" :close-on-click-modal="false" align-center>
      <LecturerSelect :key="lecturerKey" v-model="newLecturerId" :initial-label="cls?.mainLecturerName" />
      <p class="text-muted hint">Giảng viên cũ sẽ mất quyền phụ trách chính ngay. Thay đổi được ghi vào nhật ký hệ thống.</p>
      <template #footer>
        <el-button :disabled="busy" @click="lecturerDialog = false">Hủy</el-button>
        <el-button type="primary" :loading="busy" @click="saveLecturer">Lưu</el-button>
      </template>
    </el-dialog>

    <!-- Sửa thông tin -->
    <el-dialog v-model="editOpen" title="Sửa thông tin lớp" width="620px" :close-on-click-modal="false" align-center>
      <el-form ref="formRef" :model="form" :rules="rules" label-position="top" :disabled="busy" @submit.prevent="saveEdit">
        <el-alert v-if="facultyLoadError" type="error" show-icon :closable="false" :title="facultyLoadError" class="mb">
          <el-button size="small" :loading="loadingFaculties" @click="loadFaculties">Thử lại</el-button>
        </el-alert>
        <el-alert v-else-if="!loadingFaculties && !hasFaculties" type="info" show-icon :closable="false" class="mb">
          Chưa có khoa. Vui lòng <RouterLink :to="{ name: 'admin-faculties' }">tạo khoa trước</RouterLink>.
        </el-alert>
        <el-form-item label="Khoa" prop="facultyId" :error="serverErrors.facultyId">
          <el-select v-model="form.facultyId" filterable placeholder="Chọn khoa" style="width: 100%"
            :loading="loadingFaculties" :disabled="!!facultyLoadError || !hasFaculties">
            <el-option v-for="faculty in faculties" :key="faculty.id" :label="`${faculty.code} — ${faculty.name}`" :value="faculty.id" />
          </el-select>
        </el-form-item>
        <div class="grid2">
          <el-form-item label="Mã lớp" prop="code" :error="serverErrors.code"><el-input v-model="form.code" maxlength="30" /></el-form-item>
          <el-form-item label="Tên lớp" prop="name" :error="serverErrors.name"><el-input v-model="form.name" maxlength="200" /></el-form-item>
          <el-form-item label="Học kỳ" prop="semester" :error="serverErrors.semester"><el-input v-model="form.semester" maxlength="20" /></el-form-item>
          <el-form-item label="Năm học" prop="academicYear" :error="serverErrors.academicYear"><el-input v-model="form.academicYear" maxlength="20" /></el-form-item>
        </div>
        <el-form-item label="Mô tả"><el-input v-model="form.description" type="textarea" :rows="2" maxlength="2000" /></el-form-item>
        <el-form-item label="Thời gian đăng ký" :error="serverErrors.registrationEnd">
          <el-date-picker v-model="form.period" type="datetimerange" range-separator="đến" start-placeholder="Bắt đầu"
            end-placeholder="Hạn đăng ký" format="DD/MM/YYYY HH:mm" style="width: 100%" />
        </el-form-item>
        <el-form-item label="Thời lượng giữ chỗ (giờ)" prop="reservationDurationHours" :error="serverErrors.reservationDurationHours">
          <el-input-number v-model="form.reservationDurationHours" :min="1" :max="2160" :step="1" :precision="0"
            :value-on-clear="null" placeholder="Giải phóng thủ công" style="width: 100%" />
          <span class="text-muted hint">Xóa giá trị để chuyển sang giải phóng thủ công. Thời lượng tính từ lúc duyệt và chỉ áp dụng cho các lượt duyệt sau.</span>
        </el-form-item>
        <div class="grid2">
          <el-form-item label="Số thành viên tối thiểu / nhóm" :error="serverErrors.minGroupSize"><el-input-number v-model="form.minGroupSize" :min="1" :max="20" /></el-form-item>
          <el-form-item label="Số thành viên tối đa / nhóm" prop="maxGroupSize" :error="serverErrors.maxGroupSize"><el-input-number v-model="form.maxGroupSize" :min="1" :max="20" /></el-form-item>
        </div>
        <el-form-item label="Quyền duyệt yêu cầu">
          <el-select v-model="form.approvalPolicy" style="width: 100%">
            <el-option v-for="(label, key) in APPROVAL_POLICY_LABELS" :key="key" :label="label" :value="key" />
          </el-select>
        </el-form-item>
        <el-form-item><el-checkbox v-model="form.allowProposal">Cho phép sinh viên đề xuất chủ đề mới</el-checkbox></el-form-item>
      </el-form>
      <template #footer>
        <el-button :disabled="busy" @click="editOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="busy" @click="saveEdit">Lưu</el-button>
      </template>
    </el-dialog>

    <!-- Thêm sinh viên -->
    <el-dialog v-model="addOpen" title="Thêm sinh viên vào lớp" width="760px" :close-on-click-modal="false" align-center>
      <div class="toolbar">
        <el-input v-model="candQuery.keyword" clearable :prefix-icon="Search" class="toolbar__search"
          placeholder="Tìm theo tên, mã sinh viên" @keyup.enter="searchCandidates" @clear="searchCandidates" />
        <el-button @click="searchCandidates">Tìm kiếm</el-button>
      </div>
      <el-alert v-if="candError" type="error" show-icon :closable="false" :title="candError" class="mb">
        <el-button size="small" @click="loadCandidates">Thử lại</el-button>
      </el-alert>
      <div class="table-wrap">
        <el-table ref="tableRef" v-loading="candLoading" :data="cand" row-key="id" max-height="360" @selection-change="onSelectionChange">
          <template #empty>
            <EmptyState v-if="!candError" :title="candQuery.keyword ? 'Không tìm thấy sinh viên phù hợp' : 'Không còn sinh viên nào có thể thêm'" />
          </template>
          <el-table-column type="selection" width="48" />
          <el-table-column prop="studentCode" label="Mã sinh viên" min-width="120" />
          <el-table-column prop="fullName" label="Họ và tên" min-width="170" />
          <el-table-column label="Lớp hành chính" min-width="130"><template #default="{ row }">{{ row.administrativeClass ?? '—' }}</template></el-table-column>
        </el-table>
      </div>
      <el-pagination v-if="candTotal > 0" v-model:current-page="candQuery.page" v-model:page-size="candQuery.pageSize" class="pager"
        small background layout="total, prev, pager, next" :total="candTotal" @current-change="loadCandidates" />
      <template #footer>
        <span class="text-muted selected">Đã chọn {{ selected.size }} sinh viên</span>
        <el-button :disabled="adding" @click="addOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="adding" :disabled="selected.size === 0" @click="addSelected">Thêm vào lớp</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.back { display: inline-block; margin-bottom: 12px; text-decoration: none; }
.head { display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; }
.section-head { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
.section-head .app-card__title { margin: 0; }
.actions { display: flex; flex-wrap: wrap; gap: 8px; }
.desc :deep(.el-descriptions__label) { width: 190px; }
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 16px; }
.toolbar__search { flex: 1 1 260px; max-width: 380px; }
.table-wrap { overflow-x: auto; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.mb { margin-bottom: 16px; }
.ml { margin-left: 8px; }
.grid2 { display: grid; grid-template-columns: 1fr 1fr; gap: 0 16px; }
.hint { font-size: 13px; margin: 12px 0 0; }
.selected { margin-right: 12px; font-size: 13px; }
@media (max-width: 767px) { .grid2 { grid-template-columns: 1fr; } .desc :deep(.el-descriptions__label) { width: 120px; } }
</style>
