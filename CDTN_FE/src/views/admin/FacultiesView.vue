<script setup lang="ts">
import { reactive, ref } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { Edit, Plus } from '@element-plus/icons-vue'
import { adminApi } from '@/api/admin'
import { toApiError } from '@/api/errors'
import type { FacultyDto, FacultyPayload } from '@/api/types'
import { facultyFieldErrors } from '@/utils/faculties'
import { notifyError } from '@/utils/notify'
import EmptyState from '@/components/EmptyState.vue'

const rows = ref<FacultyDto[]>([])
const loading = ref(false)
const loadError = ref<string | null>(null)
let sequence = 0

async function load() {
  const current = ++sequence
  loading.value = true
  loadError.value = null
  try {
    const result = await adminApi.listFaculties()
    if (current === sequence) rows.value = result
  } catch (error) {
    if (current === sequence) {
      rows.value = []
      loadError.value = toApiError(error).message
    }
  } finally {
    if (current === sequence) loading.value = false
  }
}

const dialogOpen = ref(false)
const editingId = ref<number | null>(null)
const saving = ref(false)
const formRef = ref<FormInstance>()
const form = reactive<FacultyPayload>({ code: '', name: '' })
const serverErrors = reactive({ code: '', name: '' })
const rules: FormRules<FacultyPayload> = {
  code: [{ required: true, whitespace: true, message: 'Vui lòng nhập mã khoa.', trigger: 'blur' }],
  name: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên khoa.', trigger: 'blur' }],
}

function clearErrors() {
  serverErrors.code = ''
  serverErrors.name = ''
}

function openCreate() {
  editingId.value = null
  Object.assign(form, { code: '', name: '' })
  clearErrors()
  dialogOpen.value = true
}

function openEdit(raw: unknown) {
  const row = raw as FacultyDto
  editingId.value = row.id
  Object.assign(form, { code: row.code, name: row.name })
  clearErrors()
  dialogOpen.value = true
}

async function save() {
  if (saving.value || !formRef.value) return
  clearErrors()
  if (!(await formRef.value.validate().catch(() => false))) return
  saving.value = true
  try {
    const payload = { code: form.code.trim(), name: form.name.trim() }
    if (editingId.value) await adminApi.updateFaculty(editingId.value, payload)
    else await adminApi.createFaculty(payload)
    dialogOpen.value = false
    ElMessage.success(editingId.value ? 'Đã cập nhật khoa.' : 'Đã tạo khoa.')
    await load()
  } catch (error) {
    const apiError = toApiError(error)
    if (apiError.handled) return
    Object.assign(serverErrors, facultyFieldErrors(apiError))
    if (!serverErrors.code && !serverErrors.name) notifyError(apiError)
  } finally {
    saving.value = false
  }
}

void load()
</script>

<template>
  <div>
    <div class="page-header">
      <h1>Quản lý khoa</h1>
      <p>Danh mục khoa dùng khi tạo và cập nhật tài khoản giảng viên, sinh viên.</p>
    </div>

    <section class="app-card">
      <div class="toolbar">
        <el-button type="primary" :icon="Plus" @click="openCreate">Thêm khoa</el-button>
      </div>

      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
        <el-button size="small" @click="load">Thử lại</el-button>
      </el-alert>

      <el-table v-loading="loading" :data="rows" row-key="id" stripe>
        <template #empty>
          <EmptyState v-if="!loadError" title="Chưa có khoa nào" description="Hãy tạo khoa trước khi cấp tài khoản giảng viên hoặc sinh viên." />
        </template>
        <el-table-column prop="code" label="Mã khoa" min-width="160" />
        <el-table-column prop="name" label="Tên khoa" min-width="280" />
        <el-table-column label="Thao tác" width="120" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" :icon="Edit" @click="openEdit(row)">Sửa</el-button>
          </template>
        </el-table-column>
      </el-table>
    </section>

    <el-dialog v-model="dialogOpen" :title="editingId ? 'Sửa khoa' : 'Thêm khoa'" width="520px"
      :close-on-click-modal="false" align-center>
      <el-form ref="formRef" :model="form" :rules="rules" label-position="top" :disabled="saving" @submit.prevent="save">
        <el-form-item label="Mã khoa" prop="code" :error="serverErrors.code">
          <el-input v-model="form.code" maxlength="30" placeholder="VD: CNTT" />
        </el-form-item>
        <el-form-item label="Tên khoa" prop="name" :error="serverErrors.name">
          <el-input v-model="form.name" maxlength="150" placeholder="VD: Công nghệ thông tin" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button :disabled="saving" @click="dialogOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="saving" :disabled="saving" @click="save">Lưu</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.toolbar { display: flex; justify-content: flex-end; margin-bottom: 16px; }
.mb { margin-bottom: 16px; }
</style>
