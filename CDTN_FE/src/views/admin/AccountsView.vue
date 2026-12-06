<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Search } from '@element-plus/icons-vue'
import { adminApi } from '@/api/admin'
import { toApiError } from '@/api/errors'
import type { LecturerDto, StudentDto } from '@/api/types'
import { useFacultyCatalog } from '@/composables/useFacultyCatalog'
import { facultyLabel, isFacultySelected } from '@/utils/faculties'
import { notifyError } from '@/utils/notify'
import { formatDateTime } from '@/utils/labels'
import EmptyState from '@/components/EmptyState.vue'
import TempPasswordDialog from '@/components/TempPasswordDialog.vue'

const props = defineProps<{ kind: 'lecturer' | 'student' }>()
type Row = LecturerDto | StudentDto

const isLecturer = computed(() => props.kind === 'lecturer')
const noun = computed(() => (isLecturer.value ? 'giảng viên' : 'sinh viên'))
const { faculties, loadingFaculties, facultyLoadError, hasFaculties, loadFaculties } = useFacultyCatalog()
void loadFaculties()

const rows = ref<Row[]>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const query = reactive({ page: 1, pageSize: 10, keyword: '', status: 'all' as 'all' | 'active' | 'locked' })
let seq = 0

async function load() {
  const my = ++seq
  loading.value = true
  loadError.value = null
  try {
    const q = {
      page: query.page,
      pageSize: query.pageSize,
      keyword: query.keyword.trim() || undefined,
      isActive: query.status === 'all' ? undefined : query.status === 'active',
    }
    const res = isLecturer.value ? await adminApi.listLecturers(q) : await adminApi.listStudents(q)
    if (my !== seq) return
    rows.value = res.items
    total.value = res.total
  } catch (e) {
    if (my !== seq) return
    loadError.value = toApiError(e).message
  } finally {
    if (my === seq) loading.value = false
  }
}

function search() {
  query.page = 1
  void load()
}

watch(() => props.kind, () => {
  query.page = 1
  query.keyword = ''
  query.status = 'all'
  rows.value = []
  void load()
}, { immediate: true })

// ---------- Form tạo / sửa ----------
interface Form {
  facultyId: number | null
  username: string
  fullName: string
  email: string
  phone: string
  code: string
  extra1: string // Lecturer: khoa/bộ môn | Student: lớp hành chính
  extra2: string // Lecturer: học hàm/học vị | Student: ngành
  extra3: string // Student: khóa
}
const emptyForm = (): Form => ({ facultyId: null, username: '', fullName: '', email: '', phone: '', code: '', extra1: '', extra2: '', extra3: '' })

const dialogOpen = ref(false)
const editingId = ref<number | null>(null)
const form = reactive<Form>(emptyForm())
const formRef = ref<FormInstance>()
const saving = ref(false)
const serverErrors = reactive<Record<string, string>>({})

const rules = computed<FormRules<Form>>(() => ({
  username: editingId.value
    ? []
    : [
        { required: true, message: 'Vui lòng nhập tên đăng nhập.', trigger: 'blur' },
        { pattern: /^[A-Za-z0-9._-]{3,50}$/, message: '3–50 ký tự: chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang.', trigger: 'blur' },
      ],
  fullName: [{ required: true, whitespace: true, message: 'Vui lòng nhập họ và tên.', trigger: 'blur' }],
  facultyId: [{ required: true, type: 'number', message: 'Vui lòng chọn khoa.', trigger: 'change' }],
  email: [{ type: 'email', message: 'Email không hợp lệ.', trigger: 'blur' }],
  code: [{ required: true, whitespace: true, message: `Vui lòng nhập mã ${noun.value}.`, trigger: 'blur' }],
}))

const labels = computed(() =>
  isLecturer.value
    ? { code: 'Mã giảng viên', extra1: 'Bộ môn', extra2: 'Học hàm, học vị', extra3: '' }
    : { code: 'Mã sinh viên', extra1: 'Lớp hành chính', extra2: 'Ngành', extra3: 'Khóa' },
)

const orNull = (s: string) => s.trim() || null

function openCreate() {
  editingId.value = null
  Object.assign(form, emptyForm())
  clearServerErrors()
  dialogOpen.value = true
}

// Slot của el-table đưa vào `row` kiểu rộng (DefaultRow), nên các hàm nhận unknown rồi ép về Row.
function openEdit(raw: unknown) {
  const row = raw as Row
  editingId.value = row.id
  clearServerErrors()
  const l = row as LecturerDto
  const s = row as StudentDto
  Object.assign(form, {
    facultyId: row.facultyId,
    username: row.username,
    fullName: row.fullName,
    email: row.email ?? '',
    phone: row.phone ?? '',
    code: isLecturer.value ? l.lecturerCode : s.studentCode,
    extra1: (isLecturer.value ? l.department : s.administrativeClass) ?? '',
    extra2: (isLecturer.value ? l.academicTitle : s.major) ?? '',
    extra3: (isLecturer.value ? '' : s.cohort) ?? '',
  })
  dialogOpen.value = true
}

function clearServerErrors() {
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
}

const tempPassword = reactive({ open: false, username: '', password: '' })

async function save() {
  if (saving.value || !formRef.value) return
  clearServerErrors()
  if (!(await formRef.value.validate().catch(() => false))) return
  if (!isFacultySelected(form.facultyId)) return

  saving.value = true
  try {
    const common = { facultyId: form.facultyId, fullName: form.fullName.trim(), email: orNull(form.email), phone: orNull(form.phone) }
    const id = editingId.value
    if (isLecturer.value) {
      const p = { ...common, lecturerCode: form.code.trim(), department: orNull(form.extra1), academicTitle: orNull(form.extra2) }
      if (id) await adminApi.updateLecturer(id, p)
      else {
        const r = await adminApi.createLecturer({ ...p, username: form.username.trim() })
        showTemp(r.account.username, r.temporaryPassword)
      }
    } else {
      const p = {
        ...common,
        studentCode: form.code.trim(),
        administrativeClass: orNull(form.extra1),
        major: orNull(form.extra2),
        cohort: orNull(form.extra3),
      }
      if (id) await adminApi.updateStudent(id, p)
      else {
        const r = await adminApi.createStudent({ ...p, username: form.username.trim() })
        showTemp(r.account.username, r.temporaryPassword)
      }
    }
    dialogOpen.value = false
    ElMessage.success(id ? 'Đã cập nhật.' : `Đã tạo tài khoản ${noun.value}.`)
    await load()
  } catch (e) {
    const err = toApiError(e)
    if (err.handled) return
    // Lỗi theo trường của Backend => đưa về đúng ô nhập.
    const map: Record<string, string> = { lecturerCode: 'code', studentCode: 'code' }
    let shown = false
    for (const [field, msgs] of Object.entries(err.fieldErrors)) {
      serverErrors[map[field] ?? field] = msgs.join(' ')
      shown = true
    }
    if (!shown) notifyError(err)
  } finally {
    saving.value = false
  }
}

function showTemp(username: string, password: string) {
  Object.assign(tempPassword, { open: true, username, password })
}

// ---------- Khóa / đặt lại mật khẩu ----------
async function toggleActive(raw: unknown) {
  const row = raw as Row
  const lock = row.isActive
  try {
    await ElMessageBox.confirm(
      lock
        ? `Khóa tài khoản "${row.fullName}"? Người dùng sẽ bị đăng xuất và không thể đăng nhập cho đến khi được mở khóa.`
        : `Mở khóa tài khoản "${row.fullName}"?`,
      lock ? 'Khóa tài khoản' : 'Mở khóa tài khoản',
      { type: lock ? 'warning' : 'info', confirmButtonText: lock ? 'Khóa' : 'Mở khóa', cancelButtonText: 'Hủy' },
    )
  } catch {
    return
  }
  try {
    ElMessage.success((await adminApi.setUserActive(row.id, !lock)) ?? 'Đã cập nhật.')
    await load()
  } catch (e) {
    notifyError(e)
  }
}

async function resetPassword(raw: unknown) {
  const row = raw as Row
  try {
    await ElMessageBox.confirm(
      `Đặt lại mật khẩu cho "${row.fullName}"? Mật khẩu cũ sẽ mất hiệu lực, các phiên đăng nhập hiện tại bị đăng xuất.`,
      'Đặt lại mật khẩu',
      { type: 'warning', confirmButtonText: 'Đặt lại', cancelButtonText: 'Hủy' },
    )
  } catch {
    return
  }
  try {
    const r = await adminApi.resetPassword(row.id)
    showTemp(row.username, r.temporaryPassword)
    await load()
  } catch (e) {
    notifyError(e)
  }
}

const codeOf = (raw: unknown) => {
  const r = raw as Row
  return 'lecturerCode' in r ? r.lecturerCode : r.studentCode
}
const extraOf = (raw: unknown) => {
  const r = raw as Row
  return 'lecturerCode' in r ? r.department : r.administrativeClass
}
const facultyOf = (raw: unknown) => facultyLabel(raw as Row)
</script>

<template>
  <div>
    <div class="page-header">
      <h1>Quản lý tài khoản {{ noun }}</h1>
      <p>Tài khoản do quản trị viên cấp. Mật khẩu tạm được hệ thống tạo ngẫu nhiên và chỉ hiển thị một lần.</p>
    </div>

    <section class="app-card">
      <div class="toolbar">
        <el-input v-model="query.keyword" clearable :prefix-icon="Search" class="toolbar__search"
          :placeholder="`Tìm theo tên, mã, tên đăng nhập, email`" @keyup.enter="search" @clear="search" />
        <el-select v-model="query.status" class="toolbar__status" @change="search">
          <el-option label="Tất cả trạng thái" value="all" />
          <el-option label="Đang hoạt động" value="active" />
          <el-option label="Đã khóa" value="locked" />
        </el-select>
        <el-button @click="search">Tìm kiếm</el-button>
        <el-button type="primary" :icon="Plus" class="toolbar__add"
          :disabled="loadingFaculties || !!facultyLoadError || !hasFaculties" @click="openCreate">Thêm {{ noun }}</el-button>
      </div>

      <el-alert v-if="facultyLoadError" type="error" show-icon :closable="false" :title="facultyLoadError" class="mb">
        <el-button size="small" @click="loadFaculties">Tải lại danh sách khoa</el-button>
      </el-alert>
      <el-alert v-else-if="!loadingFaculties && !hasFaculties" type="warning" show-icon :closable="false"
        title="Chưa có khoa. Hãy tạo khoa trước khi thêm hoặc sửa tài khoản." class="mb">
        <RouterLink :to="{ name: 'admin-faculties' }"><el-button size="small">Đi đến quản lý khoa</el-button></RouterLink>
      </el-alert>

      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
        <el-button size="small" @click="load">Thử lại</el-button>
      </el-alert>

      <div class="table-wrap">
        <el-table v-loading="loading" :data="rows" row-key="id" stripe>
          <template #empty>
            <EmptyState v-if="!loadError" :title="query.keyword || query.status !== 'all' ? 'Không có kết quả phù hợp' : `Chưa có ${noun} nào`" />
          </template>
          <el-table-column :label="labels.code" min-width="120">
            <template #default="{ row }">{{ codeOf(row) }}</template>
          </el-table-column>
          <el-table-column prop="fullName" label="Họ và tên" min-width="170" />
          <el-table-column prop="username" label="Tên đăng nhập" min-width="130" />
          <el-table-column label="Khoa" min-width="210">
            <template #default="{ row }">
              <span :class="{ 'text-muted': !row.facultyId }">{{ facultyOf(row) }}</span>
            </template>
          </el-table-column>
          <el-table-column :label="labels.extra1" min-width="140">
            <template #default="{ row }">{{ extraOf(row) ?? '—' }}</template>
          </el-table-column>
          <el-table-column label="Email" min-width="190">
            <template #default="{ row }">{{ row.email ?? '—' }}</template>
          </el-table-column>
          <el-table-column label="Trạng thái" width="140">
            <template #default="{ row }">
              <el-tag :type="row.isActive ? 'success' : 'danger'" effect="light">{{ row.isActive ? 'Hoạt động' : 'Đã khóa' }}</el-tag>
              <el-tag v-if="row.mustChangePassword" type="warning" effect="plain" class="ml">Chưa đổi MK</el-tag>
            </template>
          </el-table-column>
          <el-table-column label="Ngày tạo" width="140">
            <template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template>
          </el-table-column>
          <el-table-column label="Thao tác" width="250" fixed="right">
            <template #default="{ row }">
              <el-button link type="primary" :disabled="loadingFaculties || !!facultyLoadError || !hasFaculties" @click="openEdit(row)">Sửa</el-button>
              <el-button link type="primary" @click="resetPassword(row)">Đặt lại MK</el-button>
              <el-button link :type="row.isActive ? 'danger' : 'success'" @click="toggleActive(row)">
                {{ row.isActive ? 'Khóa' : 'Mở khóa' }}
              </el-button>
            </template>
          </el-table-column>
        </el-table>
      </div>

      <el-pagination
        v-if="total > 0"
        v-model:current-page="query.page"
        v-model:page-size="query.pageSize"
        class="pager"
        background
        layout="total, sizes, prev, pager, next"
        :page-sizes="[10, 20, 50]"
        :total="total"
        @current-change="load"
        @size-change="search"
      />
    </section>

    <el-dialog v-model="dialogOpen" :title="editingId ? `Sửa thông tin ${noun}` : `Thêm ${noun}`" width="560px"
      :close-on-click-modal="false" align-center>
      <el-form ref="formRef" :model="form" :rules="rules" label-position="top" :disabled="saving" @submit.prevent="save">
        <el-form-item v-if="!editingId" label="Tên đăng nhập" prop="username" :error="serverErrors.username">
          <el-input v-model="form.username" maxlength="50" autocomplete="off" placeholder="Chữ không dấu, số, . _ -" />
        </el-form-item>
        <el-form-item :label="labels.code" prop="code" :error="serverErrors.code">
          <el-input v-model="form.code" maxlength="30" />
        </el-form-item>
        <el-form-item label="Khoa" prop="facultyId" :error="serverErrors.facultyId">
          <el-select v-model="form.facultyId" filterable placeholder="Chọn khoa" style="width: 100%"
            :loading="loadingFaculties" no-data-text="Chưa có khoa">
            <el-option v-for="faculty in faculties" :key="faculty.id" :label="`${faculty.code} — ${faculty.name}`" :value="faculty.id" />
          </el-select>
          <p v-if="editingId && form.facultyId === null" class="legacy-warning">Tài khoản cũ chưa có khoa. Vui lòng chọn khoa trước khi lưu.</p>
        </el-form-item>
        <el-form-item label="Họ và tên" prop="fullName" :error="serverErrors.fullName">
          <el-input v-model="form.fullName" maxlength="150" />
        </el-form-item>
        <div class="grid2">
          <el-form-item label="Email" prop="email" :error="serverErrors.email"><el-input v-model="form.email" maxlength="150" /></el-form-item>
          <el-form-item label="Số điện thoại" :error="serverErrors.phone"><el-input v-model="form.phone" maxlength="20" /></el-form-item>
          <el-form-item :label="labels.extra1"><el-input v-model="form.extra1" maxlength="150" /></el-form-item>
          <el-form-item :label="labels.extra2"><el-input v-model="form.extra2" maxlength="150" /></el-form-item>
          <el-form-item v-if="!isLecturer" :label="labels.extra3"><el-input v-model="form.extra3" maxlength="20" /></el-form-item>
        </div>
        <p v-if="!editingId" class="text-muted hint">Hệ thống sẽ tạo mật khẩu tạm ngẫu nhiên sau khi lưu.</p>
      </el-form>
      <template #footer>
        <el-button :disabled="saving" @click="dialogOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="saving" @click="save">Lưu</el-button>
      </template>
    </el-dialog>

    <TempPasswordDialog v-model="tempPassword.open" :username="tempPassword.username" :password="tempPassword.password" />
  </div>
</template>

<style scoped>
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 16px; }
.toolbar__search { flex: 1 1 260px; max-width: 380px; }
.toolbar__status { width: 180px; }
.toolbar__add { margin-left: auto; }
.table-wrap { overflow-x: auto; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.mb { margin-bottom: 16px; }
.ml { margin-left: 6px; }
.grid2 { display: grid; grid-template-columns: 1fr 1fr; gap: 0 16px; }
.hint { font-size: 13px; margin: 0; }
.legacy-warning { width: 100%; margin: 6px 0 0; color: var(--el-color-warning); font-size: 13px; }
@media (max-width: 600px) { .grid2 { grid-template-columns: 1fr; } .toolbar__add { margin-left: 0; } .toolbar__status { width: 100%; } }
</style>
