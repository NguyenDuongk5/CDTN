<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormItemRule, type FormRules } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { toApiError } from '@/api/errors'
import { ErrorCodes } from '@/api/types'
import { validatePassword } from '@/utils/passwordPolicy'
import { homePathFor } from '@/utils/roles'
import PasswordRuleList from '@/components/PasswordRuleList.vue'

interface ChangePasswordForm {
  currentPassword: string
  newPassword: string
  confirmPassword: string
}

const auth = useAuthStore()
const router = useRouter()

const formRef = ref<FormInstance>()
const form = reactive<ChangePasswordForm>({ currentPassword: '', newPassword: '', confirmPassword: '' })
const submitting = ref(false)
const errorMessage = ref<string | null>(null)
/** Lỗi theo trường do Backend trả về (vd: errors.newPassword). */
const serverErrors = reactive<Partial<Record<keyof ChangePasswordForm, string>>>({})

const isFirstChange = computed(() => auth.mustChangePassword)

const newPasswordValidator: FormItemRule['validator'] = (_rule, value: string, callback) => {
  const errors = validatePassword(value, auth.user?.username)
  if (errors.length) return callback(new Error(errors[0]))
  if (value && value === form.currentPassword) return callback(new Error('Mật khẩu mới phải khác mật khẩu hiện tại.'))
  callback()
}

const confirmValidator: FormItemRule['validator'] = (_rule, value: string, callback) => {
  if (!value) return callback(new Error('Vui lòng nhập lại mật khẩu mới.'))
  if (value !== form.newPassword) return callback(new Error('Mật khẩu nhập lại không khớp.'))
  callback()
}

const rules: FormRules<ChangePasswordForm> = {
  currentPassword: [{ required: true, message: 'Vui lòng nhập mật khẩu hiện tại.', trigger: 'blur' }],
  newPassword: [{ validator: newPasswordValidator, trigger: 'blur' }],
  confirmPassword: [{ validator: confirmValidator, trigger: 'blur' }],
}

function clearServerErrors() {
  for (const key of Object.keys(serverErrors) as (keyof ChangePasswordForm)[]) delete serverErrors[key]
}

async function onSubmit() {
  if (submitting.value || !formRef.value) return
  clearServerErrors()
  errorMessage.value = null
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  submitting.value = true
  try {
    const wasFirst = isFirstChange.value
    const { message } = await auth.changePassword({
      currentPassword: form.currentPassword,
      newPassword: form.newPassword,
    })
    formRef.value.resetFields()
    ElMessage.success(message ?? 'Đổi mật khẩu thành công.')
    if (wasFirst) await router.replace(homePathFor(auth.role))
  } catch (error) {
    const e = toApiError(error)
    if (e.handled) return
    if (e.code === ErrorCodes.INVALID_CURRENT_PASSWORD) {
      serverErrors.currentPassword = e.message
      form.currentPassword = ''
    } else if (e.fieldError('newPassword')) {
      serverErrors.newPassword = e.fieldError('newPassword')
    } else if (e.fieldError('currentPassword')) {
      serverErrors.currentPassword = e.fieldError('currentPassword')
    } else {
      errorMessage.value = e.message
    }
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <div>
    <div class="page-header">
      <h1>Đổi mật khẩu</h1>
      <p v-if="isFirstChange">Đây là lần đăng nhập đầu tiên. Vui lòng đặt mật khẩu mới để tiếp tục sử dụng hệ thống.</p>
      <p v-else>Sau khi đổi mật khẩu, các thiết bị khác đang đăng nhập tài khoản này sẽ bị đăng xuất.</p>
    </div>

    <section class="app-card change-password" aria-label="Biểu mẫu đổi mật khẩu">
      <el-alert v-if="errorMessage" type="error" show-icon :closable="false" role="alert" class="mb" :title="errorMessage" />

      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-position="top"
        :disabled="submitting"
        @submit.prevent="onSubmit"
      >
        <!-- Trường ẩn giúp trình quản lý mật khẩu của trình duyệt gắn đúng tài khoản -->
        <input type="text" name="username" :value="auth.user?.username" autocomplete="username" hidden readonly />

        <el-form-item label="Mật khẩu hiện tại" prop="currentPassword" :error="serverErrors.currentPassword">
          <el-input
            v-model="form.currentPassword"
            type="password"
            show-password
            autocomplete="current-password"
            maxlength="128"
            placeholder="Nhập mật khẩu hiện tại"
          />
        </el-form-item>

        <el-form-item label="Mật khẩu mới" prop="newPassword" :error="serverErrors.newPassword">
          <el-input
            v-model="form.newPassword"
            type="password"
            show-password
            autocomplete="new-password"
            maxlength="128"
            placeholder="Nhập mật khẩu mới"
          />
        </el-form-item>
        <PasswordRuleList :password="form.newPassword" :username="auth.user?.username" />

        <el-form-item label="Nhập lại mật khẩu mới" prop="confirmPassword">
          <el-input
            v-model="form.confirmPassword"
            type="password"
            show-password
            autocomplete="new-password"
            maxlength="128"
            placeholder="Nhập lại mật khẩu mới"
          />
        </el-form-item>

        <el-button type="primary" native-type="submit" :loading="submitting">
          {{ submitting ? 'Đang lưu…' : 'Đổi mật khẩu' }}
        </el-button>
      </el-form>
    </section>
  </div>
</template>

<style scoped>
.change-password {
  max-width: 560px;
}

.mb {
  margin-bottom: 18px;
}
</style>
