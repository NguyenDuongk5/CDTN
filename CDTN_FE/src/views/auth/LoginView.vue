<script setup lang="ts">
import { reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { FormInstance, FormRules } from 'element-plus'
import { Lock, User } from '@element-plus/icons-vue'
import { useAuthStore } from '@/stores/auth'
import { toApiError } from '@/api/errors'
import { ErrorCodes, type LoginPayload } from '@/api/types'
import { postLoginTarget } from '@/router/guard'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

const formRef = ref<FormInstance>()
const form = reactive<LoginPayload>({ username: '', password: '' })
const submitting = ref(false)
const errorMessage = ref<string | null>(null)
const errorType = ref<'error' | 'warning'>('error')

const rules: FormRules<LoginPayload> = {
  username: [
    { required: true, whitespace: true, message: 'Vui lòng nhập tên đăng nhập.', trigger: 'blur' },
    { max: 50, message: 'Tên đăng nhập tối đa 50 ký tự.', trigger: 'blur' },
  ],
  password: [
    { required: true, message: 'Vui lòng nhập mật khẩu.', trigger: 'blur' },
    { max: 128, message: 'Mật khẩu quá dài.', trigger: 'blur' },
  ],
}

async function onSubmit() {
  if (submitting.value || !formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  submitting.value = true
  errorMessage.value = null
  try {
    await auth.login({ username: form.username.trim(), password: form.password })
    const target = postLoginTarget(route.query.redirect, auth.snapshot(), (p) => router.resolve(p))
    await router.replace(target)
  } catch (error) {
    const e = toApiError(error)
    form.password = ''
    errorType.value = e.code === ErrorCodes.INVALID_CREDENTIALS || e.code === ErrorCodes.ACCOUNT_LOCKED ? 'error' : 'warning'
    errorMessage.value = e.allFieldMessages()[0] ?? e.message
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <section class="login" aria-labelledby="login-title">
    <header class="login__header">
      <h1 id="login-title">Đăng nhập</h1>
      <p>Sử dụng tài khoản do quản trị viên cấp.</p>
    </header>

    <el-alert
      v-if="auth.bootError && !errorMessage"
      type="warning"
      show-icon
      :closable="false"
      class="login__alert"
      :title="auth.bootError.message"
    />
    <el-alert
      v-if="errorMessage"
      :type="errorType"
      show-icon
      :closable="false"
      class="login__alert"
      role="alert"
      :title="errorMessage"
    />

    <el-form
      ref="formRef"
      :model="form"
      :rules="rules"
      label-position="top"
      size="large"
      :disabled="submitting"
      @submit.prevent="onSubmit"
    >
      <el-form-item label="Tên đăng nhập" prop="username">
        <el-input
          v-model="form.username"
          :prefix-icon="User"
          autocomplete="username"
          placeholder="Nhập tên đăng nhập"
          maxlength="50"
          autofocus
        />
      </el-form-item>
      <el-form-item label="Mật khẩu" prop="password">
        <el-input
          v-model="form.password"
          :prefix-icon="Lock"
          type="password"
          show-password
          autocomplete="current-password"
          placeholder="Nhập mật khẩu"
          maxlength="128"
        />
      </el-form-item>
      <el-button type="primary" native-type="submit" class="login__submit" :loading="submitting">
        {{ submitting ? 'Đang đăng nhập…' : 'Đăng nhập' }}
      </el-button>
    </el-form>

    <p class="login__help text-muted">Quên mật khẩu hoặc chưa có tài khoản? Vui lòng liên hệ quản trị viên hệ thống.</p>
  </section>
</template>

<style scoped>
.login {
  width: 100%;
  max-width: 400px;
}

.login__header h1 {
  margin: 0;
  font-size: 28px;
  font-weight: 700;
}

.login__header p {
  margin: 8px 0 28px;
  color: var(--app-text-muted);
}

.login__alert {
  margin-bottom: 20px;
}

.login__submit {
  width: 100%;
  margin-top: 8px;
}

.login__help {
  margin-top: 24px;
  font-size: 13px;
  line-height: 1.6;
  text-align: center;
}

@media (max-width: 900px) {
  .login {
    background: var(--app-surface);
    border: 1px solid var(--app-border);
    border-radius: var(--app-radius);
    box-shadow: var(--app-shadow);
    padding: 28px 22px;
  }
}
</style>
