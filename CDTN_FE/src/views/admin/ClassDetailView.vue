
<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Search, Refresh, User, UserFilled, Collection, School, Clock, ArrowLeft } from '@element-plus/icons-vue'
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

async function confirmThen(
  message: string,
  title: string,
  confirmText: string,
  type: 'warning' | 'info'
) {
  try {
    await ElMessageBox.confirm(message, title, {
      type,
      confirmButtonText: confirmText,
      cancelButtonText: 'Hủy'
    })
    return true
  } catch {
    return false
  }
}

async function openClass() {
  if (!cls.value || busy.value) return

  if (!(await confirmThen(
    'Mở lớp để sinh viên có thể đăng ký? Cần có giảng viên phụ trách chính và thời hạn đăng ký.',
    'Mở lớp',
    'Mở lớp',
    'info'
  ))) return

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
    'Khóa lớp sẽ tạm chặn đăng ký, đề xuất, duyệt yêu cầu, gửi/chấp nhận lời mời và bắt đầu thực hiện. Deadline giữ chỗ vẫn tiếp tục chạy.',
    'Khóa lớp chuyên đề',
    'Khóa lớp',
    'warning'
  )

  if (!ok) return

  busy.value = true
  try {
    const result = await adminApi.lockClass(classId.value)
    cls.value = result.class
    ElMessage.success(result.changed ? 'Đã khóa lớp chuyên đề.' : 'Lớp đã ở trạng thái khóa.')
  } catch (e) {
    notifyError(e)
  } finally {
    busy.value = false
  }
}

async function unlockClass() {
  if (!cls.value || busy.value) return

  const ok = await confirmThen(
    'Mở khóa lớp? Các thao tác đăng ký chỉ hoạt động trở lại nếu vẫn thỏa thời gian và các điều kiện nghiệp vụ hiện hành.',
    'Mở khóa lớp chuyên đề',
    'Mở khóa',
    'info'
  )

  if (!ok) return

  busy.value = true
  try {
    const result = await adminApi.unlockClass(classId.value)
    cls.value = result.class
    ElMessage.success(result.changed ? 'Đã mở khóa lớp chuyên đề.' : 'Lớp đang ở trạng thái mở.')
  } catch (e) {
    notifyError(e)
  } finally {
    busy.value = false
  }
}

async function closeClass() {
  if (!cls.value || busy.value) return

  const ok = await confirmThen(
    'Đóng lớp? Thao tác này không thể hoàn tác: lớp chỉ còn xem được, các yêu cầu đăng ký/đề xuất và lời mời đang chờ sẽ bị hủy.',
    'Đóng lớp chuyên đề',
    'Đóng lớp',
    'warning'
  )

  if (!ok) return

  busy.value = true
  try {
    const r = await adminApi.closeClass(classId.value)
    cls.value = r.class
    ElMessage.success(
      `Đã đóng lớp. Đã hủy ${r.cancelledRequests} yêu cầu và ${r.cancelledInvitations} lời mời đang chờ.`
    )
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
  code: '',
  name: '',
  semester: '',
  academicYear: '',
  description: '',
  period: null,
  minGroupSize: 1,
  maxGroupSize: 3,
  allowProposal: true,
  approvalPolicy: 'GROUP_LEADER',
  reservationDurationHours: null
})

const formRef = ref<FormInstance>()
const serverErrors = reactive<Record<string, string>>({})

const rules = computed<FormRules<Form>>(() => ({
  facultyId: [{
    validator: (_r, value, callback) =>
      isFacultySelected(value) ? callback() : callback(new Error('Vui lòng chọn khoa.')),
    trigger: 'change'
  }],
  code: [{ required: true, whitespace: true, message: 'Vui lòng nhập mã lớp.', trigger: 'blur' }],
  name: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên lớp.', trigger: 'blur' }],
  semester: [{ required: true, whitespace: true, message: 'Vui lòng nhập học kỳ.', trigger: 'blur' }],
  academicYear: [{ required: true, whitespace: true, message: 'Vui lòng nhập năm học.', trigger: 'blur' }],
  maxGroupSize: [{
    validator: (_r, v: number, cb) =>
      v < form.minGroupSize
        ? cb(new Error('Phải lớn hơn hoặc bằng số tối thiểu.'))
        : cb(),
    trigger: 'change'
  }],
  reservationDurationHours: [{
    validator: (_r, value: number | null, callback) => {
      const message = validateReservationDuration(value)
      message ? callback(new Error(message)) : callback()
    },
    trigger: 'change'
  }]
}))

function openEdit() {
  const c = cls.value
  if (!c) return

  for (const k of Object.keys(serverErrors)) delete serverErrors[k]

  Object.assign(form, {
    facultyId: c.facultyId,
    code: c.code,
    name: c.name,
    semester: c.semester,
    academicYear: c.academicYear,
    description: c.description ?? '',
    period: c.registrationStart && c.registrationEnd
      ? [new Date(c.registrationStart), new Date(c.registrationEnd)]
      : null,
    minGroupSize: c.minGroupSize,
    maxGroupSize: c.maxGroupSize,
    allowProposal: c.allowProposal,
    approvalPolicy: c.approvalPolicy,
    reservationDurationHours: c.reservationDurationHours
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
      code: form.code.trim(),
      name: form.name.trim(),
      semester: form.semester.trim(),
      academicYear: form.academicYear.trim(),
      description: form.description.trim() || null,
      facultyId: form.facultyId as number,
      registrationStart: form.period ? form.period[0].toISOString() : null,
      registrationEnd: form.period ? form.period[1].toISOString() : null,
      reservationDurationHours: normalizeReservationDuration(form.reservationDurationHours),
      minGroupSize: form.minGroupSize,
      maxGroupSize: form.maxGroupSize,
      allowProposal: form.allowProposal,
      approvalPolicy: form.approvalPolicy
    })

    editOpen.value = false
    ElMessage.success('Đã cập nhật lớp chuyên đề.')
  } catch (e) {
    const err = toApiError(e)
    if (err.handled) return

    const fields = Object.entries(err.fieldErrors)

    if (fields.length === 0) notifyError(err)
    else ElMessage.error(err.message)

    for (const [f, msgs] of fields) {
      serverErrors[f.charAt(0).toLowerCase() + f.slice(1)] = msgs.join(' ')
    }
  } finally {
    busy.value = false
  }
}

// ---------- Sinh viên trong lớp ----------

const students = ref<ClassStudentDto[]>([])
const stTotal = ref(0)
const stLoading = ref(false)
const stError = ref<string | null>(null)

const stQuery = reactive({
  page: 1,
  pageSize: 50,
  keyword: ''
})

let stSeq = 0

async function loadStudents() {
  const my = ++stSeq

  stLoading.value = true
  stError.value = null

  try {
    const res = await adminApi.listClassStudents(classId.value, {
      page: stQuery.page,
      pageSize: stQuery.pageSize,
      keyword: stQuery.keyword.trim() || undefined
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

// Gom sinh viên theo nhóm từ dữ liệu API của trang hiện tại.
const groupedStudents = computed(() => {
  const groups = new Map<number, {
    groupId: number
    groupName: string | null
    groupStatus: ClassStudentDto['groupStatus']
    leaderName: string | null
    students: ClassStudentDto[]
  }>()

  for (const student of students.value) {
    if (!student.inGroup || student.groupId == null) continue

    let group = groups.get(student.groupId)

    if (!group) {
      group = {
        groupId: student.groupId,
        groupName: student.groupName,
        groupStatus: student.groupStatus,
        leaderName: student.leaderName,
        students: []
      }

      groups.set(student.groupId, group)
    }

    group.students.push(student)
  }

  return [...groups.values()].sort((a, b) => a.groupId - b.groupId)
})

const ungroupedStudents = computed(() =>
  students.value.filter(student => !student.inGroup || student.groupId == null)
)

const studentStats = computed(() => ({
  total: stTotal.value,
  groupCount: groupedStudents.value.length,
  leaderCount: students.value.filter(student => student.isLeader).length,
  ungroupedCount: ungroupedStudents.value.length
}))

function searchStudents() {
  stQuery.page = 1
  void loadStudents()
}

async function removeStudent(raw: unknown) {
  const s = raw as ClassStudentDto

  if (!(await confirmThen(
    `Gỡ "${s.fullName}" khỏi lớp?`,
    'Gỡ sinh viên',
    'Gỡ',
    'warning'
  ))) return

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

const candQuery = reactive({
  page: 1,
  pageSize: 10,
  keyword: ''
})

const selected = ref<Map<number, StudentDto>>(new Map())
const tableRef = ref()
const adding = ref(false)

let candSeq = 0

async function loadCandidates() {
  const my = ++candSeq

  candLoading.value = true
  candError.value = null

  try {
    const res = await adminApi.listStudents({
      page: candQuery.page,
      pageSize: candQuery.pageSize,
      keyword: candQuery.keyword.trim() || undefined,
      isActive: true,
      excludeClassId: classId.value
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

async function nextTickRestore() {
  await Promise.resolve()
  await new Promise(r => setTimeout(r))

  for (const row of cand.value) {
    tableRef.value?.toggleRowSelection(row, selected.value.has(row.id))
  }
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
    const r = await adminApi.addClassStudents(
      classId.value,
      [...selected.value.keys()]
    )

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

function refreshAll() {
  void Promise.all([loadClass(), loadStudents()])
}

watch(classId, () => {
  stQuery.page = 1
  stQuery.keyword = ''
  void loadClass()
  void loadStudents()
}, { immediate: true })
</script>

<template>
  <div class="class-detail-page" v-loading="loading && !cls">
    <!-- Điều hướng -->
    <div class="top-navigation">
      <RouterLink :to="{ name: 'admin-classes' }" class="back-link">
        <el-icon><ArrowLeft /></el-icon>
        <span>Danh sách lớp chuyên đề</span>
      </RouterLink>

      <el-button text :icon="Refresh" :loading="loading" @click="refreshAll">
        Làm mới
      </el-button>
    </div>

    <el-alert
      v-if="loadError"
      type="error"
      show-icon
      :closable="false"
      :title="loadError"
      class="mb"
    >
      <el-button size="small" @click="loadClass">Thử lại</el-button>
    </el-alert>

    <template v-if="cls">
      <!-- Header -->
      <section class="class-hero">
        <div class="hero-content">
          <div class="hero-eyebrow">
            <span class="hero-dot"></span>
            QUẢN LÝ LỚP CHUYÊN ĐỀ
          </div>

          <div class="hero-title-row">
            <div>
              <h1>{{ cls.name }}</h1>
              <div class="hero-meta">
                <span class="class-code">{{ cls.code }}</span>
                <span class="meta-divider"></span>
                <span>{{ cls.semester }}</span>
                <span class="meta-divider"></span>
                <span>{{ cls.academicYear }}</span>
              </div>
            </div>

            <el-tag
              :type="CLASS_STATUS_TAG[cls.status as ClassStatus]"
              size="large"
              effect="light"
              class="hero-status"
            >
              {{ CLASS_STATUS_LABELS[cls.status as ClassStatus] }}
            </el-tag>
          </div>

          <p class="hero-description">
            {{ cls.description || 'Quản lý thông tin, sinh viên và hoạt động của lớp chuyên đề.' }}
          </p>
        </div>

        <div class="hero-actions">
          <el-button
            v-if="!isClosed"
            :disabled="busy"
            @click="openEdit"
          >
            Chỉnh sửa lớp
          </el-button>

          <el-button
            v-if="cls.status === 'DRAFT'"
            type="primary"
            :loading="busy"
            @click="openClass"
          >
            Mở lớp
          </el-button>

          <el-button
            v-if="cls.status === 'OPEN'"
            type="warning"
            plain
            :loading="busy"
            @click="lockClass"
          >
            Khóa lớp
          </el-button>

          <el-button
            v-if="cls.status === 'LOCKED'"
            type="primary"
            plain
            :loading="busy"
            @click="unlockClass"
          >
            Mở khóa
          </el-button>

          <el-button
            v-if="cls.status === 'OPEN' || cls.status === 'LOCKED'"
            type="danger"
            plain
            :loading="busy"
            @click="closeClass"
          >
            Đóng lớp
          </el-button>
        </div>
      </section>

      <!-- Cảnh báo trạng thái -->
      <el-alert
        v-if="isClosed"
        type="info"
        show-icon
        :closable="false"
        title="Lớp đã đóng: chỉ xem được thông tin và lịch sử, không thể chỉnh sửa hoặc mở lại."
        class="status-alert"
      />

      <el-alert
        v-else-if="cls.status === 'DRAFT'"
        type="warning"
        show-icon
        :closable="false"
        title="Lớp đang ở trạng thái nháp. Cần có giảng viên phụ trách chính và thời hạn đăng ký trước khi mở lớp."
        class="status-alert"
      />

      <el-alert
        v-else-if="cls.status === 'LOCKED'"
        type="warning"
        show-icon
        :closable="false"
        title="Lớp đang khóa: tạm dừng các hoạt động đăng ký và thực hiện. Deadline giữ chỗ vẫn tiếp tục chạy."
        class="status-alert"
      />

      <!-- Thống kê tổng quan -->
      <section class="stats-grid">
        <article class="stat-card stat-primary">
          <div class="stat-icon">
            <el-icon><User /></el-icon>
          </div>
          <div class="stat-content">
            <span class="stat-label">Tổng sinh viên</span>
            <strong>{{ studentStats.total }}</strong>
            <small>Sinh viên trong lớp</small>
          </div>
        </article>

        <article class="stat-card stat-blue">
          <div class="stat-icon">
            <el-icon><Collection /></el-icon>
          </div>
          <div class="stat-content">
            <span class="stat-label">Nhóm sinh viên</span>
            <strong>{{ studentStats.groupCount }}</strong>
            <small>Trong danh sách đang hiển thị</small>
          </div>
        </article>

        <article class="stat-card stat-orange">
          <div class="stat-icon">
            <el-icon><UserFilled /></el-icon>
          </div>
          <div class="stat-content">
            <span class="stat-label">Trưởng nhóm</span>
            <strong>{{ studentStats.leaderCount }}</strong>
            <small>Trong trang hiện tại</small>
          </div>
        </article>

        <article class="stat-card stat-green">
          <div class="stat-icon">
            <el-icon><School /></el-icon>
          </div>
          <div class="stat-content">
            <span class="stat-label">Chưa vào nhóm</span>
            <strong>{{ studentStats.ungroupedCount }}</strong>
            <small>Trong trang hiện tại</small>
          </div>
        </article>
      </section>

      <!-- Thông tin lớp -->
      <section class="app-card info-section">
        <div class="section-heading">
          <div>
            <div class="section-kicker">CLASS INFORMATION</div>
            <h2>Thông tin lớp chuyên đề</h2>
            <p>Thông tin tổ chức và các thiết lập hoạt động của lớp.</p>
          </div>

          <el-button
            v-if="!isClosed"
            :disabled="busy"
            @click="openLecturerDialog"
          >
            {{ cls.mainLecturerId ? 'Đổi giảng viên' : 'Phân công giảng viên' }}
          </el-button>
        </div>

        <div class="info-grid">
          <div class="info-item">
            <span class="info-label">Khoa quản lý</span>
            <strong>{{ facultyLabel(cls) }}</strong>
          </div>

          <div class="info-item">
            <span class="info-label">Giảng viên phụ trách chính</span>
            <strong>{{ cls.mainLecturerName || 'Chưa phân công' }}</strong>
          </div>

          <div class="info-item">
            <span class="info-label">Bắt đầu đăng ký</span>
            <strong>{{ formatDateTime(cls.registrationStart) }}</strong>
          </div>

          <div class="info-item">
            <span class="info-label">Hạn đăng ký</span>
            <strong>{{ formatDateTime(cls.registrationEnd) }}</strong>
          </div>

          <div class="info-item">
            <span class="info-label">Thời lượng giữ chỗ</span>
            <strong>
              {{ cls.reservationDurationHours == null
                ? 'Giải phóng thủ công'
                : `${cls.reservationDurationHours} giờ từ lúc duyệt` }}
            </strong>
          </div>

          <div class="info-item">
            <span class="info-label">Số thành viên mỗi nhóm</span>
            <strong>
              {{ cls.minGroupSize }} – {{ cls.maxGroupSize }} người
            </strong>
          </div>

          <div class="info-item">
            <span class="info-label">Cho phép đề xuất chủ đề mới</span>
            <el-tag :type="cls.allowProposal ? 'success' : 'info'" effect="light">
              {{ cls.allowProposal ? 'Có' : 'Không' }}
            </el-tag>
          </div>

          <div class="info-item">
            <span class="info-label">Quyền duyệt yêu cầu</span>
            <strong>
              {{ APPROVAL_POLICY_LABELS[cls.approvalPolicy as ApprovalPolicy] }}
            </strong>
          </div>

          <div v-if="cls.closedAt" class="info-item">
            <span class="info-label">Thời điểm đóng lớp</span>
            <strong>{{ formatDateTime(cls.closedAt) }}</strong>
          </div>
        </div>
      </section>

      <!-- Quản lý sinh viên -->
      <section class="app-card students-section">
        <div class="section-heading students-heading">
          <div>
            <div class="section-kicker">STUDENT MANAGEMENT</div>
            <h2>Danh sách sinh viên</h2>
            <p>
              Theo dõi các nhóm sinh viên, trưởng nhóm và tình trạng tham gia lớp.
            </p>
          </div>

          <el-button
            v-if="!isClosed"
            type="primary"
            :icon="Plus"
            @click="openAdd"
          >
            Thêm sinh viên
          </el-button>
        </div>

        <!-- Tìm kiếm -->
        <div class="search-toolbar">
          <el-input
            v-model="stQuery.keyword"
            clearable
            :prefix-icon="Search"
            placeholder="Tìm theo tên hoặc mã sinh viên..."
            @keyup.enter="searchStudents"
            @clear="searchStudents"
          />
          <el-button @click="searchStudents">Tìm kiếm</el-button>
        </div>

        <el-alert
          v-if="stError"
          type="error"
          show-icon
          :closable="false"
          :title="stError"
          class="mb"
        >
          <el-button size="small" @click="loadStudents">Thử lại</el-button>
        </el-alert>

        <!-- Nhóm sinh viên -->
        <div v-loading="stLoading" class="student-content">
          <div
            v-if="!stLoading && groupedStudents.length === 0 && ungroupedStudents.length === 0 && !stError"
            class="empty-wrapper"
          >
            <EmptyState
              :title="stQuery.keyword ? 'Không có kết quả phù hợp' : 'Lớp chưa có sinh viên nào'"
              description="Sinh viên được thêm vào lớp sẽ xuất hiện tại đây."
            />
          </div>

          <div
            v-for="(group, groupIndex) in groupedStudents"
            :key="group.groupId"
            class="student-group-card"
          >
            <div class="group-header">
              <div class="group-identity">
                <div class="group-number">
                  {{ String(groupIndex + 1).padStart(2, '0') }}
                </div>

                <div class="group-title">
                  <div class="group-title-row">
                    <h3>{{ group.groupName || 'Nhóm chưa đặt tên' }}</h3>
                    <el-tag
                      size="small"
                      :type="group.groupStatus === 'ACTIVE' ? 'success' : 'warning'"
                    >
                      {{ group.groupStatus === 'ACTIVE' ? 'Đang hoạt động' : group.groupStatus || 'Không xác định' }}
                    </el-tag>
                  </div>

                  <span class="group-subtitle">
                    {{ group.students.length }} thành viên
                  </span>
                </div>
              </div>

              <div class="group-leader">
                <div class="leader-avatar">
                  <el-icon><UserFilled /></el-icon>
                </div>
                <div>
                  <span class="leader-label">TRƯỞNG NHÓM</span>
                  <strong>{{ group.leaderName || 'Chưa xác định' }}</strong>
                </div>
              </div>
            </div>

            <div class="group-table">
              <el-table
                :data="group.students"
                row-key="studentId"
                stripe
                size="default"
              >
                <el-table-column
                  prop="studentCode"
                  label="Mã sinh viên"
                  min-width="130"
                />

                <el-table-column
                  prop="fullName"
                  label="Họ và tên"
                  min-width="180"
                />

                <el-table-column label="Lớp hành chính" min-width="140">
                  <template #default="{ row }">
                    {{ row.administrativeClass ?? '—' }}
                  </template>
                </el-table-column>

                <el-table-column label="Vai trò" min-width="130">
                  <template #default="{ row }">
                    <el-tag v-if="row.isLeader" type="warning" size="small">
                      Trưởng nhóm
                    </el-tag>
                    <el-tag v-else type="primary" size="small" effect="light">
                      Thành viên
                    </el-tag>
                  </template>
                </el-table-column>

                <el-table-column label="Tài khoản" min-width="120">
                  <template #default="{ row }">
                    <el-tag
                      :type="row.isActive ? 'success' : 'danger'"
                      effect="light"
                      size="small"
                    >
                      {{ row.isActive ? 'Hoạt động' : 'Đã khóa' }}
                    </el-tag>
                  </template>
                </el-table-column>

                <el-table-column label="Ngày thêm" min-width="150">
                  <template #default="{ row }">
                    {{ formatDateTime(row.addedAt) }}
                  </template>
                </el-table-column>

                <el-table-column
                  v-if="!isClosed"
                  label="Thao tác"
                  width="85"
                  fixed="right"
                >
                  <template #default="{ row }">
                    <el-button
                      link
                      type="danger"
                      :disabled="row.inGroup"
                      :title="row.inGroup ? 'Sinh viên đang thuộc một nhóm' : ''"
                      @click="removeStudent(row)"
                    >
                      Gỡ
                    </el-button>
                  </template>
                </el-table-column>
              </el-table>
            </div>
          </div>

          <!-- Sinh viên chưa vào nhóm -->
          <section class="ungrouped-section">
            <div class="ungrouped-heading">
              <div class="ungrouped-heading-left">
                <div class="ungrouped-icon">
                  <el-icon><User /></el-icon>
                </div>

                <div>
                  <h3>Sinh viên chưa vào nhóm</h3>
                  <p>Danh sách sinh viên chưa được xếp vào nhóm thực hiện.</p>
                </div>
              </div>

              <el-tag type="info" effect="light">
                {{ ungroupedStudents.length }} sinh viên
              </el-tag>
            </div>

            <el-table
              v-if="ungroupedStudents.length > 0"
              :data="ungroupedStudents"
              row-key="studentId"
              stripe
            >
              <el-table-column
                prop="studentCode"
                label="Mã sinh viên"
                min-width="130"
              />

              <el-table-column
                prop="fullName"
                label="Họ và tên"
                min-width="180"
              />

              <el-table-column label="Lớp hành chính" min-width="140">
                <template #default="{ row }">
                  {{ row.administrativeClass ?? '—' }}
                </template>
              </el-table-column>

              <el-table-column label="Trạng thái tài khoản" min-width="150">
                <template #default="{ row }">
                  <el-tag
                    :type="row.isActive ? 'success' : 'danger'"
                    size="small"
                  >
                    {{ row.isActive ? 'Hoạt động' : 'Đã khóa' }}
                  </el-tag>
                </template>
              </el-table-column>

              <el-table-column label="Ngày thêm" min-width="150">
                <template #default="{ row }">
                  {{ formatDateTime(row.addedAt) }}
                </template>
              </el-table-column>

              <el-table-column
                v-if="!isClosed"
                label="Thao tác"
                width="85"
                fixed="right"
              >
                <template #default="{ row }">
                  <el-button
                    link
                    type="danger"
                    @click="removeStudent(row)"
                  >
                    Gỡ
                  </el-button>
                </template>
              </el-table-column>
            </el-table>

            <el-empty
              v-else
              :image-size="65"
              description="Tất cả sinh viên đang hiển thị đã vào nhóm"
            />
          </section>
        </div>

        <el-pagination
          v-if="stTotal > 0"
          v-model:current-page="stQuery.page"
          v-model:page-size="stQuery.pageSize"
          class="pager"
          background
          layout="total, sizes, prev, pager, next"
          :page-sizes="[10, 20, 50]"
          :total="stTotal"
          @current-change="loadStudents"
          @size-change="searchStudents"
        />
      </section>
    </template>

    <!-- Dialog phân công giảng viên -->
    <el-dialog
      v-model="lecturerDialog"
      title="Giảng viên phụ trách chính"
      width="480px"
      :close-on-click-modal="false"
      align-center
    >
      <LecturerSelect
        :key="lecturerKey"
        v-model="newLecturerId"
        :initial-label="cls?.mainLecturerName"
      />

      <p class="dialog-hint">
        Giảng viên cũ sẽ mất quyền phụ trách chính ngay. Thay đổi được ghi vào nhật ký hệ thống.
      </p>

      <template #footer>
        <el-button :disabled="busy" @click="lecturerDialog = false">
          Hủy
        </el-button>
        <el-button type="primary" :loading="busy" @click="saveLecturer">
          Lưu
        </el-button>
      </template>
    </el-dialog>

    <!-- Dialog sửa thông tin lớp -->
    <el-dialog
      v-model="editOpen"
      title="Chỉnh sửa thông tin lớp"
      width="650px"
      :close-on-click-modal="false"
      align-center
    >
      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-position="top"
        :disabled="busy"
        @submit.prevent="saveEdit"
      >
        <el-alert
          v-if="facultyLoadError"
          type="error"
          show-icon
          :closable="false"
          :title="facultyLoadError"
          class="mb"
        >
          <el-button size="small" :loading="loadingFaculties" @click="loadFaculties">
            Thử lại
          </el-button>
        </el-alert>

        <el-alert
          v-else-if="!loadingFaculties && !hasFaculties"
          type="info"
          show-icon
          :closable="false"
          class="mb"
        >
          Chưa có khoa. Vui lòng
          <RouterLink :to="{ name: 'admin-faculties' }">tạo khoa trước</RouterLink>.
        </el-alert>

        <el-form-item label="Khoa" prop="facultyId" :error="serverErrors.facultyId">
          <el-select
            v-model="form.facultyId"
            filterable
            placeholder="Chọn khoa"
            style="width: 100%"
            :loading="loadingFaculties"
            :disabled="!!facultyLoadError || !hasFaculties"
          >
            <el-option
              v-for="faculty in faculties"
              :key="faculty.id"
              :label="`${faculty.code} — ${faculty.name}`"
              :value="faculty.id"
            />
          </el-select>
        </el-form-item>

        <div class="form-grid">
          <el-form-item label="Mã lớp" prop="code" :error="serverErrors.code">
            <el-input v-model="form.code" maxlength="30" />
          </el-form-item>

          <el-form-item label="Tên lớp" prop="name" :error="serverErrors.name">
            <el-input v-model="form.name" maxlength="200" />
          </el-form-item>

          <el-form-item label="Học kỳ" prop="semester" :error="serverErrors.semester">
            <el-input v-model="form.semester" maxlength="20" />
          </el-form-item>

          <el-form-item label="Năm học" prop="academicYear" :error="serverErrors.academicYear">
            <el-input v-model="form.academicYear" maxlength="20" />
          </el-form-item>
        </div>

        <el-form-item label="Mô tả">
          <el-input
            v-model="form.description"
            type="textarea"
            :rows="3"
            maxlength="2000"
          />
        </el-form-item>

        <el-form-item label="Thời gian đăng ký" :error="serverErrors.registrationEnd">
          <el-date-picker
            v-model="form.period"
            type="datetimerange"
            range-separator="đến"
            start-placeholder="Bắt đầu"
            end-placeholder="Hạn đăng ký"
            format="DD/MM/YYYY HH:mm"
            style="width: 100%"
          />
        </el-form-item>

        <el-form-item
          label="Thời lượng giữ chỗ (giờ)"
          prop="reservationDurationHours"
          :error="serverErrors.reservationDurationHours"
        >
          <el-input-number
            v-model="form.reservationDurationHours"
            :min="1"
            :max="2160"
            :step="1"
            :precision="0"
            :value-on-clear="null"
            placeholder="Giải phóng thủ công"
            style="width: 100%"
          />
          <span class="form-hint">
            Xóa giá trị để chuyển sang giải phóng thủ công. Thời lượng tính từ lúc duyệt và chỉ áp dụng cho các lượt duyệt sau.
          </span>
        </el-form-item>

        <div class="form-grid">
          <el-form-item label="Số thành viên tối thiểu / nhóm" :error="serverErrors.minGroupSize">
            <el-input-number v-model="form.minGroupSize" :min="1" :max="20" />
          </el-form-item>

          <el-form-item label="Số thành viên tối đa / nhóm" prop="maxGroupSize" :error="serverErrors.maxGroupSize">
            <el-input-number v-model="form.maxGroupSize" :min="1" :max="20" />
          </el-form-item>
        </div>

        <el-form-item label="Quyền duyệt yêu cầu">
          <el-select v-model="form.approvalPolicy" style="width: 100%">
            <el-option
              v-for="(label, key) in APPROVAL_POLICY_LABELS"
              :key="key"
              :label="label"
              :value="key"
            />
          </el-select>
        </el-form-item>

        <el-form-item>
          <el-checkbox v-model="form.allowProposal">
            Cho phép sinh viên đề xuất chủ đề mới
          </el-checkbox>
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button :disabled="busy" @click="editOpen = false">
          Hủy
        </el-button>
        <el-button type="primary" :loading="busy" @click="saveEdit">
          Lưu thay đổi
        </el-button>
      </template>
    </el-dialog>

    <!-- Dialog thêm sinh viên -->
    <el-dialog
      v-model="addOpen"
      title="Thêm sinh viên vào lớp"
      width="760px"
      :close-on-click-modal="false"
      align-center
    >
      <div class="search-toolbar dialog-search">
        <el-input
          v-model="candQuery.keyword"
          clearable
          :prefix-icon="Search"
          placeholder="Tìm theo tên hoặc mã sinh viên..."
          @keyup.enter="searchCandidates"
          @clear="searchCandidates"
        />
        <el-button @click="searchCandidates">Tìm kiếm</el-button>
      </div>

      <el-alert
        v-if="candError"
        type="error"
        show-icon
        :closable="false"
        :title="candError"
        class="mb"
      >
        <el-button size="small" @click="loadCandidates">Thử lại</el-button>
      </el-alert>

      <div class="dialog-table">
        <el-table
          ref="tableRef"
          v-loading="candLoading"
          :data="cand"
          row-key="id"
          max-height="360"
          @selection-change="onSelectionChange"
        >
          <template #empty>
            <EmptyState
              v-if="!candError"
              :title="candQuery.keyword ? 'Không tìm thấy sinh viên phù hợp' : 'Không còn sinh viên nào có thể thêm'"
            />
          </template>

          <el-table-column type="selection" width="48" />
          <el-table-column prop="studentCode" label="Mã sinh viên" min-width="120" />
          <el-table-column prop="fullName" label="Họ và tên" min-width="170" />
          <el-table-column label="Lớp hành chính" min-width="130">
            <template #default="{ row }">
              {{ row.administrativeClass ?? '—' }}
            </template>
          </el-table-column>
        </el-table>
      </div>

      <el-pagination
        v-if="candTotal > 0"
        v-model:current-page="candQuery.page"
        v-model:page-size="candQuery.pageSize"
        class="pager"
        small
        background
        layout="total, prev, pager, next"
        :total="candTotal"
        @current-change="loadCandidates"
      />

      <template #footer>
        <div class="add-footer">
          <span class="selected-count">
            Đã chọn <strong>{{ selected.size }}</strong> sinh viên
          </span>

          <div>
            <el-button :disabled="adding" @click="addOpen = false">
              Hủy
            </el-button>
            <el-button
              type="primary"
              :loading="adding"
              :disabled="selected.size === 0"
              @click="addSelected"
            >
              Thêm vào lớp
            </el-button>
          </div>
        </div>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.class-detail-page {
  width: 100%;
  min-width: 0;
  padding-bottom: 30px;
  color: var(--app-text, #25334d);
}

.top-navigation {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 18px;
}

.back-link {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  color: #526581;
  font-size: 13px;
  font-weight: 600;
  text-decoration: none;
  transition: color .2s;
}

.back-link:hover {
  color: var(--app-primary, #635bdb);
}

/* Hero */

.class-hero {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 24px;
  padding: 28px 30px;
  margin-bottom: 20px;
  border: 1px solid #e3e9f3;
  border-radius: 16px;
  background:
    radial-gradient(circle at 95% 5%, rgba(110, 103, 230, .11), transparent 30%),
    linear-gradient(120deg, #fff 0%, #f8f9ff 100%);
  box-shadow: 0 4px 18px rgba(30, 50, 90, .045);
}

.hero-content {
  flex: 1;
  min-width: 0;
}

.hero-eyebrow {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 14px;
  color: #6b63cb;
  font-size: 11px;
  font-weight: 800;
  letter-spacing: 1.1px;
}

.hero-dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: #7268df;
}

.hero-title-row {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 16px;
}

.hero-title-row h1 {
  margin: 0;
  color: #202e49;
  font-size: clamp(22px, 3vw, 29px);
  font-weight: 800;
  line-height: 1.3;
  overflow-wrap: anywhere;
}

.hero-status {
  flex-shrink: 0;
}

.hero-meta {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 11px;
  margin-top: 11px;
  color: #718098;
  font-size: 13px;
}

.class-code {
  color: #5d59bd;
  font-weight: 700;
}

.meta-divider {
  width: 4px;
  height: 4px;
  border-radius: 50%;
  background: #b5bfd0;
}

.hero-description {
  margin: 17px 0 0;
  color: #718098;
  font-size: 13px;
  line-height: 1.6;
}

.hero-actions {
  display: flex;
  justify-content: flex-end;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  flex-shrink: 0;
}

/* Alerts */

.status-alert {
  margin-bottom: 18px;
}

.mb {
  margin-bottom: 16px;
}

/* Statistics */

.stats-grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 14px;
  margin-bottom: 20px;
}

.stat-card {
  display: flex;
  align-items: center;
  gap: 15px;
  min-width: 0;
  padding: 19px;
  border: 1px solid #e8ecf4;
  border-radius: 13px;
  background: #fff;
  box-shadow: 0 3px 12px rgba(25, 45, 80, .035);
  transition: transform .2s, box-shadow .2s;
}

.stat-card:hover {
  transform: translateY(-2px);
  box-shadow: 0 7px 18px rgba(25, 45, 80, .07);
}

.stat-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 46px;
  height: 46px;
  flex: 0 0 46px;
  border-radius: 12px;
  font-size: 21px;
}

.stat-primary .stat-icon {
  color: #675bd3;
  background: #efedff;
}

.stat-blue .stat-icon {
  color: #3f82cb;
  background: #eaf4ff;
}

.stat-orange .stat-icon {
  color: #d28a36;
  background: #fff4e6;
}

.stat-green .stat-icon {
  color: #2e9b70;
  background: #e8f8f0;
}

.stat-content {
  display: flex;
  flex-direction: column;
  min-width: 0;
  gap: 4px;
}

.stat-label {
  color: #75839a;
  font-size: 12px;
  font-weight: 600;
}

.stat-content strong {
  color: #263650;
  font-size: 26px;
  font-weight: 800;
  line-height: 1.15;
}

.stat-content small {
  color: #9aa5b6;
  font-size: 11px;
}

/* Cards */

.app-card {
  padding: 24px;
  margin-bottom: 20px;
  border: 1px solid #e7ebf2;
  border-radius: 15px;
  background: #fff;
  box-shadow: 0 3px 14px rgba(30, 50, 80, .035);
}

.section-heading {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 16px;
  margin-bottom: 23px;
}

.section-kicker {
  margin-bottom: 6px;
  color: #8179d6;
  font-size: 10px;
  font-weight: 800;
  letter-spacing: 1px;
}

.section-heading h2 {
  margin: 0;
  color: #25344f;
  font-size: 19px;
  font-weight: 750;
}

.section-heading p {
  margin: 6px 0 0;
  color: #8b97a9;
  font-size: 12px;
  line-height: 1.5;
}

/* Class information */

.info-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  border-top: 1px solid #edf0f5;
  border-left: 1px solid #edf0f5;
  border-radius: 9px;
  overflow: hidden;
}

.info-item {
  display: flex;
  flex-direction: column;
  justify-content: center;
  gap: 8px;
  min-height: 83px;
  padding: 15px 18px;
  border-right: 1px solid #edf0f5;
  border-bottom: 1px solid #edf0f5;
}

.info-item:nth-child(4n + 1),
.info-item:nth-child(4n + 2) {
  background: #fcfcfe;
}

.info-label {
  color: #8491a5;
  font-size: 11px;
  font-weight: 600;
}

.info-item strong {
  color: #34435c;
  font-size: 13px;
  font-weight: 700;
  line-height: 1.5;
  overflow-wrap: anywhere;
}

/* Students */

.students-section {
  overflow: hidden;
}

.students-heading {
  margin-bottom: 20px;
}

.search-toolbar {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 20px;
}

.search-toolbar .el-input {
  max-width: 400px;
}

.student-content {
  display: flex;
  flex-direction: column;
  gap: 19px;
  min-height: 120px;
}

.empty-wrapper {
  padding: 30px 0;
}

/* Group cards */

.student-group-card {
  overflow: hidden;
  border: 1px solid #e1e7f0;
  border-radius: 13px;
  background: #fff;
  transition: box-shadow .2s, border-color .2s;
}

.student-group-card:hover {
  border-color: #c9c9ed;
  box-shadow: 0 5px 16px rgba(45, 55, 100, .065);
}

.group-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 18px;
  min-height: 94px;
  padding: 17px 20px;
  border-bottom: 1px solid #e8ebf3;
  background: linear-gradient(110deg, #f1f2ff 0%, #f8f9ff 65%, #fff 100%);
}

.group-identity {
  display: flex;
  align-items: center;
  gap: 15px;
  min-width: 0;
}

.group-number {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 53px;
  height: 53px;
  flex: 0 0 53px;
  border-radius: 11px;
  background: #4d508e;
  color: #fff;
  font-size: 18px;
  font-weight: 800;
  box-shadow: 0 3px 8px rgba(60, 65, 130, .15);
}

.group-title {
  min-width: 0;
}

.group-title-row {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 9px;
}

.group-title h3 {
  margin: 0;
  color: #293957;
  font-size: 16px;
  font-weight: 750;
  overflow-wrap: anywhere;
}

.group-subtitle {
  display: block;
  margin-top: 7px;
  color: #8491a6;
  font-size: 12px;
}

.group-leader {
  display: flex;
  align-items: center;
  gap: 11px;
  flex-shrink: 0;
  min-width: 190px;
  padding: 10px 14px;
  border: 1px solid #e1e5ef;
  border-radius: 10px;
  background: #fff;
}

.leader-avatar {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 37px;
  height: 37px;
  flex: 0 0 37px;
  border-radius: 50%;
  background: #fff2df;
  color: #c68b38;
  font-size: 17px;
}

.group-leader > div:last-child {
  display: flex;
  flex-direction: column;
  min-width: 0;
  gap: 4px;
}

.leader-label {
  color: #99a3b3;
  font-size: 9px;
  font-weight: 800;
  letter-spacing: .6px;
}

.group-leader strong {
  color: #34435f;
  font-size: 12px;
  overflow-wrap: anywhere;
}

.group-table {
  width: 100%;
  overflow-x: auto;
}

.group-table :deep(.el-table) {
  --el-table-header-bg-color: #f7f8fc;
  --el-table-header-text-color: #56647c;
  --el-table-border-color: #edf0f5;
  --el-table-row-hover-bg-color: #f8f8ff;
}

.group-table :deep(.el-table th.el-table__cell) {
  font-size: 12px;
  font-weight: 700;
}

.group-table :deep(.el-table td.el-table__cell) {
  font-size: 12px;
}

/* Ungrouped students */

.ungrouped-section {
  overflow: hidden;
  border: 1px solid #e5eaf1;
  border-radius: 12px;
  background: #fff;
}

.ungrouped-heading {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
  padding: 17px 19px;
  border-bottom: 1px solid #edf0f5;
  background: #f9fafc;
}

.ungrouped-heading-left {
  display: flex;
  align-items: center;
  gap: 12px;
}

.ungrouped-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 39px;
  height: 39px;
  border-radius: 10px;
  background: #edf1f7;
  color: #70819b;
  font-size: 18px;
}

.ungrouped-heading h3 {
  margin: 0;
  color: #44536b;
  font-size: 14px;
  font-weight: 750;
}

.ungrouped-heading p {
  margin: 5px 0 0;
  color: #96a0af;
  font-size: 11px;
}

.ungrouped-section :deep(.el-table) {
  --el-table-header-bg-color: #f7f8fc;
  --el-table-border-color: #edf0f5;
}

/* Pagination */

.pager {
  display: flex;
  justify-content: flex-end;
  flex-wrap: wrap;
  margin-top: 20px;
}

/* Dialog */

.dialog-hint {
  margin: 14px 0 0;
  color: #8793a6;
  font-size: 12px;
  line-height: 1.6;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 16px;
}

.form-hint {
  display: block;
  width: 100%;
  margin-top: 7px;
  color: #8995a7;
  font-size: 11px;
  line-height: 1.5;
}

.dialog-search {
  margin-bottom: 15px;
}

.dialog-search .el-input {
  max-width: none;
  flex: 1;
}

.dialog-table {
  overflow-x: auto;
}

.add-footer {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
  flex-wrap: wrap;
}

.selected-count {
  color: #8591a3;
  font-size: 12px;
}

.selected-count strong {
  color: #635bd3;
  font-size: 16px;
}

/* Responsive */

@media (max-width: 1100px) {
  .stats-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .class-hero {
    flex-direction: column;
  }

  .hero-actions {
    justify-content: flex-start;
  }
}

@media (max-width: 767px) {
  .class-detail-page {
    padding-bottom: 20px;
  }

  .class-hero {
    padding: 20px 16px;
    border-radius: 12px;
  }

  .hero-title-row {
    flex-direction: column;
    align-items: flex-start;
  }

  .hero-title-row h1 {
    font-size: 21px;
  }

  .hero-actions {
    width: 100%;
    justify-content: flex-start;
  }

  .hero-actions .el-button {
    margin-left: 0;
  }

  .stats-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 9px;
  }

  .stat-card {
    gap: 10px;
    padding: 13px 10px;
  }

  .stat-icon {
    width: 37px;
    height: 37px;
    flex-basis: 37px;
    font-size: 17px;
  }

  .stat-content strong {
    font-size: 22px;
  }

  .stat-content small {
    font-size: 10px;
  }

  .app-card {
    padding: 17px 13px;
    border-radius: 12px;
  }

  .section-heading {
    align-items: flex-start;
    flex-direction: column;
    margin-bottom: 17px;
  }

  .section-heading h2 {
    font-size: 17px;
  }

  .info-grid {
    grid-template-columns: 1fr;
  }

  .info-item {
    min-height: 70px;
  }

  .search-toolbar {
    align-items: stretch;
  }

  .search-toolbar .el-input {
    max-width: none;
    flex: 1;
    min-width: 0;
  }

  .group-header {
    align-items: flex-start;
    flex-direction: column;
    padding: 15px;
  }

  .group-identity {
    align-items: flex-start;
  }

  .group-number {
    width: 45px;
    height: 45px;
    flex-basis: 45px;
    font-size: 16px;
  }

  .group-title h3 {
    font-size: 14px;
  }

  .group-leader {
    width: 100%;
    min-width: 0;
  }

  .ungrouped-heading {
    align-items: flex-start;
  }

  .ungrouped-heading p {
    line-height: 1.5;
  }

  .form-grid {
    grid-template-columns: 1fr;
    gap: 0;
  }

  .add-footer {
    align-items: flex-start;
    flex-direction: column;
  }

  .add-footer > div {
    display: flex;
    width: 100%;
    justify-content: flex-end;
  }
}

@media (max-width: 420px) {
  .stats-grid {
    grid-template-columns: 1fr 1fr;
  }

  .stat-card {
    align-items: flex-start;
    flex-direction: column;
  }

  .top-navigation {
    gap: 5px;
  }
}
</style>
