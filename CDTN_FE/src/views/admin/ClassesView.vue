<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { Plus, Search } from '@element-plus/icons-vue'
import { adminApi } from '@/api/admin'
import { toApiError } from '@/api/errors'
import type { ApprovalPolicy, ClassDto, ClassStatus } from '@/api/types'
import { APPROVAL_POLICY_LABELS, CLASS_STATUS_LABELS, CLASS_STATUS_TAG, formatDateTime } from '@/utils/labels'
import { notifyError } from '@/utils/notify'
import EmptyState from '@/components/EmptyState.vue'
import LecturerSelect from '@/components/LecturerSelect.vue'
import { useFacultyCatalog } from '@/composables/useFacultyCatalog'
import { facultyLabel, isFacultySelected } from '@/utils/faculties'
import { normalizeReservationDuration, validateReservationDuration } from '@/utils/reservationDeadline'

const router = useRouter()
const { faculties, loadingFaculties, facultyLoadError, hasFaculties, loadFaculties } = useFacultyCatalog()

const rows = ref<ClassDto[]>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const query = reactive({ page: 1, pageSize: 10, keyword: '', status: '' as '' | ClassStatus })
let seq = 0

async function load() {
  const my = ++seq
  loading.value = true
  loadError.value = null
  try {
    const res = await adminApi.listClasses({
      page: query.page,
      pageSize: query.pageSize,
      keyword: query.keyword.trim() || undefined,
      status: query.status || undefined,
    })
    if (my !== seq) return
    rows.value = res.items
    total.value = res.total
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
void load()

// ---------- Tạo lớp ----------
interface Form {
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
  mainLecturerId: number | null
  facultyId: number | null
  reservationDurationHours: number | null
}

const emptyForm = (): Form => ({
  code: '', name: '', semester: '', academicYear: '', description: '', period: null,
  minGroupSize: 1, maxGroupSize: 3, allowProposal: true, approvalPolicy: 'GROUP_LEADER', mainLecturerId: null, facultyId: null,
  reservationDurationHours: null,
})

const dialogOpen = ref(false)
const dialogKey = ref(0)
const form = reactive<Form>(emptyForm())
const formRef = ref<FormInstance>()
const saving = ref(false)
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

function openCreate() {
  Object.assign(form, emptyForm())
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  dialogKey.value++ // dựng lại ô chọn giảng viên để xóa trạng thái cũ
  dialogOpen.value = true
  if (!hasFaculties.value && !loadingFaculties.value) void loadFaculties()
}

async function save() {
  if (saving.value || !formRef.value) return
  for (const k of Object.keys(serverErrors)) delete serverErrors[k]
  if (!(await formRef.value.validate().catch(() => false))) return

  saving.value = true
  try {
    const created = await adminApi.createClass({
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
      approvalPolicy: form.approvalPolicy,
      mainLecturerId: form.mainLecturerId,
    })
    dialogOpen.value = false
    ElMessage.success('Đã tạo lớp chuyên đề (trạng thái nháp).')
    await router.push({ name: 'admin-class-detail', params: { id: created.id } })
  } catch (e) {
    const err = toApiError(e)
    if (err.handled) return
    const fields = Object.entries(err.fieldErrors)
    if (fields.length === 0) notifyError(err)
    for (const [f, msgs] of fields) serverErrors[f.charAt(0).toLowerCase() + f.slice(1)] = msgs.join(' ')
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <div>
    <div class="page-header">
      <h1>Lớp chuyên đề</h1>
      <p>Tạo lớp ở trạng thái nháp, phân công giảng viên phụ trách chính và thêm sinh viên, sau đó mở lớp.</p>
    </div>

    <section class="app-card">
      <div class="toolbar">
        <el-input v-model="query.keyword" clearable :prefix-icon="Search" class="toolbar__search"
          placeholder="Tìm theo mã, tên, học kỳ, năm học" @keyup.enter="search" @clear="search" />
        <el-select v-model="query.status" clearable placeholder="Tất cả trạng thái" class="toolbar__status" @change="search">
          <el-option v-for="(label, key) in CLASS_STATUS_LABELS" :key="key" :label="label" :value="key" />
        </el-select>
        <el-button @click="search">Tìm kiếm</el-button>
        <el-button type="primary" :icon="Plus" class="toolbar__add" @click="openCreate">Tạo lớp</el-button>
      </div>

      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
        <el-button size="small" @click="load">Thử lại</el-button>
      </el-alert>

      <div class="table-wrap">
        <el-table v-loading="loading" :data="rows" row-key="id" stripe @row-click="(r: ClassDto) => router.push({ name: 'admin-class-detail', params: { id: r.id } })">
          <el-table-column label="Khoa" min-width="170"><template #default="{ row }">{{ facultyLabel(row as ClassDto) }}</template></el-table-column>
          <template #empty>
            <EmptyState v-if="!loadError" :title="query.keyword || query.status ? 'Không có kết quả phù hợp' : 'Chưa có lớp chuyên đề nào'" />
          </template>
          <el-table-column prop="code" label="Mã lớp" min-width="110" />
          <el-table-column prop="name" label="Tên lớp" min-width="200" />
          <el-table-column label="Học kỳ" min-width="150">
            <template #default="{ row }">{{ row.semester }} · {{ row.academicYear }}</template>
          </el-table-column>
          <el-table-column label="GV phụ trách chính" min-width="170">
            <template #default="{ row }">{{ row.mainLecturerName ?? 'Chưa phân công' }}</template>
          </el-table-column>
          <el-table-column prop="studentCount" label="Sinh viên" width="100" align="center" />
          <el-table-column label="Hạn đăng ký" min-width="150">
            <template #default="{ row }">{{ formatDateTime(row.registrationEnd) }}</template>
          </el-table-column>
          <el-table-column label="Trạng thái" width="110">
            <template #default="{ row }">
              <el-tag :type="CLASS_STATUS_TAG[row.status as ClassStatus]" effect="light">{{ CLASS_STATUS_LABELS[row.status as ClassStatus] }}</el-tag>
            </template>
          </el-table-column>
          <el-table-column label="" width="90" fixed="right">
            <template #default="{ row }">
              <RouterLink :to="{ name: 'admin-class-detail', params: { id: row.id } }" @click.stop>Chi tiết</RouterLink>
            </template>
          </el-table-column>
        </el-table>
      </div>

      <el-pagination v-if="total > 0" v-model:current-page="query.page" v-model:page-size="query.pageSize" class="pager"
        background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="total"
        @current-change="load" @size-change="search" />
    </section>

    <el-dialog v-model="dialogOpen" title="Tạo lớp chuyên đề" width="620px" :close-on-click-modal="false" align-center>
      <el-form ref="formRef" :model="form" :rules="rules" label-position="top" :disabled="saving" @submit.prevent="save">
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
          <el-form-item label="Học kỳ" prop="semester" :error="serverErrors.semester"><el-input v-model="form.semester" maxlength="20" placeholder="VD: HK1" /></el-form-item>
          <el-form-item label="Năm học" prop="academicYear" :error="serverErrors.academicYear"><el-input v-model="form.academicYear" maxlength="20" placeholder="VD: 2026-2027" /></el-form-item>
        </div>
        <el-form-item label="Mô tả"><el-input v-model="form.description" type="textarea" :rows="2" maxlength="2000" /></el-form-item>
        <el-form-item label="Thời gian đăng ký" :error="serverErrors.registrationEnd">
          <el-date-picker v-model="form.period" type="datetimerange" range-separator="đến" start-placeholder="Bắt đầu"
            end-placeholder="Hạn đăng ký" format="DD/MM/YYYY HH:mm" style="width: 100%" />
        </el-form-item>
        <el-form-item label="Thời lượng giữ chỗ (giờ)" prop="reservationDurationHours" :error="serverErrors.reservationDurationHours">
          <el-input-number v-model="form.reservationDurationHours" :min="1" :max="2160" :step="1" :precision="0"
            :value-on-clear="null" placeholder="Giải phóng thủ công" style="width: 100%" />
          <span class="text-muted tip">Để trống nếu chỉ giải phóng thủ công. Thời lượng tính từ lúc duyệt yêu cầu và thay đổi chỉ áp dụng cho các lượt duyệt sau.</span>
        </el-form-item>
        <div class="grid2">
          <el-form-item label="Số thành viên tối thiểu / nhóm" :error="serverErrors.minGroupSize">
            <el-input-number v-model="form.minGroupSize" :min="1" :max="20" />
            <span class="text-muted tip">1 = cho phép làm cá nhân</span>
          </el-form-item>
          <el-form-item label="Số thành viên tối đa / nhóm" prop="maxGroupSize" :error="serverErrors.maxGroupSize">
            <el-input-number v-model="form.maxGroupSize" :min="1" :max="20" />
          </el-form-item>
        </div>
        <el-form-item label="Quyền duyệt yêu cầu">
          <el-select v-model="form.approvalPolicy" style="width: 100%">
            <el-option v-for="(label, key) in APPROVAL_POLICY_LABELS" :key="key" :label="label" :value="key" />
          </el-select>
        </el-form-item>
        <el-form-item><el-checkbox v-model="form.allowProposal">Cho phép sinh viên đề xuất chủ đề mới</el-checkbox></el-form-item>
        <el-form-item label="Giảng viên phụ trách chính (có thể phân công sau)" :error="serverErrors.mainLecturerId">
          <LecturerSelect :key="dialogKey" v-model="form.mainLecturerId" />
        </el-form-item>
        <p class="text-muted hint">Các giá trị mặc định (số thành viên, quyền duyệt) là giả định, chờ xác nhận quy định của khoa.</p>
      </el-form>
      <template #footer>
        <el-button :disabled="saving" @click="dialogOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="saving" @click="save">Tạo lớp</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 16px; }
.toolbar__search { flex: 1 1 260px; max-width: 380px; }
.toolbar__status { width: 180px; }
.toolbar__add { margin-left: auto; }
.table-wrap { overflow-x: auto; }
.table-wrap :deep(.el-table__row) { cursor: pointer; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.mb { margin-bottom: 16px; }
.grid2 { display: grid; grid-template-columns: 1fr 1fr; gap: 0 16px; }
.tip { margin-left: 10px; font-size: 12px; }
.hint { font-size: 12px; margin: 0; }
@media (max-width: 600px) { .grid2 { grid-template-columns: 1fr; } .toolbar__add { margin-left: 0; } .toolbar__status { width: 100%; } }
</style>
