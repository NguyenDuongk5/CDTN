<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { toApiError, type ApiError } from '@/api/errors'
import { ROLE_TAG_TYPES, roleLabel } from '@/utils/roles'

const auth = useAuthStore()
const loading = ref(false)
const error = ref<ApiError | null>(null)
const saving = ref(false)
const formRef = ref<FormInstance>()
const form = reactive({ fullName: '', phone: '' })
const serverErrors = reactive<Record<string, string>>({})
const rules: FormRules = {
  fullName: [
    { required: true, whitespace: true, message: 'Vui lòng nhập họ và tên.', trigger: 'blur' },
    { max: 150, message: 'Họ và tên tối đa 150 ký tự.', trigger: 'blur' },
  ],
  phone: [
    { pattern: /^\+?[0-9]{8,15}$/, message: 'Số điện thoại phải gồm 8–15 chữ số và có thể bắt đầu bằng dấu +.', trigger: 'blur' },
  ],
}

/** Lấy dữ liệu mới nhất từ GET /api/auth/me thay vì chỉ dùng dữ liệu lúc đăng nhập. */
async function load() {
  loading.value = true
  error.value = null
  try {
    const user = await auth.fetchMe()
    form.fullName = user.fullName
    form.phone = user.phone ?? ''
  } catch (e) {
    const apiError = toApiError(e)
    if (!apiError.handled) error.value = apiError
  } finally {
    loading.value = false
  }
}

function clearServerErrors() {
  for (const key of Object.keys(serverErrors)) delete serverErrors[key]
}

async function save() {
  if (saving.value || !formRef.value) return
  clearServerErrors()
  if (!(await formRef.value.validate().catch(() => false))) return
  saving.value = true
  try {
    const result = await auth.updateProfile({
      fullName: form.fullName.trim(),
      phone: form.phone.trim() || null,
    })
    form.fullName = result.user.fullName
    form.phone = result.user.phone ?? ''
    ElMessage.success(result.message ?? 'Cập nhật hồ sơ thành công.')
  } catch (e) {
    const apiError = toApiError(e)
    if (apiError.handled) return
    let hasFieldError = false
    for (const [field, messages] of Object.entries(apiError.fieldErrors)) {
      serverErrors[field] = messages.join(' ')
      hasFieldError = true
    }
    if (!hasFieldError) error.value = apiError
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<template>
  <div>
    <div class="page-header">
      <h1>Hồ sơ cá nhân</h1>
      <p>Bạn có thể cập nhật họ tên và số điện thoại. Các thông tin quản trị khác chỉ được xem.</p>
    </div>

    <section class="app-card" v-loading="loading" aria-live="polite">
      <el-alert v-if="error" type="error" show-icon :closable="false" class="mb" :title="error.message">
        <el-button size="small" @click="load">Thử lại</el-button>
      </el-alert>

      <el-form v-if="auth.user" ref="formRef" :model="form" :rules="rules" label-position="top" class="profile-form" @submit.prevent="save">
        <el-form-item label="Họ và tên" prop="fullName" :error="serverErrors.fullName">
          <el-input v-model="form.fullName" maxlength="150" show-word-limit :disabled="saving" />
        </el-form-item>
        <el-form-item label="Số điện thoại" prop="phone" :error="serverErrors.phone">
          <el-input v-model="form.phone" maxlength="20" placeholder="Ví dụ: 0912345678 hoặc +84912345678" :disabled="saving" />
        </el-form-item>
        <el-button type="primary" native-type="submit" :loading="saving" :disabled="saving">Lưu thay đổi</el-button>
      </el-form>

      <el-descriptions v-if="auth.user" :column="1" border class="profile readonly-profile">
        <el-descriptions-item label="Tên đăng nhập">{{ auth.user.username }}</el-descriptions-item>
        <el-descriptions-item label="Email">
          <span v-if="auth.user.email">{{ auth.user.email }}</span>
          <span v-else class="text-muted">Chưa cập nhật</span>
        </el-descriptions-item>
        <el-descriptions-item label="Khoa">
          <span v-if="auth.user.facultyName">{{ auth.user.facultyCode }} — {{ auth.user.facultyName }}</span>
          <span v-else class="text-muted">Chưa cập nhật</span>
        </el-descriptions-item>
        <el-descriptions-item label="Vai trò">
          <el-tag :type="ROLE_TAG_TYPES[auth.user.role]" effect="light">{{ roleLabel(auth.user.role) }}</el-tag>
        </el-descriptions-item>
      </el-descriptions>

      <div class="actions">
        <RouterLink :to="{ name: 'change-password' }">
          <el-button type="primary" plain>Đổi mật khẩu</el-button>
        </RouterLink>
      </div>
    </section>
  </div>
</template>

<style scoped>
.profile {
  max-width: 640px;
}

.profile-form {
  max-width: 640px;
  margin-bottom: 24px;
}

.readonly-profile {
  margin-top: 8px;
}

.profile :deep(.el-descriptions__label) {
  width: 160px;
}

.actions {
  margin-top: 20px;
}

.mb {
  margin-bottom: 16px;
}
</style>
