
<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import {
  ElMessage,
  type FormInstance,
  type FormItemRule,
  type FormRules,
} from 'element-plus'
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
const form = reactive<ChangePasswordForm>({
  currentPassword: '',
  newPassword: '',
  confirmPassword: '',
})

const submitting = ref(false)
const errorMessage = ref<string | null>(null)

const serverErrors = reactive<
  Partial<Record<keyof ChangePasswordForm, string>>
>({})

const isFirstChange = computed(() => auth.mustChangePassword)

const newPasswordValidator: FormItemRule['validator'] = (
  _rule,
  value: string,
  callback,
) => {
  const errors = validatePassword(value, auth.user?.username)

  if (errors.length) {
    return callback(new Error(errors[0]))
  }

  if (value && value === form.currentPassword) {
    return callback(
      new Error('Mật khẩu mới phải khác mật khẩu hiện tại.'),
    )
  }

  callback()
}

const confirmValidator: FormItemRule['validator'] = (
  _rule,
  value: string,
  callback,
) => {
  if (!value) {
    return callback(new Error('Vui lòng nhập lại mật khẩu mới.'))
  }

  if (value !== form.newPassword) {
    return callback(new Error('Mật khẩu nhập lại không khớp.'))
  }

  callback()
}

const rules: FormRules<ChangePasswordForm> = {
  currentPassword: [
    {
      required: true,
      message: 'Vui lòng nhập mật khẩu hiện tại.',
      trigger: 'blur',
    },
  ],
  newPassword: [
    {
      validator: newPasswordValidator,
      trigger: 'blur',
    },
  ],
  confirmPassword: [
    {
      validator: confirmValidator,
      trigger: 'blur',
    },
  ],
}

function clearServerErrors() {
  for (const key of Object.keys(serverErrors) as (
    keyof ChangePasswordForm
  )[]) {
    delete serverErrors[key]
  }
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

    if (wasFirst) {
      await router.replace(homePathFor(auth.role))
    }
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
  <div class="change-password-page">

    <!-- Page heading -->
    <div class="page-header password-heading">
      <div>
        <h1>Đổi mật khẩu</h1>
        <p>
          Quản lý mật khẩu và bảo vệ tài khoản CDTN của bạn.
        </p>
      </div>
    </div>

    <!-- Security hero -->
    <section class="security-hero">
      <div class="hero-decoration hero-circle-one"></div>
      <div class="hero-decoration hero-circle-two"></div>

      <div class="security-hero-content">
        <div class="security-badge">
          <span class="badge-dot"></span>
          BẢO MẬT TÀI KHOẢN
        </div>

        <h2>
          {{ isFirstChange ? 'Thiết lập mật khẩu mới' : 'Bảo vệ tài khoản của bạn' }}
        </h2>

        <p v-if="isFirstChange">
          Đây là lần đăng nhập đầu tiên. Vui lòng tạo mật khẩu mới
          để tiếp tục sử dụng hệ thống CDTN.
        </p>

        <p v-else>
          Hãy sử dụng mật khẩu mạnh và không chia sẻ mật khẩu
          với người khác để bảo vệ thông tin của bạn.
        </p>
      </div>

      <div class="hero-security-illustration" aria-hidden="true">
        <div class="shield-shape">
          <span class="shield-lock">✓</span>
        </div>
        <span class="orbit orbit-one"></span>
        <span class="orbit orbit-two"></span>
      </div>
    </section>

    <!-- Main content -->
    <div class="password-layout">

      <!-- Password form -->
      <section class="password-card">
        <div class="card-heading">
          <div class="heading-icon">
            <span>🔐</span>
          </div>

          <div>
            <h3>Thay đổi mật khẩu</h3>
            <p>Nhập thông tin để thiết lập mật khẩu mới.</p>
          </div>
        </div>

        <el-alert
          v-if="errorMessage"
          type="error"
          show-icon
          :closable="false"
          role="alert"
          class="form-error"
          :title="errorMessage"
        />

        <el-form
          ref="formRef"
          :model="form"
          :rules="rules"
          label-position="top"
          :disabled="submitting"
          class="password-form"
          @submit.prevent="onSubmit"
        >
          <!-- Browser password manager -->
          <input
            type="text"
            name="username"
            :value="auth.user?.username"
            autocomplete="username"
            hidden
            readonly
          />

          <el-form-item
            label="Mật khẩu hiện tại"
            prop="currentPassword"
            :error="serverErrors.currentPassword"
          >
            <el-input
              v-model="form.currentPassword"
              type="password"
              show-password
              autocomplete="current-password"
              maxlength="128"
              placeholder="Nhập mật khẩu hiện tại"
              size="large"
            />
          </el-form-item>

          <el-form-item
            label="Mật khẩu mới"
            prop="newPassword"
            :error="serverErrors.newPassword"
          >
            <el-input
              v-model="form.newPassword"
              type="password"
              show-password
              autocomplete="new-password"
              maxlength="128"
              placeholder="Nhập mật khẩu mới"
              size="large"
            />
          </el-form-item>

          <!-- Password requirements -->
          <div class="password-rules">
            <div class="rules-heading">
              <strong>Yêu cầu mật khẩu</strong>
              <span>Kiểm tra tự động</span>
            </div>

            <PasswordRuleList
              :password="form.newPassword"
              :username="auth.user?.username"
            />
          </div>

          <el-form-item
            label="Xác nhận mật khẩu mới"
            prop="confirmPassword"
          >
            <el-input
              v-model="form.confirmPassword"
              type="password"
              show-password
              autocomplete="new-password"
              maxlength="128"
              placeholder="Nhập lại mật khẩu mới"
              size="large"
            />
          </el-form-item>

          <div class="form-note">
            <span class="note-icon">i</span>
            <span>
              Sau khi đổi mật khẩu thành công, các thiết bị khác
              đang đăng nhập tài khoản này sẽ bị đăng xuất.
            </span>
          </div>

          <div class="form-actions">
            <el-button
              type="primary"
              native-type="submit"
              :loading="submitting"
              :disabled="submitting"
              class="submit-button"
              size="large"
            >
              {{ submitting ? 'Đang xử lý...' : 'Xác nhận đổi mật khẩu' }}
            </el-button>
          </div>
        </el-form>
      </section>

      <!-- Security information -->
      <aside class="security-sidebar">
        <section class="security-info-card">
          <div class="info-icon">🛡️</div>

          <h3>Mẹo bảo mật</h3>

          <p>
            Một mật khẩu tốt giúp bảo vệ tài khoản và dữ liệu
            chuyên đề của bạn.
          </p>

          <div class="security-tips">
            <div class="tip-item">
              <span class="tip-check">✓</span>
              <span>Sử dụng mật khẩu riêng biệt.</span>
            </div>

            <div class="tip-item">
              <span class="tip-check">✓</span>
              <span>Không chia sẻ mật khẩu cho người khác.</span>
            </div>

            <div class="tip-item">
              <span class="tip-check">✓</span>
              <span>Tránh sử dụng thông tin cá nhân dễ đoán.</span>
            </div>

            <div class="tip-item">
              <span class="tip-check">✓</span>
              <span>Đăng xuất khi sử dụng máy tính công cộng.</span>
            </div>
          </div>
        </section>

        <section class="security-notice">
          <div class="notice-icon">!</div>
          <div>
            <strong>Lưu ý quan trọng</strong>
            <p>
              Không sử dụng mật khẩu CDTN trùng với mật khẩu
              email hoặc các tài khoản cá nhân khác.
            </p>
          </div>
        </section>
      </aside>

    </div>
  </div>
</template>

<style scoped>
.change-password-page {
  width: 100%;
  max-width: 1500px;
  margin: 0 auto;
}

.password-heading {
  margin-bottom: 22px;
}

/* Hero */
.security-hero {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: space-between;
  min-height: 180px;
  padding: 30px 38px;
  margin-bottom: 24px;
  overflow: hidden;
  border-radius: 18px;
  color: #fff;
  background: linear-gradient(
    115deg,
    #172b55 0%,
    #244c91 55%,
    #356ae6 100%
  );
  box-shadow: 0 12px 30px rgba(35, 73, 145, 0.12);
}

.security-hero-content {
  position: relative;
  z-index: 2;
  max-width: 650px;
}

.security-badge {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  color: #cbdcff;
  font-size: 11px;
  font-weight: 750;
  letter-spacing: 1.5px;
}

.badge-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #75e0ac;
  box-shadow: 0 0 10px rgba(117, 224, 172, 0.5);
}

.security-hero h2 {
  margin: 15px 0 9px;
  color: #fff;
  font-size: 26px;
  font-weight: 750;
  line-height: 1.3;
}

.security-hero p {
  max-width: 570px;
  margin: 0;
  color: #d4e1ff;
  font-size: 13px;
  line-height: 1.7;
}

.hero-decoration {
  position: absolute;
  border: 1px solid rgba(255, 255, 255, 0.09);
  border-radius: 50%;
  pointer-events: none;
}

.hero-circle-one {
  width: 300px;
  height: 300px;
  top: -190px;
  right: 20%;
}

.hero-circle-two {
  width: 250px;
  height: 250px;
  right: 8%;
  bottom: -200px;
}

/* CSS illustration */
.hero-security-illustration {
  position: relative;
  z-index: 1;
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 155px;
  height: 125px;
  margin-right: 35px;
}

.shield-shape {
  display: grid;
  place-items: center;
  width: 76px;
  height: 88px;
  color: white;
  background: rgba(255, 255, 255, 0.15);
  border: 2px solid rgba(255, 255, 255, 0.45);
  clip-path: polygon(50% 0, 95% 17%, 88% 70%, 50% 100%, 12% 70%, 5% 17%);
  filter: drop-shadow(0 8px 12px rgba(0, 0, 0, 0.15));
}

.shield-lock {
  font-size: 32px;
  font-weight: 800;
}

.orbit {
  position: absolute;
  border: 1px solid rgba(255, 255, 255, 0.23);
  border-radius: 50%;
}

.orbit-one {
  width: 120px;
  height: 120px;
}

.orbit-two {
  width: 150px;
  height: 150px;
}

/* Main layout */
.password-layout {
  display: grid;
  grid-template-columns: minmax(0, 1.6fr) minmax(260px, 0.8fr);
  align-items: start;
  gap: 24px;
}

.password-card,
.security-info-card,
.security-notice {
  border: 1px solid var(--app-border);
  border-radius: 16px;
  background: var(--app-surface);
  box-shadow: var(--app-shadow);
}

.password-card {
  min-width: 0;
  padding: 28px;
}

.card-heading {
  display: flex;
  align-items: center;
  gap: 14px;
  padding-bottom: 22px;
  margin-bottom: 24px;
  border-bottom: 1px solid var(--app-border);
}

.heading-icon {
  display: grid;
  place-items: center;
  width: 46px;
  height: 46px;
  flex-shrink: 0;
  border-radius: 13px;
  background: #edf2ff;
  font-size: 21px;
}

.card-heading h3 {
  margin: 0;
  color: var(--app-text);
  font-size: 17px;
  font-weight: 750;
}

.card-heading p {
  margin: 5px 0 0;
  color: var(--app-text-muted);
  font-size: 12px;
  line-height: 1.5;
}

/* Form */
.password-form :deep(.el-form-item) {
  margin-bottom: 23px;
}

.password-form :deep(.el-form-item__label) {
  padding-bottom: 8px;
  color: var(--app-text);
  font-size: 13px;
  font-weight: 650;
}

.password-form :deep(.el-input__wrapper) {
  min-height: 45px;
  border-radius: 9px;
}

.password-rules {
  padding: 15px 16px;
  margin: -5px 0 22px;
  border: 1px solid #e7edf9;
  border-radius: 11px;
  background: #f7f9fe;
}

.rules-heading {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 10px;
  margin-bottom: 12px;
}

.rules-heading strong {
  color: var(--app-text);
  font-size: 12px;
}

.rules-heading span {
  color: var(--app-text-muted);
  font-size: 11px;
}

/* Rule list component */
.password-rules :deep(*) {
  line-height: 1.65;
}

.form-note {
  display: flex;
  align-items: flex-start;
  gap: 10px;
  padding: 12px 14px;
  margin-bottom: 22px;
  border: 1px solid #dce7fa;
  border-radius: 9px;
  background: #f3f7ff;
  color: #566985;
  font-size: 12px;
  line-height: 1.6;
}

.note-icon {
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 17px;
  height: 17px;
  border-radius: 50%;
  color: #fff;
  background: #5680d3;
  font-size: 11px;
  font-weight: 800;
}

.form-actions {
  display: flex;
  justify-content: flex-start;
}

.submit-button {
  min-width: 200px;
  height: 44px;
  border-radius: 9px;
  font-weight: 650;
}

.form-error {
  margin-bottom: 20px;
}

/* Sidebar */
.security-sidebar {
  display: grid;
  gap: 18px;
}

.security-info-card {
  padding: 24px;
}

.info-icon {
  display: grid;
  place-items: center;
  width: 48px;
  height: 48px;
  margin-bottom: 17px;
  border-radius: 13px;
  background: #edf2ff;
  font-size: 23px;
}

.security-info-card h3 {
  margin: 0;
  color: var(--app-text);
  font-size: 16px;
  font-weight: 750;
}

.security-info-card > p {
  margin: 9px 0 20px;
  color: var(--app-text-muted);
  font-size: 12px;
  line-height: 1.7;
}

.security-tips {
  display: grid;
  gap: 15px;
  padding-top: 17px;
  border-top: 1px solid var(--app-border);
}

.tip-item {
  display: flex;
  align-items: flex-start;
  gap: 10px;
  color: var(--app-text);
  font-size: 12px;
  line-height: 1.6;
}

.tip-check {
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 18px;
  height: 18px;
  border-radius: 50%;
  color: #32835c;
  background: #e8f7ee;
  font-size: 11px;
  font-weight: 800;
}

.security-notice {
  display: flex;
  align-items: flex-start;
  gap: 12px;
  padding: 17px;
  border-color: #f1e4c8;
  background: #fffbf2;
  box-shadow: none;
}

.notice-icon {
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 24px;
  height: 24px;
  border-radius: 50%;
  color: #956a25;
  background: #f9e9c5;
  font-size: 13px;
  font-weight: 800;
}

.security-notice strong {
  color: #72521d;
  font-size: 12px;
}

.security-notice p {
  margin: 6px 0 0;
  color: #846e4c;
  font-size: 11px;
  line-height: 1.65;
}

/* Responsive */
@media (max-width: 1050px) {
  .password-layout {
    grid-template-columns: 1fr;
  }

  .security-sidebar {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .hero-security-illustration {
    margin-right: 5px;
  }
}

@media (max-width: 640px) {
  .security-hero {
    min-height: auto;
    padding: 24px 20px;
    border-radius: 14px;
  }

  .security-hero h2 {
    font-size: 21px;
  }

  .security-hero p {
    font-size: 12px;
  }

  .hero-security-illustration {
    display: none;
  }

  .password-card {
    padding: 20px 16px;
  }

  .card-heading {
    padding-bottom: 17px;
    margin-bottom: 20px;
  }

  .security-sidebar {
    grid-template-columns: 1fr;
  }

  .submit-button {
    width: 100%;
  }

  .rules-heading {
    align-items: flex-start;
    flex-direction: column;
    gap: 4px;
  }
}
</style>
